using System.Reflection;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Idempotency;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Core.Application.Tests.Idempotency;

/// <summary>
/// Architecture and governance test suite enforcing universal command idempotency policies across SCRIPE backend modules:
/// 1. Every concrete mutating command MUST declare an explicit policy:
///    - Implement <see cref="IIdempotentCommand"/>, OR
///    - Be decorated with <see cref="NaturallyIdempotentAttribute"/>, OR
///    - Be decorated with <see cref="IdempotencyExemptAttribute"/>.
/// 2. Justification reasons on attributes must be non-empty, >= 10 characters, and non-boilerplate.
/// 3. <see cref="IIdempotentCommand.RequiresIdempotencyKey"/> contract enforcement.
/// 4. <see cref="IIdempotentCommand.IsResponseCacheable"/> and streaming response non-caching safety.
/// 5. Non-replayable secret commands (<see cref="IContainsSecretsInResponse"/>) protection against credential leakage and replay attacks.
/// </summary>
public sealed class IdempotencyGovernanceTests
{
    #region Test Doubles for Red-Green Verification

    private sealed record DummyUnannotatedCommand(string Value) : ICommand<Result>;

    [NaturallyIdempotent("TODO - add genuine reason later")]
    private sealed record DummyTodoReasonCommand(Guid Id) : ICommand<Result>;

    [NaturallyIdempotent("short")]
    private sealed record DummyShortReasonCommand(Guid Id) : ICommand<Result>;

    [IdempotencyExempt("boilerplate")]
    private sealed record DummyBoilerplateExemptCommand(string Metric) : ICommand<Result>;

    private sealed record DummyValidIdempotentCommand(string Value)
        : ICommand<Result>,
            IIdempotentCommand
    {
        public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    }

    [NaturallyIdempotent("Natural idempotency: HTTP DELETE of resource")]
    private sealed record DummyValidNaturalCommand(Guid Id) : ICommand<Result>;

    [IdempotencyExempt("Append-only telemetry/metric: High-frequency tracking")]
    private sealed record DummyValidExemptCommand(string Metric) : ICommand<Result>;

    private sealed record DummyStrictKeyCommand(string Value)
        : ICommand<Result<Guid>>,
            IIdempotentCommand
    {
        public string? IdempotencyKey { get; init; } = null;
        public bool RequiresIdempotencyKey => true;
    }

    private sealed record DummyNonCacheableCommand(string Value)
        : ICommand<Result<Guid>>,
            IIdempotentCommand,
            IContainsSecretsInResponse
    {
        public string? IdempotencyKey { get; init; } = "test-non-cacheable-key";
        public bool IsResponseCacheable => false;
        public bool UsesModuleReceiptStore => false;
    }

    private sealed record DummyStreamCommand(string Value)
        : ICommand<Result<Stream>>,
            IIdempotentCommand
    {
        public string? IdempotencyKey { get; init; } = "stream-test-key";
        public bool UsesModuleReceiptStore => false;
    }

    private sealed class InMemoryMockCacheService : ICacheService
    {
        public readonly Dictionary<string, object> Store = new(StringComparer.Ordinal);

        public Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
            where T : class
        {
            if (Store.TryGetValue(key, out var val) && val is T typed)
                return Task.FromResult<T?>(typed);
            return Task.FromResult<T?>(default);
        }

        public Task SetAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class
        {
            Store[key] = value;
            return Task.CompletedTask;
        }

        public Task<bool> TryAddAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class
        {
            if (Store.ContainsKey(key))
                return Task.FromResult(false);
            Store[key] = value;
            return Task.FromResult(true);
        }

        public Task<long> SetMaxAsync(
            string key,
            long value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        ) => Task.FromResult(value);

        public Task<long?> GetLongAsync(string key, CancellationToken ct = default) =>
            Task.FromResult<long?>(null);

        public Task RemoveAsync(string key, CancellationToken ct = default)
        {
            Store.Remove(key);
            return Task.CompletedTask;
        }

