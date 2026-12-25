using System.Reflection;
using System.Security.Claims;
using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using CustomFields.Application.FieldVersions;
using CustomFields.Infrastructure.Providers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NSubstitute;

namespace API.IntegrationTests.Controllers;

/// <summary>
/// Covers <see cref="FieldVersionsController"/>, the routes that made
/// <see cref="CreateFieldVersionDraftCommand"/> and <see cref="PublishFieldVersionCommand"/> reachable
/// at all — both handlers existed, worked and were tested, and neither had an HTTP route.
///
/// <para>
/// <b>No web host.</b> The controller is constructed directly with a substituted <c>ISender</c>, the
/// same choice <c>CustomFieldsSuperAdminGateTests</c> made for the handler gates: what needs pinning is
/// which command each route dispatches, what it puts on the wire, and how it renders a refusal — none
/// of which needs routing or a database to observe.
/// </para>
///
/// <para>
/// <b>The permission assertions read the permission string off the action attribute rather than
/// repeating the literal.</b> That is deliberate and load-bearing: deleting
/// <c>[PermissionRequired]</c> from either action makes <see cref="GatedPermission"/> throw, so every
/// test in the gate section fails rather than silently passing against a route that is no longer gated.
/// A permission test that hard-codes its own copy of the string cannot notice the attribute leaving.
/// </para>
/// </summary>
public sealed class FieldVersionsControllerTests
{
    private const string EncryptedFieldId =
        PrefixIdCodec.Prefix + "6f9619ff-8b86-d011-b42d-00cf4fc964ff";

    private readonly ISender _mediator = Substitute.For<ISender>();
    private readonly PrefixIdCodec _codec = new();
    private readonly FieldVersionsController _controller;

    public FieldVersionsControllerTests()
    {
        _controller = new FieldVersionsController(_mediator, _codec);
    }

    // ── Each route reaches its handler, and encrypts what it returns ─────────────

    [Fact]
    public async Task CreateDraft_DispatchesTheDraftCommand_WithTheEncryptedIdVerbatim()
    {
        var draftId = Guid.NewGuid();
        _mediator
            .Send(Arg.Any<CreateFieldVersionDraftCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new FieldVersionDraftResult(draftId, 7, 3, 4, 2)));

        var response = await _controller.CreateFieldVersionDraft(EncryptedFieldId);

        // Verbatim, still encrypted: the handler decrypts for itself, and pre-decrypting here would
        // mean two places deciding what a valid id is.
        await _mediator
            .Received(1)
            .Send(
                Arg.Is<CreateFieldVersionDraftCommand>(c => c.FieldId == EncryptedFieldId),
                Arg.Any<CancellationToken>()
            );

        var body = response
            .Should()
            .BeOfTypeAndWhich<OkObjectResult>()
            .Which.Value.Should()
            .BeOfTypeAndWhich<FieldVersionDraftResponse>()
            .Subject;

        body.DraftVersionId.Should().Be(PrefixIdCodec.Prefix + draftId);
        body.DraftVersionId.Should()
            .NotBe(draftId.ToString("D"), "a raw primary key must never reach the wire");
        body.VersionNumber.Should().Be(7);
        body.OptionsCopied.Should().Be(3);

