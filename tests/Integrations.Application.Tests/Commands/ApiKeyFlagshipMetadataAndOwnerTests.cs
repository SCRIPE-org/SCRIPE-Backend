using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Integrations.Application.Abstractions;
using Integrations.Application.Commands;
using Integrations.Domain.Entities;
using Integrations.Domain.Services;
using NSubstitute;

namespace Integrations.Application.Tests.Commands;

/// <summary>
/// Verifies closed metadata allowlists, strict origin canonicalization, immutable Environment
/// issuance/rotation prefixes, steward-only OwnerUserId validation, and transfer auditing.
/// </summary>
public sealed class ApiKeyFlagshipMetadataAndOwnerTests
{
    private readonly IRepository<ApiKey, Guid> _apiKeyRepo =
        Substitute.For<IRepository<ApiKey, Guid>>();
    private readonly IRepository<ApiKeyScopeChangeLog, Guid> _scopeLogRepo =
        Substitute.For<IRepository<ApiKeyScopeChangeLog, Guid>>();
    private readonly IIntegrationsUnitOfWork _unitOfWork =
        Substitute.For<IIntegrationsUnitOfWork>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IFeatureChecker _featureChecker =
        Substitute.For<IFeatureChecker, ITenantCredentialLimitSource>();
    private readonly IUserReader _userReader = Substitute.For<IUserReader>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly TenantCredentialUsage _usage;

    public ApiKeyFlagshipMetadataAndOwnerTests()
    {
        var actor = Substitute.For<ICurrentUser>();
        actor.TenantId.Returns(_tenantId);
        var locks = Substitute.For<IDistributedLock>();
        locks.AcquireAsync(default!, default, default, default)
            .ReturnsForAnyArgs(Substitute.For<IAsyncDisposable>());
        _usage = new TenantCredentialUsage(actor, locks: locks);
        ((ITenantCredentialLimitSource)_featureChecker)
            .GetCredentialLimitAsync(_tenantId, default)
            .Returns(-1);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(x => x.Arg<Guid>().ToString("D"));
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(x => Guid.TryParse(x.Arg<string>(), out var g) ? g : null);
    }

    [Theory]
    [InlineData("Production", true, ApiKeyEnvironment.Production)]
    [InlineData("staging", true, ApiKeyEnvironment.Staging)]
    [InlineData(" DEVELOPMENT ", true, ApiKeyEnvironment.Development)]
    [InlineData("0", false, ApiKeyEnvironment.Production)]
    [InlineData("1", false, ApiKeyEnvironment.Production)]
    [InlineData("-1", false, ApiKeyEnvironment.Production)]
    [InlineData("99", false, ApiKeyEnvironment.Production)]
    [InlineData("qa", false, ApiKeyEnvironment.Production)]
    [InlineData("", false, ApiKeyEnvironment.Production)]
    [InlineData(null, false, ApiKeyEnvironment.Production)]
    public void TryParseStrictRejectsNumericAndUnknownValues(
        string? raw,
        bool expectedValid,
        ApiKeyEnvironment expectedEnv
    )
    {
        var valid = ApiKeyEnvironmentExtensions.TryParseStrict(raw, out var actual);
        valid.Should().Be(expectedValid);
        if (expectedValid)
            actual.Should().Be(expectedEnv);
    }