        public Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task<T> GetOrCreateAsync<T>(
            string key,
            Func<Task<T>> factory,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class => factory();

        public Task<bool> ExistsAsync(string key, CancellationToken ct = default) =>
            Task.FromResult(Store.ContainsKey(key));
    }

    private sealed class MockServiceProvider : IServiceProvider
    {
        private readonly ICacheService _cache;

        public MockServiceProvider(ICacheService cache) => _cache = cache;

        public object? GetService(Type serviceType)
        {
            if (serviceType == typeof(ICacheService))
                return _cache;
            return null;
        }
    }

    #endregion

    #region Policy Validation Helper

    public static List<string> ValidateCommandType(Type type)
    {
        var violations = new List<string>();

        if (type.IsAbstract || type.IsInterface)
            return violations;

        bool isCommand =
            typeof(ICommand).IsAssignableFrom(type)
            || type.GetInterfaces()
                .Any(i =>
                    i.Name == "ICommand"
                    || (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(ICommand<>))
                );

        if (!isCommand)
            return violations;

        bool implementsIdempotent = typeof(IIdempotentCommand).IsAssignableFrom(type);
        var naturalAttr = type.GetCustomAttribute<NaturallyIdempotentAttribute>(inherit: false);
        var exemptAttr = type.GetCustomAttribute<IdempotencyExemptAttribute>(inherit: false);

        if (!implementsIdempotent && naturalAttr == null && exemptAttr == null)
        {
            violations.Add(
                $"Command '{type.Name}' lacks an explicit idempotency policy (must implement IIdempotentCommand, [NaturallyIdempotent], or [IdempotencyExempt])."
            );
            return violations;
        }

        string? reason = naturalAttr?.Reason ?? exemptAttr?.Reason;
        if (reason != null)
        {
            if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 10)
            {
                violations.Add(
                    $"Command '{type.Name}' has insufficient idempotency justification reason: '{reason}' (must be >= 10 chars)."
                );
            }
            else
            {
                string lower = reason.Trim().ToLowerInvariant();
                if (
                    lower.Contains("todo")
                    || lower.Contains("tbd")
                    || lower.Contains("boilerplate")
                    || lower == "reason"
                    || lower == "none"
                )
                {
                    violations.Add(
                        $"Command '{type.Name}' has boilerplate idempotency justification reason: '{reason}'."
                    );
                }
            }
        }

        return violations;
    }

    #endregion

    #region Red-Green Proof Tests

    [Fact]
    public void RedProof_Unannotated_Command_Is_Flagged_As_Violation()
    {
        var violations = ValidateCommandType(typeof(DummyUnannotatedCommand));

        violations.Should().NotBeEmpty();
        violations[0].Should().Contain("lacks an explicit idempotency policy");
    }

    [Theory]
    [InlineData(typeof(DummyTodoReasonCommand), "boilerplate")]
    [InlineData(typeof(DummyShortReasonCommand), "insufficient")]
    [InlineData(typeof(DummyBoilerplateExemptCommand), "boilerplate")]
    public void RedProof_Boilerplate_Or_Short_Reason_Is_Flagged_As_Violation(
        Type commandType,
        string expectedErrorSubstr
    )
    {
        var violations = ValidateCommandType(commandType);

        violations.Should().NotBeEmpty();
        violations[0].Should().Contain(expectedErrorSubstr);
    }

    [Theory]
    [InlineData(typeof(DummyValidIdempotentCommand))]
    [InlineData(typeof(DummyValidNaturalCommand))]
    [InlineData(typeof(DummyValidExemptCommand))]
    public void GreenProof_Valid_Command_Policies_Pass_Without_Violations(Type commandType)
    {
        var violations = ValidateCommandType(commandType);

        violations.Should().BeEmpty();
    }

    #endregion

    #region Contract & Behavior Safety Tests

