using AstraFlow.Mapper;
using AstraFlow.Mapper.Conventions;
using Core.Application.Abstractions;

namespace Core.Application.Mapping.Resolvers;

/// <summary>
/// Convention value resolver and static delegate provider that encrypts GUID identifiers
/// using the SCRIPE secure ID encryption pipeline.
///
/// <para>
/// Implements <see cref="IConventionValueResolver{TSource, TDestinationMember}"/> for both
/// <c>Guid -> string</c> and <c>Guid? -> string?</c> mappings, supporting:
/// <list type="bullet">
///   <item>Direct delegate mapping: <c>m.ConvertUsing(s => s.Id, SecureIdEncryptResolver.Encrypt)</c></item>
///   <item>Nullable delegate mapping: <c>m.ConvertUsing(s => s.TenantId, SecureIdEncryptResolver.EncryptNullable)</c></item>
///   <item>Non-null string fallback: <c>m.ConvertUsing(s => s.InvoiceId, SecureIdEncryptResolver.EncryptNullableString)</c></item>
///   <item>Dependency injection via <see cref="SecureIdMapper"/> or <see cref="IIdEncryptionService"/></item>
///   <item>Parameterless instantiation for framework reflection compatibility</item>
/// </list>
/// </para>
/// </summary>
public sealed class SecureIdEncryptResolver
    : IConventionValueResolver<Guid, string>,
        IConventionValueResolver<Guid?, string?>
{
    private static IIdEncryptionService? s_encryptionService;
    private readonly IIdEncryptionService? _encryptionService;
    private readonly SecureIdMapper? _mapper;

    /// <summary>
    /// Parameterless constructor for framework instantiation / Activator.CreateInstance.
    /// </summary>
    public SecureIdEncryptResolver() { }

    /// <summary>
    /// Primary DI constructor backed by SCRIPE's <see cref="IIdEncryptionService"/> and optional AstraFlow <see cref="SecureIdMapper"/>.
    /// </summary>
    [Microsoft.Extensions.DependencyInjection.ActivatorUtilitiesConstructor]
    public SecureIdEncryptResolver(
        IIdEncryptionService encryptionService,
        SecureIdMapper? mapper = null
    )
    {
        _encryptionService = encryptionService;
        Interlocked.CompareExchange(ref s_encryptionService, encryptionService, null);
        _mapper = mapper;
    }

    /// <summary>
    /// Fallback constructor for AstraFlow mapper instantiation.
    /// </summary>
    public SecureIdEncryptResolver(SecureIdMapper mapper)
    {
        _mapper = mapper;
    }

    /// <summary>
    /// Configures the ambient ID encryption service used by static delegate calls.
    /// Called during post-build initialization or DI setup.
    /// </summary>
    public static void Configure(IIdEncryptionService encryptionService)
    {
        ArgumentNullException.ThrowIfNull(encryptionService);
        Volatile.Write(ref s_encryptionService, encryptionService);
    }

    /// <summary>
    /// Static delegate for non-nullable GUID encryption. Fails closed when no encryption service is configured.
    /// </summary>
    public static string Encrypt(Guid id) => RequireEncryptionService().Encrypt(id);

    /// <summary>
    /// Static delegate for nullable GUID encryption returning nullable string. Fails closed when no encryption service is configured.
    /// </summary>
    public static string? EncryptNullable(Guid? id) =>
        id.HasValue ? RequireEncryptionService().Encrypt(id.Value) : null;

    /// <summary>
    /// Static delegate for nullable GUID encryption returning non-null string (empty string when null).
    /// Fails closed when no encryption service is configured.
    /// </summary>
    public static string EncryptNullableString(Guid? id) =>
        id.HasValue ? RequireEncryptionService().Encrypt(id.Value) : string.Empty;

    private static IIdEncryptionService RequireEncryptionService() =>
        Volatile.Read(ref s_encryptionService)
        ?? throw new InvalidOperationException(
            "SecureIdEncryptResolver is not configured with an IIdEncryptionService. Plaintext GUID emission is forbidden."
        );

    /// <inheritdoc />
    public string Resolve(Guid source) =>
        _mapper?.Encrypt(source) ?? _encryptionService?.Encrypt(source) ?? Encrypt(source);

    /// <inheritdoc />
    public string? Resolve(Guid? source) =>
        source.HasValue
            ? (
                _mapper?.Encrypt(source.Value)
                ?? _encryptionService?.Encrypt(source.Value)
                ?? Encrypt(source.Value)
            )
            : null;
}

/// <summary>
/// Backward-compatibility alias for non-nullable GUID resolution.
/// </summary>
public sealed class SecureIdEncryptNonNullableResolver : IConventionValueResolver<Guid, string>
{
    private readonly SecureIdMapper? _mapper;

    public SecureIdEncryptNonNullableResolver() { }

    [Microsoft.Extensions.DependencyInjection.ActivatorUtilitiesConstructor]
    public SecureIdEncryptNonNullableResolver(SecureIdMapper mapper)
    {
        _mapper = mapper;
    }

    public string Resolve(Guid source) =>
        _mapper?.Encrypt(source) ?? SecureIdEncryptResolver.Encrypt(source);
}