    [Theory]
    [InlineData("system_integration", true)]
    [InlineData("mobile_app", true)]
    [InlineData("analytics", true)]
    [InlineData("automation", true)]
    [InlineData("connector", true)]
    [InlineData("testing", true)]
    [InlineData("custom", true)]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("<svg>", false)]
    [InlineData("arbitrary", false)]
    public void UseCaseAllowlistRejectsArbitraryInput(string? value, bool expected) =>
        ApiKeyMetadataAllowlist.IsValidUseCase(value).Should().Be(expected);

    [Theory]
    [InlineData("lime", true)]
    [InlineData("sky", true)]
    [InlineData("violet", true)]
    [InlineData("amber", true)]
    [InlineData("emerald", true)]
    [InlineData("rose", true)]
    [InlineData("slate", true)]
    [InlineData("#ff00aa", false)]
    [InlineData("red", false)]
    public void IconColorAllowlistRejectsRawHexAndUnknownTokens(string value, bool expected) =>
        ApiKeyMetadataAllowlist.IsValidIconColor(value).Should().Be(expected);

    [Theory]
    [InlineData("https://app.example.com", ApiKeyEnvironment.Production, true)]
    [InlineData("https://app.example.com:8443", ApiKeyEnvironment.Staging, true)]
    [InlineData("http://localhost:3000", ApiKeyEnvironment.Development, true)]
    [InlineData("http://127.0.0.1:5173", ApiKeyEnvironment.Development, true)]
    [InlineData("http://localhost:3000", ApiKeyEnvironment.Production, false)]
    [InlineData("http://localhost:3000", ApiKeyEnvironment.Staging, false)]
    [InlineData("http://app.example.com", ApiKeyEnvironment.Development, false)]
    [InlineData("http://localhost.evil.com", ApiKeyEnvironment.Development, false)]
    [InlineData("https://*.example.com", ApiKeyEnvironment.Production, false)]
    [InlineData("https://user:pass@app.example.com", ApiKeyEnvironment.Production, false)]
    [InlineData("https://app.example.com/path", ApiKeyEnvironment.Production, false)]
    [InlineData("https://app.example.com/", ApiKeyEnvironment.Production, false)]
    [InlineData("https://app.example.com?x=1", ApiKeyEnvironment.Production, false)]
    [InlineData("https://app.example.com#frag", ApiKeyEnvironment.Production, false)]
    [InlineData("https://[fe80::1%254]", ApiKeyEnvironment.Production, false)]
    [InlineData("null", ApiKeyEnvironment.Production, false)]
    public void AllowedOriginsValidationEnforcesEnvironmentAndRfc6454Safety(
        string origin,
        ApiKeyEnvironment env,
        bool expectedValid
    )
    {
        var ok = ApiKeyAllowedOrigins.TryNormalize(origin, env, out var canonical, out _);
        ok.Should().Be(expectedValid);
        if (expectedValid)
            canonical.Should().NotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData(ApiKeyEnvironment.Production, "sc_live_")]
    [InlineData(ApiKeyEnvironment.Staging, "sc_stage_")]
    [InlineData(ApiKeyEnvironment.Development, "sc_dev_")]
    public async Task CreateAndRotateEmitEnvironmentSpecificWirePrefix(
        ApiKeyEnvironment environment,
        string expectedPrefix
    )
    {
        ApiKey? persisted = null;
        _apiKeyRepo.AddAsync(Arg.Do<ApiKey>(k => persisted = k), Arg.Any<CancellationToken>())
            .Returns(ci => Task.FromResult(ci.Arg<ApiKey>()));
        var ownerId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(ownerId);

        var createHandler = new CreateApiKeyCommandHandler(
            _apiKeyRepo,
            _unitOfWork,
            _idEncryption,
            _featureChecker,
            _usage,
            counters: null,
            userReader: _userReader,
            currentUser: currentUser
        );

        var created = await createHandler.Handle(
            new CreateApiKeyCommand(
                _tenantId,
                "Flagship Key",
                "apikeys.view",
                ExpiryDays: 30,
                Environment: environment,
                UseCase: "analytics",
                IconKey: "bar-chart-3",
                IconColor: "lime"
            ),
            CancellationToken.None
        );

        created.IsSuccess.Should().BeTrue();
        created.Value.PlainTextKey.StartsWith(expectedPrefix, StringComparison.Ordinal).Should().BeTrue();
        persisted.Should().NotBeNull();
        persisted!.Environment.Should().Be(environment);
        persisted.OwnerUserId.Should().Be(ownerId);
        persisted.Prefix.Length.Should().Be(8);

        _apiKeyRepo.GetByIdAsync(persisted.Id, Arg.Any<CancellationToken>()).Returns(persisted);
        var rotateHandler = new RotateApiKeyCommandHandler(_apiKeyRepo, _unitOfWork, _idEncryption);
        var rotated = await rotateHandler.Handle(
            new RotateApiKeyCommand(persisted.Id.ToString("D"), _tenantId),
            CancellationToken.None
        );

        rotated.IsSuccess.Should().BeTrue();
        rotated.Value.PlainTextKey.StartsWith(expectedPrefix, StringComparison.Ordinal).Should().BeTrue();
        persisted.Environment.Should().Be(environment);
    }

    [Fact]
    public void UpdateApiKeyCommandAndRequestDoNotExposeMutableEnvironment()
    {
        typeof(UpdateApiKeyCommand).GetProperty("Environment").Should().BeNull();
        typeof(API.Controllers.UpdateApiKeyRequest).GetProperty("Environment").Should().BeNull();
    }

    [Fact]
    public async Task CreateRejectsCrossTenantOrMissingOwnerUserId()
    {
        var foreignOwnerId = Guid.NewGuid();
        _userReader
            .GetByIdAsync(_tenantId, foreignOwnerId, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<UserSummary>(Error.NotFound("User not found.")));

        var handler = new CreateApiKeyCommandHandler(
            _apiKeyRepo,
            _unitOfWork,
            _idEncryption,
            _featureChecker,
            _usage,
            userReader: _userReader
        );

        var result = await handler.Handle(
            new CreateApiKeyCommand(
                _tenantId,
                "Bad Owner Key",
                "apikeys.view",
                ExpiryDays: 30,
                OwnerUserId: foreignOwnerId.ToString("D")
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("ApiKey.InvalidOwner");
        await _apiKeyRepo.DidNotReceive().AddAsync(Arg.Any<ApiKey>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateTransfersOwnerToSameTenantMemberAndEmitsAuditEvent()
    {
        var keyId = Guid.NewGuid();
        var oldOwner = Guid.NewGuid();
        var newOwner = Guid.NewGuid();
        var key = new ApiKey
        {
            Id = keyId,
            TenantId = _tenantId,
            Name = "Steward Key",
            Prefix = "abcd1234",
            KeyHash = "hash",
            Scopes = "apikeys.view",
            Environment = ApiKeyEnvironment.Staging,
            OwnerUserId = oldOwner,
            CreatedBy = oldOwner,
        };
        _apiKeyRepo.GetByIdAsync(keyId, Arg.Any<CancellationToken>()).Returns(key);
        _userReader
            .GetByIdAsync(_tenantId, newOwner, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(new UserSummary(newOwner, _tenantId, "steward", "steward@club.eg"))
            );

        var handler = new UpdateApiKeyCommandHandler(
            _apiKeyRepo,
            _scopeLogRepo,
            _unitOfWork,
            _idEncryption,
            _userReader,
            _auditService
        );

        var result = await handler.Handle(
            new UpdateApiKeyCommand(
                KeyId: keyId.ToString("D"),
                TenantId: _tenantId,
                Name: null,
                Description: null,
                Scopes: null,
                RateLimitPerMinute: null,
                BurstAllowancePercent: null,
                MonthlyQuota: null,
                QuotaResetDay: null,
                AlertThresholdPercent: null,
                IpWhitelist: null,
                ChangedByUserId: oldOwner.ToString("D"),
                ChangedByUserName: "actor",
                AllowedOrigins: "https://stage.club.eg",
                OwnerUserId: newOwner.ToString("D"),
                NotifyOnExpiry: false,
                NotifyOnUnusualActivity: true
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        key.OwnerUserId.Should().Be(newOwner);
        key.CreatedBy.Should().Be(oldOwner);
        key.AllowedOrigins.Should().Be("https://stage.club.eg");
        key.NotifyOnExpiry.Should().BeFalse();
        key.NotifyOnUnusualActivity.Should().BeTrue();
        await _auditService
            .Received(1)
            .LogEntityChangeAsync(
                "ApiKey.OwnerTransferred",
                "ApiKey",
                keyId.ToString("D"),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                "OwnerUserId",
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task UpdateRejectsHttpLocalhostOriginForPersistedProductionKey()
    {
        var keyId = Guid.NewGuid();
        var key = new ApiKey
        {
            Id = keyId,
            TenantId = _tenantId,
            Name = "Prod Key",
            Prefix = "abcd1234",
            KeyHash = "hash",
            Scopes = "apikeys.view",
            Environment = ApiKeyEnvironment.Production,
        };
        _apiKeyRepo.GetByIdAsync(keyId, Arg.Any<CancellationToken>()).Returns(key);

        var handler = new UpdateApiKeyCommandHandler(
            _apiKeyRepo,
            _scopeLogRepo,
            _unitOfWork,
            _idEncryption
        );

        var result = await handler.Handle(
            new UpdateApiKeyCommand(
                keyId.ToString("D"),
                _tenantId,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                "actor",
                "Actor",
                AllowedOrigins: "http://localhost:3000"
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("ApiKey.InvalidAllowedOrigins");
    }

    [Fact]
    public async Task UpdateClearsAllowedOriginsOnEmptyStringAndOmitsOnNull()
    {
        var keyId = Guid.NewGuid();
        var key = new ApiKey
        {
            Id = keyId,
            TenantId = _tenantId,
            Name = "Origins Key",
            Prefix = "abcd1234",
            KeyHash = "hash",
            Scopes = "apikeys.view",
            Environment = ApiKeyEnvironment.Production,
            AllowedOrigins = "https://app.club.eg",
        };
        _apiKeyRepo.GetByIdAsync(keyId, Arg.Any<CancellationToken>()).Returns(key);

        var handler = new UpdateApiKeyCommandHandler(
            _apiKeyRepo,
            _scopeLogRepo,
            _unitOfWork,
            _idEncryption
        );

        var omitted = await handler.Handle(
            new UpdateApiKeyCommand(
                keyId.ToString("D"),
                _tenantId,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                "actor",
                "Actor",
                AllowedOrigins: null
            ),
            CancellationToken.None
        );
        omitted.IsSuccess.Should().BeTrue();
        key.AllowedOrigins.Should().Be("https://app.club.eg");

        var cleared = await handler.Handle(
            new UpdateApiKeyCommand(
                keyId.ToString("D"),
                _tenantId,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                "actor",
                "Actor",
                AllowedOrigins: ""
            ),
            CancellationToken.None
        );
        cleared.IsSuccess.Should().BeTrue();
        key.AllowedOrigins.Should().BeNull();
    }
}