    [Fact]
    public async Task KeyPolicy_RequiresIdempotencyKey_Returns_BadRequest_When_Key_Is_Missing()
    {
        var cache = new InMemoryMockCacheService();
        var provider = new MockServiceProvider(cache);

        var behavior = new IdempotencyBehavior<DummyStrictKeyCommand, Result<Guid>>(
            provider,
            NullLogger<IdempotencyBehavior<DummyStrictKeyCommand, Result<Guid>>>.Instance
        );

        var command = new DummyStrictKeyCommand("MissingKey");

        var response = await behavior.Handle(
            command,
            () => Task.FromResult(Result<Guid>.Success(Guid.NewGuid())),
            CancellationToken.None
        );

        response.IsFailure.Should().BeTrue();
        response.Error.Type.Should().Be(ErrorType.Validation);
        response.Error.Message.Should().Contain("Idempotency-Key");
    }

    [Fact]
    public async Task CreateLeadCommand_With_RequiresIdempotencyKey_Returns_BadRequest_When_Key_Is_Omitted()
    {
        var cache = new InMemoryMockCacheService();
        var provider = new MockServiceProvider(cache);

        var behavior = new IdempotencyBehavior<
            CRM.Application.Commands.Leads.CreateLeadCommand,
            Result<CRM.Application.DTOs.Leads.CrmLeadDto>
        >(
            provider,
            NullLogger<
                IdempotencyBehavior<
                    CRM.Application.Commands.Leads.CreateLeadCommand,
                    Result<CRM.Application.DTOs.Leads.CrmLeadDto>
                >
            >.Instance
        );

        var command = new CRM.Application.Commands.Leads.CreateLeadCommand(
            CompanyName: "Acme Corp",
            SubmissionContactName: "John Doe",
            SubmissionEmail: "john@example.com",
            IdempotencyKey: null
        );

        var response = await behavior.Handle(
            command,
            () => Task.FromResult(Result.Success<CRM.Application.DTOs.Leads.CrmLeadDto>(null!)),
            CancellationToken.None
        );

        response.IsFailure.Should().BeTrue();
        response.Error.Type.Should().Be(ErrorType.Validation);
        response.Error.Code.Should().Be(Core.Application.Localization.ErrorCodes.Required);
        response.Error.Message.Should().Contain("Idempotency-Key");
    }

    [Fact]
    public async Task NonCacheable_Response_Safety_Stores_Receipt_Without_Leaking_Snapshot()
    {
        var cache = new InMemoryMockCacheService();
        var provider = new MockServiceProvider(cache);

        var behavior = new IdempotencyBehavior<DummyNonCacheableCommand, Result<Guid>>(
            provider,
            NullLogger<IdempotencyBehavior<DummyNonCacheableCommand, Result<Guid>>>.Instance
        );

        var expectedId = Guid.NewGuid();
        var command = new DummyNonCacheableCommand("NonCacheableData");

        var response = await behavior.Handle(
            command,
            () => Task.FromResult(Result<Guid>.Success(expectedId)),
            CancellationToken.None
        );

        response.IsSuccess.Should().BeTrue();
        response.Value.Should().Be(expectedId);

        // Verify receipt is stored with NULL SnapshotJson and IsNonReplayableSecret == true
        var receipt = cache.Store.Values.OfType<PipelineIdempotencyReceipt>().FirstOrDefault();
        receipt.Should().NotBeNull();
        receipt!.SnapshotJson.Should().BeNull();
        receipt.IsNonReplayableSecret.Should().BeTrue();
    }