        // The two counts a caller compares against the source version to notice that rule
        // carry-forward silently dropped everything. They are the reason the response exists.
        body.RulesCopied.Should().Be(4);
        body.TenantsWithRules.Should().Be(2);
    }

    [Fact]
    public async Task Publish_DispatchesThePublishCommand_AndEncryptsBothVersionIds()
    {
        var publishedId = Guid.NewGuid();
        var deprecatedId = Guid.NewGuid();
        _mediator
            .Send(Arg.Any<PublishFieldVersionCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(new PublishFieldVersionResult(publishedId, 8, deprecatedId, 4))
            );

        var response = await _controller.PublishFieldVersion(EncryptedFieldId);

        await _mediator
            .Received(1)
            .Send(
                Arg.Is<PublishFieldVersionCommand>(c => c.FieldId == EncryptedFieldId),
                Arg.Any<CancellationToken>()
            );

        var body = response
            .Should()
            .BeOfTypeAndWhich<OkObjectResult>()
            .Which.Value.Should()
            .BeOfTypeAndWhich<PublishFieldVersionResponse>()
            .Subject;

        body.PublishedVersionId.Should().Be(PrefixIdCodec.Prefix + publishedId);
        body.DeprecatedVersionId.Should().Be(PrefixIdCodec.Prefix + deprecatedId);
        body.VersionNumber.Should().Be(8);
        body.RulesOnPublishedVersion.Should().Be(4);
    }

    [Fact]
    public async Task Publish_LeavesTheDeprecatedIdNull_WhenThereWasNoIncumbent()
    {
        _mediator
            .Send(Arg.Any<PublishFieldVersionCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new PublishFieldVersionResult(Guid.NewGuid(), 1, null, 0)));

        var response = await _controller.PublishFieldVersion(EncryptedFieldId);

        var body = response
            .Should()
            .BeOfTypeAndWhich<OkObjectResult>()
            .Which.Value.Should()
            .BeOfTypeAndWhich<PublishFieldVersionResponse>()
            .Subject;

        // Not an encrypted Guid.Empty: that would look like a resolvable id for a version that never
        // existed, and a client would render a "deprecated v?" that is not there.
        body.DeprecatedVersionId.Should().BeNull();
    }

    // ── A malformed id is a 400 that never reaches a handler ─────────────────────

    [Theory]
    [InlineData(Route.Draft, "not-an-encrypted-id")]
    [InlineData(Route.Publish, "not-an-encrypted-id")]
    // A well-formed envelope around the empty Guid. TryDecrypt succeeds on it, so only the explicit
    // Guid.Empty check refuses it, and every repository in this module would happily look it up.
    [InlineData(Route.Draft, PrefixIdCodec.Prefix + "00000000-0000-0000-0000-000000000000")]
    [InlineData(Route.Publish, PrefixIdCodec.Prefix + "00000000-0000-0000-0000-000000000000")]
    // The raw Guid a leaked log line or a mistaken client would send: decryptable-looking, but not an
    // id this API ever issued.
    [InlineData(Route.Draft, "6f9619ff-8b86-d011-b42d-00cf4fc964ff")]
    [InlineData(Route.Publish, "6f9619ff-8b86-d011-b42d-00cf4fc964ff")]
    public async Task AMalformedId_Is400_AndIsNeverDispatched(Route route, string id)
    {
        var response = await Invoke(route, id);

        var body = response
            .Should()
            .BeOfTypeAndWhich<BadRequestObjectResult>()
            .Which.Value.Should()
            .BeOfTypeAndWhich<ErrorResponse>()
            .Subject;

        body.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        body.ErrorCode.Should().Be(ErrorCodes.InvalidId);

        // TryDecrypt rather than Decrypt is what makes this a 400 instead of an exception surfacing
        // as a 500, and refusing at the boundary is what keeps a tampered id out of the mediator.
        _mediator.ReceivedCalls().Should().BeEmpty();
    }

    // ── Handler refusals surface as themselves, not as 500s ──────────────────────

    [Fact]
    public async Task CreateDraft_Surfaces403_WhenTheHandlerRefusesANonSuperAdmin()
    {
        _mediator
            .Send(Arg.Any<CreateFieldVersionDraftCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Failure<FieldVersionDraftResult>(
                    Error.Forbidden(ErrorCodes.Forbidden, "Requires a Super Admin.")
                )
            );

        var response = await _controller.CreateFieldVersionDraft(EncryptedFieldId);

        AssertError(response, StatusCodes.Status403Forbidden, ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Publish_Surfaces403_WhenTheHandlerRefusesANonSuperAdmin()
    {
        _mediator
            .Send(Arg.Any<PublishFieldVersionCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Failure<PublishFieldVersionResult>(
                    Error.Forbidden(ErrorCodes.Forbidden, "Requires a Super Admin.")
                )
            );

        var response = await _controller.PublishFieldVersion(EncryptedFieldId);

        AssertError(response, StatusCodes.Status403Forbidden, ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task CreateDraft_Surfaces409_WhenADraftAlreadyExists()
    {
        // One draft at a time is an invariant of the handler, not of the route: two concurrent drafts
        // race for the same version number and an admin editing "the draft" needs there to be one.
        _mediator
            .Send(Arg.Any<CreateFieldVersionDraftCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Failure<FieldVersionDraftResult>(
                    Error.Conflict(ErrorCodes.HasDependentChildren, "A draft already exists.")
                )
            );

        var response = await _controller.CreateFieldVersionDraft(EncryptedFieldId);

        AssertError(response, StatusCodes.Status409Conflict, ErrorCodes.HasDependentChildren);
    }

    [Fact]
    public async Task Publish_Surfaces404_WhenThereIsNoDraftToPublish()
    {
        _mediator
            .Send(Arg.Any<PublishFieldVersionCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Failure<PublishFieldVersionResult>(
                    Error.NotFound(ErrorCodes.NotFound, "There is no draft version to publish.")
                )
            );

        var response = await _controller.PublishFieldVersion(EncryptedFieldId);

        AssertError(response, StatusCodes.Status404NotFound, ErrorCodes.NotFound);
    }

    /// <summary>
    /// The refusal that matters most, and the one whose status code is least obvious: the handler
    /// builds it as <c>Error.Conflict(ErrorCodes.ValidationFailed, ...)</c> — a Conflict TYPE carrying
    /// a VALIDATION_FAILED code — so it must answer 409 and not the 422 the code name suggests. A
    /// client that treated it as a 422 field-validation problem would show it as a form error on a
    /// request that has no form.
    /// </summary>
    [Fact]
    public async Task Publish_Surfaces409_WhenPublishingWouldDropVisibilityRuleEnforcement()
    {
        _mediator
            .Send(Arg.Any<PublishFieldVersionCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Failure<PublishFieldVersionResult>(
                    Error.Conflict(
                        ErrorCodes.ValidationFailed,
                        "The current version has 3 visibility rule(s) and the draft has none."
                    )
                )
            );

        var response = await _controller.PublishFieldVersion(EncryptedFieldId);

        AssertError(response, StatusCodes.Status409Conflict, ErrorCodes.ValidationFailed);
    }

    // ── The permission gate ─────────────────────────────────────────────────────

    [Fact]
    public void BothActions_AreGatedOnExactlyOnePermission_AndItIsTheSameOne()
    {
        var draft = ActionOf(Route.Draft)
            .GetCustomAttributes<PermissionRequiredAttribute>()
            .ToList();
        var publish = ActionOf(Route.Publish)
            .GetCustomAttributes<PermissionRequiredAttribute>()
            .ToList();

        draft
            .Should()
            .ContainSingle("an ungated route on these commands is the defect being fixed");
        publish.Should().ContainSingle();

        draft[0].Permission.Should().Be("custom-fields.publish");
        publish[0]
            .Permission.Should()
            .Be(
                draft[0].Permission,
                "drafting and publishing are two halves of one operation -- no role should hold one half"
            );
    }

    /// <summary>
    /// The justification for gating on this permission rather than the tenant-grantable
    /// <c>custom-fields.update</c> rests entirely on it being PlatformOnly: that is what
    /// <c>PermissionAuthorizationHandler</c> re-checks to refuse any caller carrying a tenantId claim,
    /// and what <c>TenantPermissionManager</c> refuses to grant to a tenant-scoped role. Flipping the
    /// flag off in the catalog would leave both routes gated by a string a tenant admin can hold.
    /// </summary>
    [Fact]
    public void TheGatedPermission_IsDeclaredPlatformOnly_InTheModuleCatalog()
    {
        var declared = new CustomFieldsPermissionProvider()
            .GetPermissions()
            .SingleOrDefault(p => $"{p.Resource}.{p.Action}" == GatedPermission);

        declared.Should().NotBeNull();
        declared!.PlatformOnly.Should().BeTrue();
        declared.RequiredModule.Should().Be("CustomFields");
    }

    [Fact]
    public async Task ACallerWithoutTheGatedPermission_IsRefused()
    {
        var adminId = Guid.NewGuid();
        var cache = BuildPermissionCache(adminId, holdsGatedPermission: false);
        var context = BuildAuthorizationContext(GatedPermission, adminId, tenantId: null);

        await new PermissionAuthorizationHandler(cache).HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task ACallerHoldingTheGatedPermissionInsideATenant_IsStillRefused()
    {
        // A stale grant on a tenant-scoped role, which the grant-time filter alone does not undo.
        var adminId = Guid.NewGuid();
        var cache = BuildPermissionCache(adminId, holdsGatedPermission: true);
        var context = BuildAuthorizationContext(GatedPermission, adminId, tenantId: Guid.NewGuid());

        await new PermissionAuthorizationHandler(cache).HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task APlatformScopedCallerHoldingTheGatedPermission_IsAdmitted()
    {
        // Pairs with the two refusals above: without this, a handler that refused everything would
        // look identical to a working gate.
        var adminId = Guid.NewGuid();
        var cache = BuildPermissionCache(adminId, holdsGatedPermission: true);
        var context = BuildAuthorizationContext(GatedPermission, adminId, tenantId: null);

        await new PermissionAuthorizationHandler(cache).HandleAsync(context);

        context.HasSucceeded.Should().BeTrue();
    }

    // ── The controller-level shape every sibling in this folder carries ──────────

    [Fact]
    public void TheController_CarriesTheSameGatesAndRouteShapeAsItsSiblings()
    {
        var type = typeof(FieldVersionsController);

        type.GetCustomAttribute<ApiControllerAttribute>().Should().NotBeNull();
        type.GetCustomAttribute<BelongsToModuleAttribute>()!.ModuleName.Should().Be("CustomFields");
        type.GetCustomAttribute<RouteAttribute>()!
            .Template.Should()
            .Be("api/v{version:apiVersion}/custom-fields/versions");
        type.GetCustomAttribute<EnableRateLimitingAttribute>()!.PolicyName.Should().Be("per-user");

        var authorization = type.GetCustomAttributes<AuthorizeAttribute>(inherit: false).ToList();
        authorization.Should().Contain(a => a.GetType() == typeof(AuthorizeAttribute));
        authorization.OfType<AdminOnlyAttribute>().Should().ContainSingle();

        ActionOf(Route.Draft)
            .GetCustomAttribute<HttpPostAttribute>()!
            .Template.Should()
            .Be("{customFieldId}/draft");
        ActionOf(Route.Publish)
            .GetCustomAttribute<HttpPostAttribute>()!
            .Template.Should()
            .Be("{customFieldId}/publish");
    }

    [Theory]
    [InlineData(Route.Draft)]
    [InlineData(Route.Publish)]
    public void EveryOutcomeAnActionCanReturn_IsDeclared(Route route)
    {
        var declared = ActionOf(route)
            .GetCustomAttributes<ProducesResponseTypeAttribute>()
            .Select(a => a.StatusCode)
            .ToList();

        declared
            .Should()
            .Contain(
                new[]
                {
                    StatusCodes.Status200OK,
                    // The controller's own refusal.
                    StatusCodes.Status400BadRequest,
                    // The handler's Super Admin gate.
                    StatusCodes.Status403Forbidden,
                    // Unknown field, or (for publish) no draft.
                    StatusCodes.Status404NotFound,
                    // Every one of the handlers' state refusals, including the rule-loss backstop.
                    StatusCodes.Status409Conflict,
                }
            );
    }

    // ── Helpers ─────────────────────────────────────────────────────────────────

    /// <summary>Which of the two routes a parameterised test is exercising.</summary>
    public enum Route
    {
        Draft,
        Publish,
    }

    /// <summary>
    /// The permission both routes are gated on, read from the route itself. Throws if the attribute is
    /// gone, which is what makes the gate section fail on its removal instead of passing vacuously.
    /// </summary>
    private static string GatedPermission =>
        ActionOf(Route.Draft)
            .GetCustomAttributes<PermissionRequiredAttribute>()
            .Single()
            .Permission;

    private static MethodInfo ActionOf(Route route) =>
        typeof(FieldVersionsController).GetMethod(
            route switch
            {
                Route.Draft => nameof(FieldVersionsController.CreateFieldVersionDraft),
                Route.Publish => nameof(FieldVersionsController.PublishFieldVersion),
                _ => throw new ArgumentOutOfRangeException(nameof(route)),
            }
        )!;

    private Task<IActionResult> Invoke(Route route, string id) =>
        route switch
        {
            Route.Draft => _controller.CreateFieldVersionDraft(id),
            Route.Publish => _controller.PublishFieldVersion(id),
            _ => throw new ArgumentOutOfRangeException(nameof(route)),
        };

    private static void AssertError(IActionResult response, int expectedStatus, string expectedCode)
    {
        var result = response.Should().BeAssignableToAndWhich<ObjectResult>().Subject;

        result
            .StatusCode.Should()
            .Be(expectedStatus, "a handler refusal must surface as itself, never as a 500");

        result
            .Value.Should()
            .BeOfTypeAndWhich<ErrorResponse>()
            .Which.ErrorCode.Should()
            .Be(expectedCode);
    }

    private static IAdminPermissionCache BuildPermissionCache(
        Guid adminId,
        bool holdsGatedPermission
    )
    {
        var cache = Substitute.For<IAdminPermissionCache>();

        cache
            .GetPermissionsAsync(adminId)
            .Returns(
                holdsGatedPermission
                    // Over-endowed short of the one thing that matters, so a refusal can only be the gate.
                    ? new HashSet<string>
                    {
                        GatedPermission,
                        "custom-fields.view",
                        "custom-fields.update",
                    }
                    : new HashSet<string> { "custom-fields.view", "custom-fields.update" }
            );

        cache
            .GetPlatformOnlyPermissionCodesAsync()
            .Returns(new HashSet<string> { GatedPermission });

        return cache;
    }

    private static AuthorizationHandlerContext BuildAuthorizationContext(
        string permission,
        Guid adminId,
        Guid? tenantId
    )
    {
        var claims = new List<Claim>
        {
            new("principal_type", "user"),
            new("admin", "true"),
            new(ClaimTypes.NameIdentifier, adminId.ToString()),
        };

        // A platform-scoped admin's token carries no tenantId claim at all -- see
        // AdminSecurityService.ExtractTokenData -- which is exactly what the PlatformOnly re-check
        // keys off.
        if (tenantId is not null)
        {
            claims.Add(new Claim("tenantId", tenantId.Value.ToString()));
        }

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
        var requirement = new PermissionRequiredAttribute(permission);

        return new AuthorizationHandlerContext([requirement], principal, null);
    }

    /// <summary>
    /// An id codec whose ciphertext is distinguishable from its plaintext. The shared
    /// <c>FakeIdEncryptionService</c> round-trips a Guid to its own string form, which would make
    /// "the response id is encrypted" and "the response id is the raw primary key" the same assertion.
    /// </summary>
    private sealed class PrefixIdCodec : IIdEncryptionService
    {
        public const string Prefix = "enc_";

        public string Encrypt(Guid id) => Prefix + id;

        public Guid Decrypt(string encryptedId) =>
            TryDecrypt(encryptedId) ?? throw new FormatException(encryptedId);

        public Guid? TryDecrypt(string encryptedId) =>
            encryptedId is not null
            && encryptedId.StartsWith(Prefix, StringComparison.Ordinal)
            && Guid.TryParse(encryptedId[Prefix.Length..], out var id)
                ? id
                : null;

        public string EncryptInt(int id) => Prefix + id;

        public int DecryptInt(string encryptedId) => int.Parse(encryptedId[Prefix.Length..]);

        public string EncryptString(string plainText) => Prefix + plainText;

        public string DecryptString(string encryptedText) => encryptedText[Prefix.Length..];
    }
}
