using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.DTOs;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;
using CustomFields.Infrastructure.Persistence.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TestCommon.Authorization;
using Xunit;

namespace API.IntegrationTests.CustomFields;

/// <summary>
/// Wave 2 Step 2.5 Task 11 -- the ONLY automated proof, in this whole plan, that Task 1's
/// migration is real. Every other test in this step (drift tests, dispatch-symmetry tests,
/// preset tests) runs against EF InMemory and never touches an actual database, so none of
/// them can catch a migration that failed to apply, an EF mapping that doesn't match the
/// generated DDL, or a column-length mismatch that only a real provider enforces (Oracle's
/// VARCHAR2-vs-CLOB cliff, specifically -- see Task 1's own report). This file, against a
/// real Testcontainers-Postgres instance, proves four distinct failure modes a mocked/
/// InMemory suite structurally cannot:
///
/// 1. <see cref="CreateThenReadBack_ShouldRoundTripValidatorKindAndValidatorParam_ThroughARealDatabase"/> --
///    the columns round-trip. A Text field is created with a ValidatorKind AND a
///    ValidatorParam, then read back through a FRESH context (never the one the write went
///    through, same discipline as every other file in this directory) via the real
///    CustomFieldRepository. If Task 1's migration hadn't actually applied, or the EF
///    property mapping in CustomFieldConfiguration.cs were wrong, this is the only place in
///    the whole plan that would fail.
/// 2. Five Facts prefixed <c>CreateCustomField_ShouldReturn422_ThroughTheRealHttpPipeline_</c> --
///    the definition-time gates (ValidatorKindOwnership.ValidateValidator, wired into
///    CreateCustomFieldCommandHandler by Task 2) return 422 through the REAL controller
///    action and the REAL API.Extensions.ErrorResultExtensions.ErrorResult / ErrorResponse.FromError
///    mapping -- not merely as an Error record with ErrorType.Validation, which is all a
///    handler-level test (e.g. CustomFieldValidatorOwnershipDriftTests) can ever prove. Each
///    covers one distinct rejection reason cited in this task's brief: a validator on a
///    non-Text field, an undefined enum integer (TRAP 2), a missing param on a parameterized
///    kind, a param on a non-parameterized kind, and an unsupported PostalCode country.
///    ErrorResponse.FromError maps ErrorType.Validation to 422 specifically BECAUSE
///    Error.Validation was used rather than Error.Problem/Error.Forbidden/an uncaught
///    exception -- asserting the wire status code is what actually pins that choice; asserting
///    only the Error's Type enum would not catch a future ErrorResponse.FromError regression
///    that silently changed the Validation-&gt;422 mapping.
/// 3. <see cref="SaveValues_ShouldReturn422_ThroughTheRealHttpPipeline_NotA500_WhenTheAttachedValidatorRejectsTheSubmittedValue"/> --
///    the SAME real-HTTP-pipeline proof, one level down: a value that violates an attached
///    validator (SwiftBic, Task 3's own proof-of-concept preset) must fail with a clean 422
///    through CustomFieldValuesController.SaveValues, not an uncaught-exception 500 -- the
///    exact regression TextValueTypeHandler.Validate's fail-closed contract (R12/TRAP 14)
///    exists to prevent, proven here against a real database instead of an InMemory one.
/// 4. <see cref="CreateCustomField_ShouldRejectTheUaeCountryCode_WithADedicatedMessage_DistinctFromTheGenericUnsupportedCountryMessage"/> --
///    Task 7's post-implementation R9 correction (AE has no national postal-code system, so
///    it is rejected with its own explanatory <c>customFields.postalCodeCountryUaeUnsupported</c>
///    key rather than folded into the generic <c>customFields.postalCodeCountryUnsupported</c>
///    "pick from the list" message) is pinned end to end: both messages are read off the real
///    <see cref="ErrorResponse"/> the real controller mapping produced, and asserted distinct.
///
/// Structural conventions match every other file in this directory: real repositories
/// wrapping a real <see cref="PostgreSqlCustomFieldsDbContext"/>, hand-written fakes (never
/// NSubstitute) for cross-cutting abstractions, and a fresh context per write/read so no
/// scenario accidentally asserts against the same in-memory context instance it wrote
/// through. What's new here, because this task specifically requires proving the HTTP-layer
/// status-code mapping rather than just a handler's <see cref="Result"/>: a hand-written
/// <see cref="ISender"/> (<see cref="RealHandlerSender"/> below) that forwards straight into
/// the real, Postgres-backed command handlers built the same way this directory's other
/// files build them, so the real <see cref="CustomFieldsController"/>/
/// <see cref="CustomFieldValuesController"/> action methods -- and, critically, their
/// production <c>this.ErrorResult(result.Error)</c> calls -- are what's actually under test,
/// not a mock standing in for them. This project has no authenticated-HttpClient test
/// infrastructure ([Authorize]/[OperationalUserOnly]/[PermissionRequired] all gate on ASP.NET Core's
/// real middleware pipeline, which TestWebApplicationFactory.cs -- a file this task does not
/// own -- does not currently offer a bypass for); invoking the controller action methods
/// directly is what exercises the real production HTTP-mapping code without requiring changes
/// to shared test infrastructure outside this task's one-file ownership boundary.
///
/// DOCKER IS NOT AVAILABLE IN THIS ENVIRONMENT. This file compiles (verified via
/// `scripe build backend`) but does not and cannot run here -- `scripe test backend` filters
/// this entire project out by design (see this plan's Global Constraints). Every assertion
/// below is written to run for real on the first machine that has Docker, exactly like every
/// other file in this directory; none has been weakened or hedged to accommodate not running.
/// </summary>
[Collection("DatabaseCollection")]
public sealed class ValidatorKindIntegrationTests : BaseIntegrationTest
{
    private const string EntityTypeKey = "contacts.person";