    [Fact]
    public async Task DuplicateKey_On_NonCacheable_Secret_Command_Returns_409_Conflict_Without_ReExecuting_SideEffect()
    {
        var cache = new InMemoryMockCacheService();
        var provider = new MockServiceProvider(cache);

        var behavior = new IdempotencyBehavior<DummyNonCacheableCommand, Result<Guid>>(
            provider,
            NullLogger<IdempotencyBehavior<DummyNonCacheableCommand, Result<Guid>>>.Instance
        );

        var firstId = Guid.NewGuid();
        var command = new DummyNonCacheableCommand("SecretCredentialPayload");
        var executionCount = 0;

        // First call: executes handler, returns token/id
        var firstResponse = await behavior.Handle(
            command,
            () =>
            {
                executionCount++;
                return Task.FromResult(Result<Guid>.Success(firstId));
            },
            CancellationToken.None
        );

        firstResponse.IsSuccess.Should().BeTrue();
        executionCount.Should().Be(1);

        // Second call with IDENTICAL key & payload: must NOT re-execute, must return 409 Conflict
        var secondResponse = await behavior.Handle(
            command,
            () =>
            {
                executionCount++;
                return Task.FromResult(Result<Guid>.Success(Guid.NewGuid()));
            },
            CancellationToken.None
        );

        // Verify side effect was NOT executed a second time!
        executionCount.Should().Be(1);

        // Verify deterministic 409 Conflict with non-replayable secret error code
        secondResponse.IsFailure.Should().BeTrue();
        secondResponse.Error.Type.Should().Be(ErrorType.Conflict);
        secondResponse.Error.Code.Should().Be("idempotency.non_replayable_secret");
    }

    [Fact]
    public async Task Streaming_Response_Safety_Does_Not_Cache_Stream_Snapshot()
    {
        var cache = new InMemoryMockCacheService();
        var provider = new MockServiceProvider(cache);

        var behavior = new IdempotencyBehavior<DummyStreamCommand, Result<Stream>>(
            provider,
            NullLogger<IdempotencyBehavior<DummyStreamCommand, Result<Stream>>>.Instance
        );

        using var memoryStream = new MemoryStream();
        var command = new DummyStreamCommand("StreamTest");

        var response = await behavior.Handle(
            command,
            () => Task.FromResult(Result<Stream>.Success((Stream)memoryStream)),
            CancellationToken.None
        );

        response.IsSuccess.Should().BeTrue();

        // Stream cannot be serialized into snapshot
        var receipt = cache.Store.Values.OfType<PipelineIdempotencyReceipt>().FirstOrDefault();
        receipt.Should().NotBeNull();
        receipt!.SnapshotJson.Should().BeNull();
    }

