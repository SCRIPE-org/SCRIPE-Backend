using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Documents;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using DataTransfer.Application.Abstractions;
using DataTransfer.Application.Configuration;
using DataTransfer.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Sovereign engine for SCRIPE Data Exchange Studio handling dual feature gates, compound PBAC,
/// FLS metadata &amp; export enforcement, hard pre-flight quota blocks, partial commits,
/// topological multi-sheet migration DAGs, and 24-hour artifact lifecycle.
/// </summary>
public sealed partial class DataExchangeOrchestrator : IDataExchangeOrchestrator
{
    private const string BlobContainer = "data-transfer";

    private int ChunkSize => Math.Clamp(_options.ImportChunkSize, 1, 5_000);
    private int SyncRowThreshold => Math.Max(1, _options.SyncImportMaxRows);
    private int OneTimePasswordSyncLimit => Math.Max(1, _options.OneTimePasswordSyncMaxRows);

    private static readonly JsonSerializerOptions JsonOpts = CreateJsonOptions();

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var opts = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        opts.Converters.Add(new ReadOnlySetJsonConverterFactory());
        return opts;
    }

    private sealed class ReadOnlySetJsonConverterFactory : JsonConverterFactory
    {
        public override bool CanConvert(Type typeToConvert) =>
            typeToConvert.IsGenericType
            && typeToConvert.GetGenericTypeDefinition() == typeof(IReadOnlySet<>);

        public override JsonConverter? CreateConverter(
            Type typeToConvert,
            JsonSerializerOptions options
        )
        {
            var elementType = typeToConvert.GetGenericArguments()[0];
            var converterType = typeof(ReadOnlySetJsonConverter<>).MakeGenericType(elementType);
            return (JsonConverter?)Activator.CreateInstance(converterType);
        }

        private sealed class ReadOnlySetJsonConverter<T> : JsonConverter<IReadOnlySet<T>>
        {
            public override IReadOnlySet<T>? Read(
                ref Utf8JsonReader reader,
                Type typeToConvert,
                JsonSerializerOptions options
            )
            {
                if (reader.TokenType == JsonTokenType.Null)
                    return null;

                var set = JsonSerializer.Deserialize<HashSet<T>>(ref reader, options);
                return set is null ? null : set;
            }

            public override void Write(
                Utf8JsonWriter writer,
                IReadOnlySet<T> value,
                JsonSerializerOptions options
            ) => JsonSerializer.Serialize(writer, (IEnumerable<T>)value, options);
        }
    }

    private readonly DataTransferDbContext _db;
    private readonly IReadOnlyDictionary<string, IEntityDataExchangeProvider> _providers;
    private readonly ISpreadsheetStreamEngine _streamEngine;
    private readonly IBlobStorage _blobStorage;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;
    private readonly IQuotaCounterService _quotaCounter;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly ICustomFieldBatchDataExchangeBridge _customFieldBridge;
    private readonly IEntityTypeRegistry _entityTypeRegistry;
    private readonly IEntityLookupRegistry _entityLookupRegistry;
    private readonly IAuditService _auditService;
    private readonly INotificationService? _notificationService;
    private readonly IDataTransferJobWakeupSignal? _wakeupSignal;
    private readonly IDataTransferCancellationRegistry? _cancellationRegistry;
    private readonly IAdminInfoResolver? _adminInfoResolver;
    private readonly IAdminPermissionCache? _adminPermissionCache;
    private readonly ITenantMembershipContextResolver? _membershipContextResolver;
    private readonly IRlsElevationScope? _rlsElevation;
    private readonly IIdEncryptionService? _idEncryption;
    private readonly ITenantInfoResolver? _tenantInfoResolver;
    private readonly IAccountRevocationCache? _accountRevocationCache;
    private readonly IScopeGrantResolver? _scopeGrantResolver;
    private readonly IPersonalAccessTokenAuthenticator? _patAuthenticator;
    private readonly IConfiguration? _configuration;
    private readonly DataTransferOptions _options;
    private readonly DataTransferMetrics? _metrics;
    private readonly IArtifactStorageService? _artifactStorage;
    private readonly ILogger<DataExchangeOrchestrator> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="DataExchangeOrchestrator"/>.
    /// </summary>
    /// <param name="db">DataTransfer module database context.</param>
    /// <param name="providers">Registered entity data-exchange providers.</param>
    /// <param name="streamEngine">Spreadsheet parsing and workbook generation engine.</param>
    /// <param name="blobStorage">Blob storage provider for temporary staging and output artifacts.</param>
    /// <param name="currentUser">Ambient current actor and tenant context.</param>
    /// <param name="featureChecker">Edition/tenant feature flag checker.</param>
    /// <param name="quotaCounter">Tenant quota counter and reservation service.</param>
    /// <param name="restrictedFieldsResolver">Field-level security restricted fields resolver.</param>
    /// <param name="customFieldBridge">Cross-module custom field batch validation and export bridge.</param>
    /// <param name="entityTypeRegistry">Platform entity type registry.</param>
    /// <param name="entityLookupRegistry">Platform batch natural-key lookup registry.</param>
    /// <param name="auditService">Security and compliance audit event logger.</param>
    /// <param name="logger">Structured logger instance.</param>
    /// <param name="notificationService">Optional user notification dispatcher.</param>
    /// <param name="wakeupSignal">Optional background worker wakeup signal.</param>
    /// <param name="cancellationRegistry">Optional active job cancellation registry.</param>
    /// <param name="adminInfoResolver">Optional active-admin status resolver for queued job revalidation.</param>
    /// <param name="adminPermissionCache">Optional server-side permission cache for queued job revalidation.</param>
    /// <param name="membershipContextResolver">Optional tenant-membership context resolver for queued job revalidation.</param>
    public DataExchangeOrchestrator(
        DataTransferDbContext db,
        IEnumerable<IEntityDataExchangeProvider> providers,
        ISpreadsheetStreamEngine streamEngine,
        IBlobStorage blobStorage,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        IQuotaCounterService quotaCounter,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        ICustomFieldBatchDataExchangeBridge customFieldBridge,
        IEntityTypeRegistry entityTypeRegistry,
        IEntityLookupRegistry entityLookupRegistry,
        IAuditService auditService,
        ILogger<DataExchangeOrchestrator> logger,
        INotificationService? notificationService = null,
        IDataTransferJobWakeupSignal? wakeupSignal = null,
        IDataTransferCancellationRegistry? cancellationRegistry = null,
        IAdminInfoResolver? adminInfoResolver = null,
        IAdminPermissionCache? adminPermissionCache = null,
        ITenantMembershipContextResolver? membershipContextResolver = null,
        IRlsElevationScope? rlsElevation = null,
        IIdEncryptionService? idEncryption = null,
        ITenantInfoResolver? tenantInfoResolver = null,
        IAccountRevocationCache? accountRevocationCache = null,
        IScopeGrantResolver? scopeGrantResolver = null,
        IPersonalAccessTokenAuthenticator? patAuthenticator = null,
        IConfiguration? configuration = null,
        IOptions<DataTransferOptions>? options = null,
        DataTransferMetrics? metrics = null,
        IArtifactStorageService? artifactStorage = null
    )
    {
        _db = db;
        _providers = providers.ToDictionary(p => p.EntityKey, StringComparer.OrdinalIgnoreCase);
        _streamEngine = streamEngine;
        _blobStorage = blobStorage;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _quotaCounter = quotaCounter;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _customFieldBridge = customFieldBridge;
        _entityTypeRegistry = entityTypeRegistry;
        _entityLookupRegistry = entityLookupRegistry;
        _auditService = auditService;
        _logger = logger;
        _notificationService = notificationService;
        _wakeupSignal = wakeupSignal;
        _cancellationRegistry = cancellationRegistry;
        _adminInfoResolver = adminInfoResolver;
        _adminPermissionCache = adminPermissionCache;
        _membershipContextResolver = membershipContextResolver;
        _rlsElevation = rlsElevation;
        _idEncryption = idEncryption;
        _tenantInfoResolver = tenantInfoResolver;
        _accountRevocationCache = accountRevocationCache;
        _scopeGrantResolver = scopeGrantResolver;
        _patAuthenticator = patAuthenticator;
        _configuration = configuration;
        _options = options?.Value ?? BindOptionsFromConfiguration(configuration);
        _metrics = metrics;
        _artifactStorage = artifactStorage;
    }

    private static DataTransferOptions BindOptionsFromConfiguration(IConfiguration? configuration)
    {
        var opts = new DataTransferOptions();
        configuration?.GetSection(DataTransferOptions.SectionName).Bind(opts);
        return opts;
    }

    private IDisposable BeginDataExchangeScope(string operation) =>
        _rlsElevation?.Begin(RlsElevationReason.DataExchange, operation)
        ?? RlsElevationScope.BeginAmbient(RlsElevationReason.DataExchange, operation);

    private IDisposable BeginTenantScopedRls(string operation) =>
        _rlsElevation?.Suppress(operation) ?? RlsElevationScope.SuppressAmbient(operation);

    private Result<IEntityDataExchangeProvider> ResolveProviderResult(string entityKey) =>
        TryResolveProvider(entityKey, out var provider)
            ? Result.Success(provider)
            : Result.Failure<IEntityDataExchangeProvider>(
                Error.NotFound(
                    "DataTransfer.UnknownEntity",
                    $"Unknown Data Exchange entity '{entityKey}'."
                )
            );

    private bool TryResolveProvider(string entityKey, out IEntityDataExchangeProvider provider)
    {
        if (string.IsNullOrWhiteSpace(entityKey))
        {
            provider = null!;
            return false;
        }

        var trimmed = entityKey.Trim();
        if (_providers.TryGetValue(trimmed, out provider!))
            return true;

        var hyphenAlias = trimmed.Replace('_', '-');
        if (_providers.TryGetValue(hyphenAlias, out provider!))
            return true;

        var underscoreAlias = trimmed.Replace('-', '_');
        if (_providers.TryGetValue(underscoreAlias, out provider!))
            return true;

        var canonical = NormalizeEntityKeyAlias(trimmed);
        foreach (var candidate in _providers.Values)
        {
            if (
                NormalizeEntityKeyAlias(candidate.EntityKey)
                    .Equals(canonical, StringComparison.OrdinalIgnoreCase)
            )
            {
                provider = candidate;
                return true;
            }
        }

        provider = null!;
        return false;
    }

    private static string NormalizeEntityKeyAlias(string key) =>
        key.Trim()
            .Replace(".", string.Empty, StringComparison.Ordinal)
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal);

    private static SpreadsheetFormat ParseFormat(string? format) =>
        format?.Trim().ToLowerInvariant() switch
        {
            "csv" => SpreadsheetFormat.Csv,
            "tsv" => SpreadsheetFormat.Tsv,
            _ => SpreadsheetFormat.Xlsx,
        };

    private static string FormatToExtension(SpreadsheetFormat fmt) =>
        fmt switch
        {
            SpreadsheetFormat.Csv => "csv",
            SpreadsheetFormat.Tsv => "tsv",
            _ => "xlsx",
        };

    private static string FormatToContentType(SpreadsheetFormat fmt) =>
        fmt switch
        {
            SpreadsheetFormat.Csv => "text/csv; charset=utf-8",
            SpreadsheetFormat.Tsv => "text/tab-separated-values; charset=utf-8",
            _ => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        };

    private static string BuildStagingBlobKey(Guid tenantId, Guid uploadId, string ext) =>
        $"staging/{tenantId:N}/{uploadId:N}.{ext}";

    private static string[] SplitLookupEntityKeys(string? lookupEntityKey) =>
        string.IsNullOrWhiteSpace(lookupEntityKey)
            ? []
            : lookupEntityKey.Split(
                ',',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            );

    private static string EscapeLikePattern(string term) =>
        term.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");
}