    public ValidatorKindIntegrationTests(TestWebApplicationFactory factory)
        : base(factory) { }

    // ------------------------------------------------------------------
    // Proof 1: the columns round-trip against a real database.
    // ------------------------------------------------------------------

    [Fact]
    public async Task CreateThenReadBack_ShouldRoundTripValidatorKindAndValidatorParam_ThroughARealDatabase()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);

        Result<string> createResult;
        await using (var createContext = CreateCustomFieldsContext(tenantId))
        {
            var handler = BuildCreateHandler(createContext, currentUser);
            createResult = await handler.Handle(
                new CreateCustomFieldCommand(
                    EntityTypeKey,
                    "home_postal_code",
                    "Home Postal Code",
                    null,
                    null,
                    null,
                    CustomFieldValueType.Text,
                    false,
                    null,
                    0,
                    false,
                    ValidatorKind: ValidatorKind.PostalCode,
                    ValidatorParam: "EG"
                ),
                CancellationToken.None
            );
        }

        createResult.IsSuccess.Should().BeTrue();
        var id = Guid.Parse(createResult.Value);

        // Fresh context, never the one the write went through above -- same discipline as
        // every other round-trip test in this directory. Reading the repository/entity
        // directly (rather than through the mapper/response DTO) is deliberate: this proves
        // the migration applied and the EF property mapping in CustomFieldConfiguration.cs is
        // correct, which is exactly what Task 1's own DDL cannot be proven real without.
        await using var readContext = CreateCustomFieldsContext(tenantId);
        var repository = new CustomFieldRepository(readContext);
        var entity = await repository.GetByIdAsync(id, CancellationToken.None);

        entity.Should().NotBeNull();
        entity!.ValidatorKind.Should().Be(ValidatorKind.PostalCode);
        entity.ValidatorParam.Should().Be("EG");
    }

    // ------------------------------------------------------------------
    // Proof 2: the definition-time gates return 422 through the REAL HTTP pipeline (the
    // real CustomFieldsController.CreateCustomField action + the real ErrorResult mapping),
    // one Fact per distinct rejection reason.
    // ------------------------------------------------------------------

    [Fact]
    public async Task CreateCustomField_ShouldReturn422_ThroughTheRealHttpPipeline_WhenAValidatorIsAttachedToANonTextField()
    {
        var controller = BuildCustomFieldsController(Guid.NewGuid());

        // D4: validators are Text-only. Iban is a legal, well-formed ValidatorKind on its
        // own -- the ONLY thing wrong here is attaching it to a Number field.
        var request = new CreateCustomFieldRequest(
            EntityTypeKey,
            "jersey_number",
            "Jersey Number",
            null,
            null,
            null,
            CustomFieldValueType.Number,
            false,
            null,
            0,
            ValidatorKind: ValidatorKind.Iban
        );

        var actionResult = await controller.CreateCustomField(request, CancellationToken.None);

        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        ((ErrorResponse)objectResult.Value!).ErrorCode.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public async Task CreateCustomField_ShouldReturn422_ThroughTheRealHttpPipeline_WhenValidatorKindIsAnUndefinedEnumInteger()
    {
        var controller = BuildCustomFieldsController(Guid.NewGuid());

        // TRAP 2 / fact sheet §4.5: JsonStringEnumConverter is registered with
        // AllowIntegerValues defaulting to true, so an out-of-range integer deserializes
        // cleanly onto the nullable ValidatorKind property and must be rejected explicitly
        // (Enum.IsDefined), not left to fail open.
        var request = new CreateCustomFieldRequest(
            EntityTypeKey,
            "bio",
            "Bio",
            null,
            null,
            null,
            CustomFieldValueType.Text,
            false,
            null,
            0,
            ValidatorKind: (ValidatorKind)999
        );

        var actionResult = await controller.CreateCustomField(request, CancellationToken.None);

        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        ((ErrorResponse)objectResult.Value!).ErrorCode.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public async Task CreateCustomField_ShouldReturn422_ThroughTheRealHttpPipeline_WhenAParameterizedKindHasNoParam()
    {
        var controller = BuildCustomFieldsController(Guid.NewGuid());

        // NumericRange is one of the 6 parameterized kinds (ValidatorKindOwnership's
        // ParameterizedKinds set) -- omitting ValidatorParam entirely must be rejected.
        var request = new CreateCustomFieldRequest(
            EntityTypeKey,
            "score",
            "Score",
            null,
            null,
            null,
            CustomFieldValueType.Text,
            false,
            null,
            0,
            ValidatorKind: ValidatorKind.NumericRange
        );

        var actionResult = await controller.CreateCustomField(request, CancellationToken.None);

        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        ((ErrorResponse)objectResult.Value!).ErrorCode.Should().Be(ErrorCodes.Required);
    }

    [Fact]
    public async Task CreateCustomField_ShouldReturn422_ThroughTheRealHttpPipeline_WhenANonParameterizedKindHasAParam()
    {
        var controller = BuildCustomFieldsController(Guid.NewGuid());

        // SwiftBic is one of the 7 fixed-format kinds -- it must NOT carry a param.
        var request = new CreateCustomFieldRequest(
            EntityTypeKey,
            "swift_code",
            "SWIFT Code",
            null,
            null,
            null,
            CustomFieldValueType.Text,
            false,
            null,
            0,
            ValidatorKind: ValidatorKind.SwiftBic,
            ValidatorParam: "unexpected"
        );

        var actionResult = await controller.CreateCustomField(request, CancellationToken.None);

        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        ((ErrorResponse)objectResult.Value!).ErrorCode.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public async Task CreateCustomField_ShouldReturn422_ThroughTheRealHttpPipeline_WhenThePostalCodeCountryIsUnsupported()
    {
        var controller = BuildCustomFieldsController(Guid.NewGuid());

        // R9: v1 ships exactly EG/SA/US/GB/DE/FR/CA. "XX" is well-formed (2 ASCII letters)
        // but not on the list -- the generic unsupported-country rejection, distinct from
        // the dedicated AE one pinned separately below.
        var request = new CreateCustomFieldRequest(
            EntityTypeKey,
            "postal_xx",
            "Postal Code",
            null,
            null,
            null,
            CustomFieldValueType.Text,
            false,
            null,
            0,
            ValidatorKind: ValidatorKind.PostalCode,
            ValidatorParam: "XX"
        );

        var actionResult = await controller.CreateCustomField(request, CancellationToken.None);

        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        ((ErrorResponse)objectResult.Value!).ErrorCode.Should().Be(ErrorCodes.InvalidFormat);
    }

    // ------------------------------------------------------------------
    // Proof 3: a value that violates an attached validator fails with a clean 422 through
    // the real HTTP pipeline (CustomFieldValuesController.SaveValues), not an uncaught-
    // exception 500.
    // ------------------------------------------------------------------

    [Fact]
    public async Task SaveValues_ShouldReturn422_ThroughTheRealHttpPipeline_NotA500_WhenTheAttachedValidatorRejectsTheSubmittedValue()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = ValuesEditor(tenantId);
        var ownerId = Guid.NewGuid();

        // Setup: create a Text field with SwiftBic attached (Task 3's own proof-of-concept
        // preset), via the real Create handler directly -- this test's subject is SaveValues,
        // not Create, which proof 2 above already covers through the HTTP pipeline.
        Result<string> createResult;
        await using (var createContext = CreateCustomFieldsContext(tenantId))
        {
            var handler = BuildCreateHandler(createContext, currentUser);
            createResult = await handler.Handle(
                new CreateCustomFieldCommand(
                    EntityTypeKey,
                    "bank_swift",
                    "Bank SWIFT Code",
                    null,
                    null,
                    null,
                    CustomFieldValueType.Text,
                    false,
                    null,
                    0,
                    false,
                    ValidatorKind: ValidatorKind.SwiftBic
                ),
                CancellationToken.None
            );
        }
        createResult.IsSuccess.Should().BeTrue();

        var controller = BuildCustomFieldValuesController(tenantId, currentUser);

        // "1234567" is 7 chars (under SwiftBic's own 11-char cap, so this reaches the
        // pattern match rather than the per-kind length guard) and does not match
        // ^[A-Z]{6}[A-Z0-9]{2}([A-Z0-9]{3})?$ -- a genuinely malformed SWIFT/BIC code.
        var request = new SaveCustomFieldValuesRequest(
            new Dictionary<string, object?> { ["bank_swift"] = "1234567" }
        );

        var actionResult = await controller.SaveValues(
            EntityTypeKey,
            ownerId.ToString(),
            request,
            CancellationToken.None
        );

        // The whole point of this proof: TextValueTypeHandler.Validate must return
        // Error.Validation (-> 422 via ErrorResponse.FromError), never let an exception
        // escape the validation loop and land on the calling handler's DbUpdateException-only
        // catch, which would surface as an uncaught, un-localized 500.
        var objectResult = actionResult.Should().BeAssignableToAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        ((ErrorResponse)objectResult.Value!).ErrorCode.Should().Be(ErrorCodes.InvalidFormat);
    }

    // ------------------------------------------------------------------
    // Proof 4: the AE-specific rejection carries its own explanatory message, distinct from
    // the generic unsupported-country one -- Task 7's post-implementation R9 correction,
    // pinned against the real ErrorResponse the real controller mapping produced.
    // ------------------------------------------------------------------

    [Fact]
    public async Task CreateCustomField_ShouldRejectTheUaeCountryCode_WithADedicatedMessage_DistinctFromTheGenericUnsupportedCountryMessage()
    {
        var controller = BuildCustomFieldsController(Guid.NewGuid());

        var aeRequest = new CreateCustomFieldRequest(
            EntityTypeKey,
            "postal_ae",
            "Postal Code",
            null,
            null,
            null,
            CustomFieldValueType.Text,
            false,
            null,
            0,
            ValidatorKind: ValidatorKind.PostalCode,
            ValidatorParam: "AE"
        );
        var aeResult = await controller.CreateCustomField(aeRequest, CancellationToken.None);
        var aeObjectResult = aeResult.Should().BeAssignableToAndWhich<ObjectResult>().Subject;

        var genericRequest = new CreateCustomFieldRequest(
            EntityTypeKey,
            "postal_xx_2",
            "Postal Code",
            null,
            null,
            null,
            CustomFieldValueType.Text,
            false,
            null,
            0,
            ValidatorKind: ValidatorKind.PostalCode,
            ValidatorParam: "XX"
        );
        var genericResult = await controller.CreateCustomField(
            genericRequest,
            CancellationToken.None
        );
        var genericObjectResult = genericResult
            .Should()
            .BeAssignableToAndWhich<ObjectResult>()
            .Subject;

        // Both reject with the same status code and the same machine-readable ErrorCode --
        // the whole point of this proof is that they do NOT share the same human-readable
        // message, i.e. AE genuinely takes its own branch rather than the generic one
        // coincidentally matching. The PassthroughLocalizer this fixture wires everywhere in
        // this directory returns the raw i18n key verbatim (see PassthroughLocalizer below),
        // so comparing Message here is comparing i18n KEYS, not prose -- exactly what pins
        // "a dedicated key was used" rather than merely "the English text happens to differ".
        aeObjectResult.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        genericObjectResult.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);

        var aeError = (ErrorResponse)aeObjectResult.Value!;
        var genericError = (ErrorResponse)genericObjectResult.Value!;

        aeError.Message.Should().Be("customFields.postalCodeCountryUaeUnsupported");
        genericError.Message.Should().Be("customFields.postalCodeCountryUnsupported");
        aeError.Message.Should().NotBe(genericError.Message);
    }

    // ------------------------------------------------------------------
    // Controller construction -- wires the REAL CustomFieldsController/
    // CustomFieldValuesController to a hand-written ISender that forwards straight into the
    // real, Postgres-backed handlers below (RealHandlerSender), so the controller's own
    // action-method logic and its ErrorResult mapping are what's actually exercised.
    // ------------------------------------------------------------------

    private CustomFieldsController BuildCustomFieldsController(Guid tenantId)
    {
        var currentUser = ValuesEditor(tenantId);
        var sender = new RealHandlerSender(() => CreateCustomFieldsContext(tenantId), currentUser);
        return new CustomFieldsController(sender);
    }

    private CustomFieldValuesController BuildCustomFieldValuesController(
        Guid tenantId,
        FakeCurrentUser currentUser
    )
    {
        var sender = new RealHandlerSender(() => CreateCustomFieldsContext(tenantId), currentUser);
        return new CustomFieldValuesController(sender);
    }

    /// <summary>
    /// Hand-written <see cref="ISender"/> (never NSubstitute, matching this directory's own
    /// convention for every other cross-cutting dependency) that forwards each request
    /// straight into the real command handler this file already knows how to build --
    /// wrapping a real, freshly-opened <see cref="PostgreSqlCustomFieldsDbContext"/> per call,
    /// same as every other handler-construction helper in this directory. This is what lets
    /// the real <see cref="CustomFieldsController"/>/<see cref="CustomFieldValuesController"/>
    /// action methods run end to end -- DTO-to-command mapping, the real handler, and the real
    /// <c>this.ErrorResult(result.Error)</c> HTTP-status mapping -- without a full
    /// authenticated-HttpClient round trip, which this project's TestWebApplicationFactory
    /// does not currently support for [Authorize]/[OperationalUserOnly]-gated controllers (see this
    /// class's own doc comment).
    /// </summary>
    private sealed class RealHandlerSender : ISender
    {
        private readonly Func<PostgreSqlCustomFieldsDbContext> _contextFactory;
        private readonly ICurrentUser _currentUser;

        public RealHandlerSender(
            Func<PostgreSqlCustomFieldsDbContext> contextFactory,
            ICurrentUser currentUser
        )
        {
            _contextFactory = contextFactory;
            _currentUser = currentUser;
        }

        public async Task<TResponse> Send<TResponse>(
            IRequest<TResponse> request,
            CancellationToken cancellationToken
        )
        {
            switch (request)
            {
                case CreateCustomFieldCommand createCommand:
                {
                    await using var context = _contextFactory();
                    var handler = BuildCreateHandler(context, _currentUser);
                    var result = await handler.Handle(createCommand, cancellationToken);
                    return (TResponse)(object)result;
                }
                case SaveEntityCustomFieldValuesCommand saveCommand:
                {
                    await using var context = _contextFactory();
                    var handler = BuildSaveHandler(context, _currentUser);
                    var result = await handler.Handle(saveCommand, cancellationToken);
                    return (TResponse)(object)result;
                }
                default:
                    // This fixture is deliberately scoped to exactly the two command types
                    // Task 11's proofs need (Create, SaveValues) -- anything else reaching
                    // here is a test-authoring bug, not a runtime scenario this file exercises.
                    throw new NotSupportedException(
                        $"{nameof(RealHandlerSender)} (test fixture) does not wire up {request.GetType().Name}."
                    );
            }
        }

        public Task Send(IRequest request, CancellationToken cancellationToken) =>
            throw new NotSupportedException(
                $"{nameof(RealHandlerSender)} (test fixture) is not used for this overload."
            );

        public Task<object?> Send(object request, CancellationToken cancellationToken) =>
            throw new NotSupportedException(
                $"{nameof(RealHandlerSender)} (test fixture) is not used for this overload."
            );
    }

    // ------------------------------------------------------------------
    // Handler construction -- every repository + the unit of work below wraps the SAME
    // already-open DbContext passed in, so one Handle() call's writes land in one real
    // Postgres transaction (Global Constraint C4). Same convention as this directory's
    // other files.
    // ------------------------------------------------------------------

    private static CreateCustomFieldCommandHandler BuildCreateHandler(
        PostgreSqlCustomFieldsDbContext context,
        ICurrentUser currentUser
    )
    {
        var registry = BuildValueTypeHandlerRegistry();
        return new CreateCustomFieldCommandHandler(
            new CustomFieldRepository(context),
            new FakeIdEncryptionService(),
            new CustomFieldsUnitOfWork(context),
            new FakeEntityTypeRegistry(),
            new PassthroughLocalizer(),
            new FakeFeatureChecker(),
            new FieldDefinitionRepository(context),
            new FieldVersionRepository(context),
            new FieldOptionRepository(context),
            new FieldDefinitionBundleBuilder(registry),
            registry,
            new FieldGroupRepository(context),
            new FakeFieldRestrictionQuery(),
            new NonScopeIntegrationTestPolicy(currentUser)
        );
    }

    private static SaveEntityCustomFieldValuesCommandHandler BuildSaveHandler(
        PostgreSqlCustomFieldsDbContext context,
        ICurrentUser currentUser
    )
    {
        return new SaveEntityCustomFieldValuesCommandHandler(
            new CustomFieldRepository(context),
            new CustomFieldValueRepository(context),
            new FakeEntityTypeRegistry(),
            new FakeEntityExistenceRegistry(),
            currentUser,
            new FakeIdEncryptionService(),
            new CustomFieldsUnitOfWork(context),
            new PassthroughLocalizer(),
            new FieldVersionRepository(context),
            new FieldOptionRepository(context),
            new EntityFieldValueRepository(context),
            new EntityFieldValueOptionRepository(context),
            BuildValueTypeHandlerRegistry(),
            NullLogger<SaveEntityCustomFieldValuesCommandHandler>.Instance,
            new CustomFieldRestrictionResolver(
                currentUser,
                NullLogger<CustomFieldRestrictionResolver>.Instance
            ),
            new FieldVisibilityRuleLoader(
                new FieldVersionRepository(context),
                new FieldVisibilityRuleRepository(context)
            ),
            new FieldVisibilityEvaluator()
        );
    }

    /// <summary>
    /// Real registry + real handlers (Wave 2 Step 2.1, extended by Step 2.5's ValidatorKind
    /// dispatch) -- same "construct directly, no mocks" convention as every other dependency
    /// this file builds by hand, and identical to the other files in this directory.
    /// </summary>
    private static IValueTypeHandlerRegistry BuildValueTypeHandlerRegistry()
    {
        var localizer = new PassthroughLocalizer();
        return new ValueTypeHandlerRegistry(
            new IValueTypeHandler[]
            {
                new TextValueTypeHandler(localizer, NullLogger<TextValueTypeHandler>.Instance),
                new NumberValueTypeHandler(localizer),
                new BooleanValueTypeHandler(localizer),
                new DateValueTypeHandler(localizer),
                new SelectValueTypeHandler(localizer),
            }
        );
    }

    /// <summary>
    /// The caller these tests run as. Grants exactly <c>person-profiles.update</c>, the one
    /// permission SaveEntityCustomFieldValuesCommandHandler checks.
    /// CreateCustomFieldCommandHandler needs nothing (IsGlobal is false in every command here).
    /// </summary>
    private static FakeCurrentUser ValuesEditor(Guid? tenantId) =>
        FakeCurrentUser
            .Authenticated()
            .WithUsername("validator-kind-integration-test")
            .ForTenant(tenantId)
            .WithPermissions("person-profiles.update");

    private PostgreSqlCustomFieldsDbContext CreateCustomFieldsContext(Guid? tenantId)
    {
        var options = new DbContextOptionsBuilder<PostgreSqlCustomFieldsDbContext>()
            .UseNpgsql(Factory.ConnectionString)
            .Options;

        return new PostgreSqlCustomFieldsDbContext(
            options,
            new DatabaseOptions
            {
                Provider = "PostgreSql",
                ConnectionString = Factory.ConnectionString,
            },
            ValuesEditor(tenantId)
        );
    }

    // ------------------------------------------------------------------
    // Hand-written fakes (never NSubstitute -- same convention as every other file in this
    // directory) for every abstraction the handlers under test depend on. Duplicated here
    // rather than shared, per ValueTypeHandlerIntegrationTests.cs' own documented convention.
    // ------------------------------------------------------------------

    /// <summary>
    /// Returns the raw i18n key verbatim (never a translated/interpolated string) -- this is
    /// what lets proof 4 above assert on i18n KEYS rather than prose, which is the actual
    /// claim being pinned ("a dedicated key fires for AE"), same convention as every other
    /// file in this directory.
    /// </summary>
    private sealed class PassthroughLocalizer : ILocalizer
    {
        public string this[string key] => key;
        public string this[string key, object args] => key;

        public string Entity(string entityName) => entityName;

        public string NotFound(string entityName) => $"{entityName} not found";

        public string AlreadyExists(string entityName) => $"{entityName} already exists";

        public string Required(string fieldName) => $"{fieldName} is required";

        public string InvalidFormat(string fieldName) => $"{fieldName} format is invalid";

        public string CreateSuccess(string entityName) => $"{entityName} created successfully";

        public string UpdateSuccess(string entityName) => $"{entityName} updated successfully";

        public string DeleteSuccess(string entityName) => $"{entityName} deleted successfully";

        public string Plural(string key, int count, object? args = null) => key;

        public string CurrentLanguage => "en";
    }

    /// <summary>Trivial round-trip -- no real encryption, same shape as every other file in
    /// this directory's own fake.</summary>
    private sealed class FakeIdEncryptionService : IIdEncryptionService
    {
        public string Encrypt(Guid id) => id.ToString();

        public Guid Decrypt(string encryptedId) => Guid.Parse(encryptedId);

        public Guid? TryDecrypt(string encryptedId) =>
            Guid.TryParse(encryptedId, out var id) ? id : null;

        public string EncryptInt(int id) => id.ToString();

        public int DecryptInt(string encryptedId) => int.Parse(encryptedId);

        public string EncryptString(string plainText) => plainText;

        public string DecryptString(string encryptedText) => encryptedText;
    }

    /// <summary>Registers exactly the one entity type these tests need -- same shape as this
    /// directory's other files' own fixture.</summary>
    private sealed class FakeEntityTypeRegistry : IEntityTypeRegistry
    {
        private static readonly EntityTypeItem ContactPerson = new(
            EntityTypeKey,
            "Contacts",
            "Contact Person",
            "الشخص",
            "person-profiles"
        );

        public void Register(
            string key,
            string owningModule,
            string displayNameEn,
            string displayNameAr,
            string permissionResource,
            bool hasFrontendScreen = true
        )
        {
            // No-op: this fake's one entry is fixed at construction; nothing under test
            // calls Register.
        }

        public bool IsRegistered(string key) => key == ContactPerson.Key;

        public EntityTypeItem? Get(string key) => key == ContactPerson.Key ? ContactPerson : null;

        public IReadOnlyList<EntityTypeItem> GetAll() => new[] { ContactPerson };
    }

    private sealed class FakeFieldRestrictionQuery : IFieldRestrictionQuery
    {
        // Always empty: none of the tests in this file exercise Tier 1 ruling R6's
        // required-vs-restricted guard (CreateCustomFieldCommandHandler /
        // UpdateCustomFieldCommandHandler), including the cases here that DO
        // construct a command with IsRequired: true -- those must keep succeeding,
        // which "nothing is restricted anywhere" is the correct default for.
        public Task<IReadOnlySet<string>> GetFieldsRestrictedByAnyoneAsync(
            string permissionResource,
            CancellationToken ct
        ) => Task.FromResult<IReadOnlySet<string>>(new HashSet<string>());
    }

    /// <summary>Unlimited for every tenant/feature -- matches this directory's own
    /// convention for this exact fake (GetLimitAsync returning -1).</summary>
    private sealed class FakeFeatureChecker : IFeatureChecker
    {
        public Task<bool> IsEnabledAsync(
            Guid tenantId,
            string featureName,
            CancellationToken ct = default
        ) => Task.FromResult(true);

        public Task<int> GetLimitAsync(
            Guid tenantId,
            string featureName,
            CancellationToken ct = default
        ) => Task.FromResult(-1);

        public Task<int> GetTenantTierLevelAsync(Guid tenantId, CancellationToken ct = default) =>
            Task.FromResult(0);
    }

    /// <summary>Always reports the owner record as existing -- same convention as this
    /// directory's other files' own fake of this exact name.</summary>
    private sealed class FakeEntityExistenceRegistry : IEntityExistenceRegistry
    {
        // True for every key, matching ExistsAsync below: this fake exists so the owner-record check
        // is never the reason a value-type test fails.
        public bool CanAnswerFor(string entityTypeKey) => true;

        public Task<bool> ExistsAsync(
            string entityTypeKey,
            Guid entityId,
            Guid? tenantId,
            CancellationToken ct
        ) => Task.FromResult(true);

        public Task<IReadOnlySet<Guid>> ExistsBatchAsync(
            string entityTypeKey,
            IReadOnlyCollection<Guid> entityIds,
            Guid? tenantId,
            CancellationToken ct
        ) => Task.FromResult<IReadOnlySet<Guid>>(entityIds.ToHashSet());
    }
}