    [Fact]
    public void Secret_Returning_Commands_Must_Implement_IContainsSecretsInResponse()
    {
        var secretCommandTypes = new[]
        {
            typeof(Identity.Application.Commands.Auth.UserLoginCommand),
            typeof(Identity.Application.Commands.Auth.CompleteSamlLoginCommand),
            typeof(Identity.Application.Commands.Auth.AuthenticateExternalSamlUserCommand),
            typeof(Identity.Application.Commands.Auth.ExternalLoginCommand),
            typeof(Identity.Application.Commands.Auth.VerifyPhoneOtpLoginCommand),
            typeof(Identity.Application.Commands.Auth.VerifyMagicLinkLoginCommand),
            typeof(Identity.Application.Commands.Signup.VerifySignupOtpCommand),
            typeof(Identity.Application.Commands.Signup.RegisterTenantSelfServiceCommand),
            typeof(Identity.Application.Commands.Signup.ConsumeSignupSessionCommand),
            typeof(Venue.Application.Commands.ExchangeGuestSessionCommand),
            typeof(Venue.Application.Commands.GenerateGuestAccessCommand),
            typeof(Entitlements.Application.Commands.Billing.CreateCheckoutSession.CreateCheckoutSessionCommand),
            typeof(Entitlements.Application.Commands.Billing.CreateSignupCheckoutSession.CreateSignupCheckoutSessionCommand),
            typeof(Entitlements.Application.Commands.Billing.CreateBillingPortal.CreateBillingPortalCommand),
            typeof(Entitlements.Application.Commands.Billing.CreatePaymentLink.CreatePaymentLinkCommand),
            typeof(Identity.Application.Commands.CustomerAccount.CustomerAccountLoginCommand),
            typeof(Identity.Application.Commands.Auth.RefreshTokenCommand),
            typeof(Identity.Application.Commands.Auth.VerifyCustomerAccount2FACommand),
            typeof(Identity.Application.Commands.Auth.Enable2FACommand),
            typeof(Identity.Application.Commands.Auth.Verify2FACommand),
            typeof(Identity.Application.Commands.Auth.RegenerateBackupCodesCommand),
            typeof(Identity.Application.Commands.OAuthApplication.CreateOAuthApplicationCommand),
            typeof(Identity.Application.Commands.OAuthApplication.RegenerateOAuthSecretCommand),
            typeof(Integrations.Application.Commands.CreateApiKeyCommand),
            typeof(Integrations.Application.Commands.RotateApiKeyCommand),
            typeof(Plugins.Application.Commands.Auth.ExchangePluginToken.ExchangePluginTokenCommand),
            typeof(Core.Application.Features.Webhooks.Commands.CreateWebhookSubscriptionCommand),
            typeof(Core.Application.Features.Webhooks.Commands.RotateWebhookSecretCommand),
            typeof(Academy.Application.Commands.RotateAthleteQrCommand),
        };

        foreach (var type in secretCommandTypes)
        {
            typeof(IContainsSecretsInResponse)
                .IsAssignableFrom(type)
                .Should()
                .BeTrue(
                    because: $"Command '{type.Name}' returns secrets or access tokens and must implement IContainsSecretsInResponse to prevent cached replay."
                );
        }
    }

    [Fact]
    public void GenericScan_Commands_Returning_Sensitive_Properties_Must_Implement_IContainsSecretsInResponse()
    {
        var assembliesToScan = AppDomain
            .CurrentDomain.GetAssemblies()
            .Where(a =>
                !a.IsDynamic
                && a.FullName != null
                && (a.FullName.Contains(".Application") || a.FullName.Contains("Core.Application"))
            )
            .Distinct()
            .ToList();

        var sensitiveKeywords = new[]
        {
            "token",
            "secret",
            "password",
            "apikey",
            "code",
            "url",
            "link",
            "credentials",
        };
        var benignKeywords = new[]
        {
            "errorcode",
            "statuscode",
            "reasoncode",
            "countrycode",
            "currencycode",
            "postalcode",
            "zipcode",
            "dialcode",
            "callingcode",
            "colorcode",
            "sortcode",
            "languagecode",
            "avatarurl",
            "pitchphotourl",
            "logourl",
            "documenturl",
            "imageurl",
            "fileurl",
            "iconurl",
            "photourl",
            "sourcecode",
            "commercialtiercode",
            "sportcode",
            "count",
            "linked",
        };

        var reviewedSafeCommands = new HashSet<string>
        {
            // Identity: Return status or confirmation, OTP sent out-of-band via email/SMS, no secret in response
            "RequestPasswordResetCommand",
            "UserRequestPasswordResetCommand",
            "SendSignupOtpCommand",
            "SendEmailVerificationCommand",
            "SendPhoneVerificationCommand",
            "ResetPasswordWithOtpCommand",
            "UserResetPasswordWithOtpCommand",
            "ChangeUserPasswordCommand",
            "ResetUserPasswordCommand",
            "RequestPhoneOtpLoginCommand",
            "RequestMagicLinkLoginCommand",
            "VerifyPasskeyAuthenticationCommand",
            "BeginPasskeyRegistrationCommand",
            "BeginPasskeyAuthenticationCommand",
            "CreateQrSessionCommand",
            "ApproveQrSessionCommand",
            "RejectQrSessionCommand",
            "ValidatePromoCodeCommand",
            "ValidateTenantPromotionCodeCommand",
            "RefreshOnboardingLinkCommand",
            "SendGuestLinkCommand",
            "CreateTenantCommand",
            "AddTenantDomainCommand",
            "UpdateTenantDomainCommand",
            "VerifyTenantDomainCommand",
            // CRM: Returns opportunity/contact metadata, no credentials returned
            "CloseOpportunityCommand",
            "LinkContactToLeadCommand",
            // Self-service onboarding / tenant setup
            "AssignEditionSelfServiceCommand",
            "CreateConnectAccountCommand",
            "InitializeTenantEncryptionKeyCommand",
            // CatalogPricing: Tax category code is a business identifier (e.g. VAT20)
            "CreateTaxCategoryCommand",
            // Core Email: Attachment URL is a storage resource URL, not a credential
            "UploadEmailAttachmentCommand",
            // Account security metadata (dates/counts, not plaintext secrets)
            "UpdateAccountSecurityCommand",
            // Personal access token response exposes its public prefix, never the token secret.
            "UpdatePersonalAccessTokenCommand",
            // Account HR dossier: StaffCode is an operational staff identifier, not a credential
            "UpdateAccountDossierCommand",
            // CRM Pipelines: Business codes (slugs), not credentials
            "UpdateCrmTenantSettingsCommand",
            "UpdateCrmUserPreferencesCommand",
            "ActivatePipelineCommand",
            "CreatePipelineCommand",
            "ReplacePipelineStageCommand",
            "UpdateDefaultPipelineCommand",
            "UpdatePipelineCommand",
            // Academy: Operational metadata (curriculum codes/URLs/IDs, not credentials)
            "CreateProgramCommand",
            "PublishProgramCommand",
            "CreateTrainingGroupCommand",
            "UpdateTrainingGroupCommand",
            // HRMS: Operational codes, leave/compensation codes, and interview venue metadata (not credentials)
            "CreateHrmsProjectCommand",
            "UpdateHrmsProjectCommand",
            "ChangeHrmsProjectStatusCommand",
            "CreateConstructionSiteCommand",
            "UpdateConstructionSiteCommand",
            "ChangeConstructionSiteStatusCommand",
            "AssignStaffToProjectCommand",
            "EndProjectStaffAssignmentCommand",
            "CalculateEndOfServiceSettlementCommand",
            "UpdateEndOfServiceClearanceCommand",
            "ApproveEndOfServiceSettlementCommand",
            "FinalizeEndOfServiceSettlementCommand",
            "CancelEndOfServiceSettlementCommand",
            "CreateEmployeeAdvanceCommand",
            "SubmitEmployeeAdvanceCommand",
            "ApproveEmployeeAdvanceCommand",
            "RejectEmployeeAdvanceCommand",
            "DisburseEmployeeAdvanceCommand",
            "CancelEmployeeAdvanceCommand",
            "CreateEmployeePenaltyCommand",
            "ApproveEmployeePenaltyCommand",
            "RejectEmployeePenaltyCommand",
            "WaiveEmployeePenaltyCommand",
            "IssueEmployeeCustodyCommand",
            "ReturnEmployeeCustodyCommand",
            "CreateDailyWageEntryCommand",
            "SubmitDailyWageEntryCommand",
            "ApproveDailyWageEntryCommand",
            "RejectDailyWageEntryCommand",
            "SetOpeningBalanceCommand",
            "CalculateAnnualEntitlementCommand",
            "SubmitLeaveRequestCommand",
            "ApproveLeaveRequestCommand",
            "RejectLeaveRequestCommand",
            "CancelLeaveRequestCommand",
            "CreateLeaveTypeCommand",
            "UpdateLeaveTypeCommand",
            "RecordLeaveSettlementCommand",
            "ChangeCandidateStatusCommand",
            "ScheduleCandidateInterviewCommand",
            "RescheduleCandidateInterviewCommand",
            "CancelCandidateInterviewCommand",
            "EvaluateCandidateInterviewCommand",
            "ConvertCandidateToEmployeeCommand",
            "CancelCompensationComponentCommand",
            "CreateCompensationComponentCommand",
            "ReviseCompensationComponentCommand",
            "UpdateCompensationComponentCommand",
        };

        var violations = new List<string>();

        foreach (var assembly in assembliesToScan)
        {
            Type[] types;
            try
            {
                types = assembly.GetExportedTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types.Where(t => t != null).ToArray()!;
            }

            foreach (var type in types)
            {
                if (type.IsAbstract || type.IsInterface || type.FullName == null)
                    continue;
                if (type.FullName.Contains("Test") || type.FullName.Contains("<>c"))
                    continue;

                var cmdInterface = type.GetInterfaces()
                    .FirstOrDefault(i =>
                        i == typeof(ICommand)
                        || (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(ICommand<>))
                    );
                if (cmdInterface == null)
                    continue;

                Type? responseType = null;
                if (cmdInterface.IsGenericType)
                {
                    responseType = cmdInterface.GetGenericArguments()[0];
                    if (
                        responseType.IsGenericType
                        && (
                            responseType.Name.StartsWith("Result")
                            || responseType.Name.StartsWith("Task")
                        )
                    )
                    {
                        responseType = responseType.GetGenericArguments()[0];
                    }
                }

                if (
                    responseType == null
                    || responseType == typeof(Result)
                    || responseType.Name == "Unit"
                    || responseType.IsPrimitive
                    || responseType == typeof(string)
                    || responseType == typeof(Guid)
                )
                {
                    continue;
                }

                var props = responseType.GetProperties(BindingFlags.Public | BindingFlags.Instance);
                var flaggedProps = new List<string>();

                foreach (var prop in props)
                {
                    var propLower = prop.Name.ToLowerInvariant();
                    if (benignKeywords.Any(b => propLower.Contains(b)))
                        continue;

                    if (sensitiveKeywords.Any(k => propLower.Contains(k)))
                    {
                        flaggedProps.Add(prop.Name);
                    }
                }

                if (flaggedProps.Count > 0)
                {
                    bool implementsSecret = typeof(IContainsSecretsInResponse).IsAssignableFrom(
                        type
                    );
                    if (!implementsSecret && !reviewedSafeCommands.Contains(type.Name))
                    {
                        violations.Add(
                            $"Command '{type.Name}' returns response type '{responseType.Name}' with sensitive properties [{string.Join(", ", flaggedProps)}] but does NOT implement IContainsSecretsInResponse and is not in reviewed safe list."
                        );
                    }
                }
            }
        }

        violations
            .Should()
            .BeEmpty(
                because: "Any command returning sensitive properties must implement IContainsSecretsInResponse to prevent cached replay:\n"
                    + string.Join("\n", violations)
            );
    }

    #endregion

    #region Universal Monorepo Assembly Governance Scan

    [Fact]
    public void All_Mutating_Commands_In_Referenced_Assemblies_Must_Declare_Idempotency_Policy()
    {
        var assembliesToScan = AppDomain
            .CurrentDomain.GetAssemblies()
            .Where(a =>
                !a.IsDynamic
                && a.FullName != null
                && (a.FullName.Contains(".Application") || a.FullName.Contains("Core.Application"))
            )
            .Distinct()
            .ToList();

        var allViolations = new List<string>();

        foreach (var assembly in assembliesToScan)
        {
            Type[] types;
            try
            {
                types = assembly.GetExportedTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types.Where(t => t != null).ToArray()!;
            }

            foreach (var type in types)
            {
                if (
                    type.FullName != null
                    && (type.FullName.Contains("Test") || type.FullName.Contains("<>c"))
                )
                    continue;

                allViolations.AddRange(ValidateCommandType(type));
            }
        }

        allViolations
            .Should()
            .BeEmpty(
                because: "Every mutating command in the platform must declare an explicit idempotency policy:\n"
                    + string.Join("\n", allViolations)
            );
    }

    #endregion
}
