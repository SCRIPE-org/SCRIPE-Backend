using System.Reflection;
using AstraFlow.Assertions;
using Microsoft.AspNetCore.Mvc;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// The completeness gate for authorization refusal coverage: it enumerates every production type
/// that gates a refusal on the caller's authority and fails, by name, when one of them has no test
/// proving the refusal fires.
///
/// <para>
/// <b>Why a gate and not simply more tests.</b> The finding this closes was not "some handlers lack
/// tests"; it was that <i>no test in any module could fail on authorization</i>, because every
/// integration-test caller answered true to every permission it was asked about. Writing refusal
/// tests fixes that for the handlers written today and for nothing else -- the next handler lands
/// uncovered, silently, exactly as before. A gate converts the absence of coverage from an
/// invisible property into a failing build.
/// </para>
///
/// <para>
/// <b>The gate is two-sided, which is the part that makes it hold.</b> A handler moves onto the
/// surface when it starts checking authority and off it when it stops. So:
/// </para>
/// <list type="bullet">
///   <item><description>
///     A <b>new</b> authority check with no refusal test fails
///     <see cref="EveryRefusalOnTheAuthorizationSurface_HasARefusalTest"/>.
///   </description></item>
///   <item><description>
///     <b>Deleting</b> a guard that a refusal test covers turns that test red -- which is the
///     property each covering test is separately red-verified for.
///   </description></item>
///   <item><description>
///     <b>Deleting</b> a guard on an entry in either inventory below drops it off the surface and
///     fails <see cref="EveryInventoriedType_IsStillOnTheAuthorizationSurface"/>. A silent removal
///     is what that assertion exists to prevent: the allow-list is not a place a guard can go to
///     disappear.
///   </description></item>
///   <item><description>
///     <b>Writing</b> a refusal test for an entry on <see cref="KnownUncoveredRefusals"/> fails
///     <see cref="TheKnownUncoveredList_ContainsNothingThatIsAlreadyCovered"/> until the entry is
///     removed, so the debt list can only shrink and can never overstate the debt.
///   </description></item>
/// </list>
///
/// <para>
/// <b>Introduced with an explicit named allow-list rather than a ratcheting threshold.</b> A
/// threshold ("no more than 41 uncovered") is cheaper to add and worth less: it hides <i>which</i>
/// handlers are unproven, it lets one handler's new coverage silently pay for another's new gap,
/// and it says nothing about a guard being deleted. Naming each uncovered type with a
/// <c>typeof</c> reference and a reason costs more to write once and then behaves like an
/// inventory -- reviewable, greppable, and impossible to leave pointing at a type that no longer
/// exists or no longer checks anything, because the project stops compiling or the hygiene
/// assertions fail.
/// </para>
///
/// <para>
/// <b>Modelled on <c>API.IntegrationTests.Runtime.EntityExistenceRegistryCompletenessTests</c></b>, this
/// codebase's existing completeness-gate shape: enumerate the real surface from the real compiled
/// artifacts, sanity-check that the enumeration is non-empty so the assertion cannot pass
/// vacuously, and name the offenders in the failure message rather than reporting a count.
/// </para>
/// </summary>
public sealed class AuthorizationRefusalCoverageTests
{
    // ── The surface ─────────────────────────────────────────────────────────────
    //
    // Request handlers and API controllers, across the API's whole Application-layer closure.
    //
    // Why those two and not the 702 [PermissionRequired] attributes: every one of those attributes
    // is enforced by a single shared policy handler, so 702 per-action refusal tests would exercise
    // one code path 702 times and prove nothing about the 703rd. The attributes need a different
    // property tested -- that no action is missing one -- which is not refusal coverage and is not
    // this gate's job.
    //
    // The in-code checks are the opposite: each one names a specific permission string in a
    // specific handler, each can be deleted on its own, and each can name the wrong resource or
    // the wrong verb while still compiling and still looking correct. Nothing but a test that
    // drives the handler with an unauthorized caller can tell a working check from a check on the
    // wrong string. That is the surface worth enumerating per member, and it is the surface where
    // the original finding bit: DownloadsController's medias.view gate, the Custom Fields Super
    // User gates, the booking create gates and the tenant cascade-delete gate are all in-code.

    /// <summary>
    /// Every type on the surface that turns an authority decision into a refusal. These need a
    /// refusal test.
    /// </summary>
    private static IReadOnlyList<AuthorizationSurfaceScanner.SurfaceEntry> RefusalSurface() =>
        [.. Surface().Where(e => e.ProducesRefusal)];

    /// <summary>
    /// Every type on the surface that consults the caller's authority but produces no refusal --
    /// it reads <c>IsSuperUser</c> (or similar) to widen or narrow what it returns. There is no
    /// refusal to assert, so these are inventoried rather than covered; see
    /// <see cref="ScopeOnlyDecisions"/>.
    /// </summary>
    private static IReadOnlyList<AuthorizationSurfaceScanner.SurfaceEntry> ScopeOnlySurface() =>
        [.. Surface().Where(e => !e.ProducesRefusal)];

    private static IReadOnlyList<AuthorizationSurfaceScanner.SurfaceEntry> Surface() =>
        AuthorizationSurfaceScanner.Scan(ApplicationLayerClosure(), IsRequestHandlerOrController);

    private static bool IsRequestHandlerOrController(Type type) =>
        typeof(ControllerBase).IsAssignableFrom(type)
        || type.GetInterfaces()
            .Any(i =>
                i.IsGenericType && i.Name.StartsWith("IRequestHandler", StringComparison.Ordinal)
            );

    /// <summary>
    /// Every <c>*.Application</c> assembly reachable from the API host, plus the host itself.
    ///
    /// <para>
    /// Walked transitively rather than listed. A hand-written list is the failure mode this gate
    /// exists to prevent one level up: a new module's handlers would simply never be scanned, and
    /// the gate would report full coverage of a surface it had never looked at. Walking the
    /// reference closure means a new module is in the surface the moment the host depends on it.
    /// The host assembly is included for controllers that check authority in an action body
    /// instead of by attribute.
    /// </para>
    /// </summary>
    private static IReadOnlyList<Assembly> ApplicationLayerClosure()
    {
        var root = typeof(Program).Assembly;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var found = new List<Assembly> { root };
        var queue = new Queue<Assembly>([root]);

        while (queue.Count > 0)
        {
            foreach (var reference in queue.Dequeue().GetReferencedAssemblies())
            {
                if (reference.Name is null || !seen.Add(reference.Name))
                {
                    continue;
                }

                Assembly loaded;
                try
                {
                    loaded = Assembly.Load(reference);
                }
                catch (Exception)
                {
                    continue;
                }

                queue.Enqueue(loaded);

                if (reference.Name.EndsWith(".Application", StringComparison.Ordinal))
                {
                    found.Add(loaded);
                }
            }
        }

        return found;
    }

    // ── The gate ────────────────────────────────────────────────────────────────

    [Fact]
    [Trait("Category", "RuntimeArchitecture")]
    public void EveryRefusalOnTheAuthorizationSurface_HasARefusalTest()
    {
        var surface = RefusalSurface();
        var covered = CoveredTypes();

        // Both collections empty would make the difference below empty too, and the gate would
        // pass while proving nothing -- the same vacuity guard EntityExistenceRegistryCompletenessTests
        // puts on its own inputs.
        surface
            .Should()
            .NotBeEmpty(
                "the scanner must find the in-code authority gates that are known to exist "
                    + "(CustomFields' Super User gates, DownloadsController's medias.view gate, "
                    + "ResourceSchedulingBooking's create gates, Identity's tenant cascade-delete gate)"
            );
        covered
            .Should()
            .NotBeEmpty(
                "at least the Custom Fields refusal suites should be declaring coverage via "
                    + $"[{nameof(AuthorizationRefusalAttribute)}]"
            );

        var uncovered = surface
            .Where(entry =>
                !covered.Contains(entry.Type)
                && !KnownUncoveredRefusals.ContainsKey(entry.Type)
                && !RefusalCoveredInAModuleTestProject.ContainsKey(entry.Type)
            )
            .Select(entry => entry.Describe())
            .ToList();

        uncovered
            .Should()
            .BeEmpty(
                "every type that refuses a request based on the caller's authority must have a test "
                    + $"proving the refusal fires, marked [{nameof(AuthorizationRefusalAttribute)}"
                    + "(typeof(TheType), \"what is refused\")]. Write one, or -- if it genuinely cannot be "
                    + $"written yet -- add the type to {nameof(KnownUncoveredRefusals)} with a reason, which "
                    + "is a visible admission of untested authorization, not a suppression. "
                    + $"Uncovered ({uncovered.Count}):{Environment.NewLine}  "
                    + string.Join(Environment.NewLine + "  ", uncovered)
            );
    }

    [Fact]
    [Trait("Category", "RuntimeArchitecture")]
    public void TheKnownUncoveredList_ContainsNothingThatIsAlreadyCovered()
    {
        // Keeps the debt list honest in the shrinking direction. Without this, an entry stays on
        // the list forever after someone writes its test, and the list stops describing reality --
        // which is how an allow-list turns into the hidden suppression it was meant not to be.
        var covered = CoveredTypes();

        var stale = KnownUncoveredRefusals
            .Keys.Where(covered.Contains)
            .Select(type => type.FullName!)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        stale
            .Should()
            .BeEmpty(
                $"these types now have refusal coverage and must be removed from "
                    + $"{nameof(KnownUncoveredRefusals)}:{Environment.NewLine}  "
                    + string.Join(Environment.NewLine + "  ", stale)
            );
    }

    [Fact]
    [Trait("Category", "RuntimeArchitecture")]
    public void EveryInventoriedType_IsStillOnTheAuthorizationSurface()
    {
        // The other direction, and the more important one. A type leaves the surface when its
        // authority check is deleted. If an inventoried type stops matching, either the guard was
        // removed -- a security change that must not pass as list maintenance -- or the check moved
        // somewhere the scanner no longer attributes to it. Both need a human to look.
        var surface = Surface().Select(entry => entry.Type).ToHashSet();

        var departed = KnownUncoveredRefusals
            .Keys.Concat(ScopeOnlyDecisions.Keys)
            .Concat(RefusalCoveredInAModuleTestProject.Keys)
            .Where(type => !surface.Contains(type))
            .Select(type => type.FullName!)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        departed
            .Should()
            .BeEmpty(
                "these types are inventoried as consulting the caller's authority but no longer do. "
                    + "If the check was deliberately removed, that is a security change: say so and delete "
                    + "the entry. If it moved, re-inventory it. "
                    + $"Departed:{Environment.NewLine}  "
                    + string.Join(Environment.NewLine + "  ", departed)
            );
    }

    [Fact]
    [Trait("Category", "RuntimeArchitecture")]
    public void EveryScopeOnlyDecision_IsInventoried()
    {
        // The scanner's own blind spot, made visible. A type lands here when it consults the
        // caller's authority without producing a refusal -- normally a query-scoping decision, for
        // which there is no refusal to test. But it also lands here when a refusal IS produced
        // through a path the scanner cannot see (a shared guard helper returning the Error, for
        // instance). Requiring each one to be named means somebody classified it, rather than the
        // gate quietly treating "no Forbid() in this type" as "nothing to prove here".
        var uninventoried = ScopeOnlySurface()
            .Where(entry => !ScopeOnlyDecisions.ContainsKey(entry.Type))
            .Select(entry => entry.Describe())
            .ToList();

        uninventoried
            .Should()
            .BeEmpty(
                "these types read the caller's authority but produce no refusal of their own. Confirm "
                    + "the decision only scopes data (and add it to "
                    + $"{nameof(ScopeOnlyDecisions)} with that reasoning), or -- if it does refuse, through a "
                    + $"helper the scanner cannot see -- give it a refusal test and add it to "
                    + $"{nameof(KnownUncoveredRefusals)} meanwhile. "
                    + $"Uninventoried ({uninventoried.Count}):{Environment.NewLine}  "
                    + string.Join(Environment.NewLine + "  ", uninventoried)
            );
    }

    [Fact]
    [Trait("Category", "RuntimeArchitecture")]
    public void EveryDeclaredRefusalClaim_PointsAtSomethingOnTheSurface()
    {
        // A refusal test whose subject does not check authority at all is not evidence of anything;
        // it either targets the wrong type or was written against a guard that has since moved.
        var surface = Surface().Select(entry => entry.Type).ToHashSet();

        var unmatched = CoveredTypes()
            .Where(type => !surface.Contains(type))
            .Select(type => type.FullName!)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        unmatched
            .Should()
            .BeEmpty(
                $"these types are claimed as refusal-covered by an [{nameof(AuthorizationRefusalAttribute)}] "
                    + "but do not consult the caller's authority, so the claim proves nothing: "
                    + $"{Environment.NewLine}  "
                    + string.Join(Environment.NewLine + "  ", unmatched)
            );
    }

    // ── Coverage discovery ──────────────────────────────────────────────────────

    /// <summary>
    /// Every type claimed by an <see cref="AuthorizationRefusalAttribute"/> in this assembly.
    ///
    /// <para>
    /// This assembly only, by convention: countable refusal tests live in
    /// <c>tests/AuthorizationGates.Tests/</c> because this is the one test project whose references
    /// reach every module's handlers <i>and</i> the host's controllers, so it is the only place a
    /// single gate can see the whole surface. A refusal test written in a per-module test project
    /// is still a good test -- it just cannot be counted here, which is what
    /// <see cref="RefusalCoveredInAModuleTestProject"/> exists to record.
    /// </para>
    /// </summary>
    private static HashSet<Type> CoveredTypes() =>
        [
            .. typeof(AuthorizationRefusalCoverageTests)
                .Assembly.GetTypes()
                .SelectMany(t =>
                    t.GetMethods(
                        BindingFlags.Public
                            | BindingFlags.NonPublic
                            | BindingFlags.Instance
                            | BindingFlags.Static
                            | BindingFlags.DeclaredOnly
                    )
                )
                .SelectMany(m => m.GetCustomAttributes<AuthorizationRefusalAttribute>())
                .Select(a => a.CoveredType),
        ];

    // ── The inventories ────────────────────────────────────────────────────────

    /// <summary>
    /// Types that refuse on the caller's authority and have no refusal test yet. Debt, named.
    /// Each entry is a <c>typeof</c> plus why it is still here. This list may only shrink.
    /// </summary>
    private static readonly Dictionary<Type, string> KnownUncoveredRefusals = new()
    {
        [
            typeof(Entitlements.Application.Queries.Analytics.GenerateAnalyticsReport.GenerateAnalyticsReportCommandHandler)
        ] =
            "Same two ownership refusals as ExportAnalyticsCommandHandler (cross-tenant masked as "
            + "NotFound, platform-wide Forbidden), untested. Next in line after the export.",

        [
            typeof(Entitlements.Application.Queries.Analytics.GetMrrMovement.GetMrrMovementQueryHandler)
        ] = "Cross-tenant ownership gate via IPermissionChecker.CanAccessTenantAsync, untested.",

        [
            typeof(Entitlements.Application.Queries.Analytics.GetRevenueAnalytics.GetRevenueAnalyticsQueryHandler)
        ] = "Cross-tenant ownership gate via IPermissionChecker.CanAccessTenantAsync, untested.",

        [
            typeof(Entitlements.Application.Queries.Analytics.GetRevenueForecast.GetRevenueForecastQueryHandler)
        ] = "Cross-tenant ownership gate via IPermissionChecker.CanAccessTenantAsync, untested.",

        [typeof(Identity.Application.Commands.Menu.ToggleWorkspacePinCommandHandler)] =
            "Refuses a non-Super-User pinning a workspace outside its own set. Its suite exists "
            + "and asserts no refusal.",

        [typeof(Identity.Application.Queries.Tenant.GetTenantHierarchyQueryHandler)] =
            "Restricts the visible hierarchy to the caller's own subtree unless it is the system "
            + "protected user, and refuses otherwise. Untested.",

        [typeof(CatalogPricing.Application.Commands.CalculatePriceQuoteCommandHandler)] =
            "HasPermission check in handler, awaiting dedicated refusal test in CatalogPricing suite.",

        [typeof(CatalogPricing.Application.Commands.ConfigureResourceRentalPriceCommandHandler)] =
            "HasPermission check in handler, awaiting dedicated refusal test in CatalogPricing suite.",

        [typeof(CatalogPricing.Application.Commands.CreateTaxCategoryCommandHandler)] =
            "HasPermission check in handler, awaiting dedicated refusal test in CatalogPricing suite.",

        [typeof(CatalogPricing.Application.Commands.OverridePriceQuoteCommandHandler)] =
            "HasPermission check in handler, awaiting dedicated refusal test in CatalogPricing suite.",

        [
            typeof(CatalogPricing.Application.Queries.GetResourceRentalPriceConfigurationQueryHandler)
        ] =
            "HasPermission check in handler, awaiting dedicated refusal test in CatalogPricing suite.",

        [typeof(CatalogPricing.Application.Queries.GetTaxCategoriesQueryHandler)] =
            "HasPermission check in handler, awaiting dedicated refusal test in CatalogPricing suite.",

        [typeof(CustomFields.Application.Commands.StartClusterRewrapMigrationCommandHandler)] =
            "Platform super user only rewrap migration command.",

        // ── Academy handlers (upstream origin/development) awaiting per-handler refusal tests ──
        [typeof(Academy.Application.Commands.ArchiveTrainingGroupCommandHandler)] =
            "IsSystemProtectedUser/branch scope check in handler, awaiting dedicated refusal test in Academy.Application.Tests.",
        [typeof(Academy.Application.Commands.AssignGroupCoachCommandHandler)] =
            "IsSystemProtectedUser/branch scope check in handler, awaiting dedicated refusal test in Academy.Application.Tests.",
        [typeof(Academy.Application.Commands.CreateTrainingGroupCommandHandler)] =
            "IsSystemProtectedUser/branch scope check in handler, awaiting dedicated refusal test in Academy.Application.Tests.",
        [typeof(Academy.Application.Commands.DecideTrialCommandHandler)] =
            "IsSystemProtectedUser/branch scope check in handler, awaiting dedicated refusal test in Academy.Application.Tests.",
        [typeof(Academy.Application.Commands.HandoffEnrollmentToFinanceCommandHandler)] =
            "IsSystemProtectedUser/branch scope check in handler, awaiting dedicated refusal test in Academy.Application.Tests.",
        [typeof(Academy.Application.Commands.RemoveAthleteFromGroupCommandHandler)] =
            "IsSystemProtectedUser/branch scope check in handler, awaiting dedicated refusal test in Academy.Application.Tests.",
        [typeof(Academy.Application.Commands.RemoveGroupCoachCommandHandler)] =
            "IsSystemProtectedUser/branch scope check in handler, awaiting dedicated refusal test in Academy.Application.Tests.",
        [typeof(Academy.Application.Commands.RequestTrialCommandHandler)] =
            "IsSystemProtectedUser/branch scope check in handler, awaiting dedicated refusal test in Academy.Application.Tests.",
        [typeof(Academy.Application.Commands.SubmitTrialEvaluationCommandHandler)] =
            "IsSystemProtectedUser/branch scope check in handler, awaiting dedicated refusal test in Academy.Application.Tests.",
        [typeof(Academy.Application.Commands.UpdateTrainingGroupCommandHandler)] =
            "IsSystemProtectedUser/branch scope check in handler, awaiting dedicated refusal test in Academy.Application.Tests.",
        [typeof(Academy.Application.Commands.WithdrawEnrollmentCommandHandler)] =
            "IsSystemProtectedUser/branch scope check in handler, awaiting dedicated refusal test in Academy.Application.Tests.",
        [typeof(Academy.Application.Queries.GetAthleteByIdQueryHandler)] =
            "HasPermission/branch scope check in handler, awaiting dedicated refusal test in Academy.Application.Tests.",
        [typeof(Academy.Application.Queries.GetAvailableCoachesQueryHandler)] =
            "IsSystemProtectedUser/branch scope check in handler, awaiting dedicated refusal test in Academy.Application.Tests.",
        [typeof(Academy.Application.Queries.GetEnrollmentByIdQueryHandler)] =
            "IsSystemProtectedUser/branch scope check in handler, awaiting dedicated refusal test in Academy.Application.Tests.",
        [typeof(Academy.Application.Queries.GetTrainingGroupByIdQueryHandler)] =
            "IsSystemProtectedUser/branch scope check in handler, awaiting dedicated refusal test in Academy.Application.Tests.",
        [typeof(Academy.Application.Queries.GetTrialByIdQueryHandler)] =
            "IsSystemProtectedUser/branch scope check in handler, awaiting dedicated refusal test in Academy.Application.Tests.",
    };

    /// <summary>
    /// Types whose refusal <b>is</b> tested, in a per-module test project this assembly cannot
    /// reference, so the claim cannot be counted through
    /// <see cref="AuthorizationRefusalAttribute"/>.
    ///
    /// <para>
    /// Not a hole in the gate: the value names the exact test, and
    /// <see cref="EveryRemoteCoverageClaim_NamesATestThatStillExists"/> reads the file and fails if
    /// that test is renamed or deleted. So a remote claim is as falsifiable as a local one -- it
    /// just costs a path instead of a <c>typeof</c>. Format:
    /// <c>relative/path/To/Tests.cs::TestMethodName</c>.
    /// </para>
    ///
    /// <para>
    /// The alternative -- referencing all twenty-odd module test projects from here -- would
    /// reintroduce exactly the hand-maintained list the surface walk exists to avoid, and would
    /// make this project's dependency graph the whole test tree.
    /// </para>
    /// </summary>
    private static readonly Dictionary<Type, string> RefusalCoveredInAModuleTestProject = new()
    {
        // The Super-User-gated Custom Fields ops commands. Each rewrites stored data across every
        // tenant, and each has a real denial test in the module's own suite.
        [typeof(CustomFields.Application.Commands.BackfillEntityFieldValuesCommandHandler)] =
            "tests/CustomFields.Application.Tests/Commands/BackfillEntityFieldValuesCommandHandlerTests.cs::Handle_ShouldReturnForbidden_WhenNotSuperUser",
        [typeof(CustomFields.Application.Commands.BackfillFieldDefinitionsCommandHandler)] =
            "tests/CustomFields.Application.Tests/Commands/BackfillFieldDefinitionsCommandHandlerTests.cs::Handle_ShouldReturnForbidden_WhenNotSuperUser",
        [typeof(CustomFields.Application.Commands.BackfillFieldGroupStableKeysCommandHandler)] =
            "tests/CustomFields.Application.Tests/Commands/BackfillFieldGroupStableKeysCommandHandlerTests.cs::ANonSuperUser_ShouldBeRefused",
        [typeof(CustomFields.Application.Commands.MoveDateValuesToDateOnlyCommandHandler)] =
            "tests/CustomFields.Application.Tests/Commands/MoveDateValuesToDateOnlyCommandHandlerTests.cs::Handle_ShouldReturnForbidden_WhenNotSuperUser",
        [typeof(CustomFields.Application.Commands.RepairFieldDefinitionTwinsCommandHandler)] =
            "tests/CustomFields.Application.Tests/Commands/RepairFieldDefinitionTwinsCommandHandlerTests.cs::Handle_ShouldReturnForbidden_WhenNotSuperUser",
        [
            typeof(CustomFields.Application.Commands.SweepOrphanedFieldDefinitionTwinsCommandHandler)
        ] =
            "tests/CustomFields.Application.Tests/Commands/SweepOrphanedFieldDefinitionTwinsCommandHandlerTests.cs::Handle_ShouldReturnForbidden_WhenNotSuperUser",
        [typeof(CustomFields.Application.Queries.ReconcileEntityFieldValuesQueryHandler)] =
            "tests/CustomFields.Application.Tests/Queries/ReconcileEntityFieldValuesQueryHandlerTests.cs::Handle_ShouldReturnForbidden_WhenNotSuperUser",

        // Platform-versus-tenant ownership of a field or group definition.
        [typeof(CustomFields.Application.Commands.CreateFieldGroupCommandHandler)] =
            "tests/CustomFields.Application.Tests/Commands/CreateFieldGroupCommandHandlerTests.cs::Handle_ShouldReturnForbidden_WhenNonSuperUserRequestsGlobal",
        [typeof(CustomFields.Application.OptionSets.CreateOptionSetCommandHandler)] =
            "tests/CustomFields.Application.Tests/OptionSets/CreateOptionSetCommandHandlerTests.cs::Handle_RefusesGlobal_WhenTheCallerIsNotASuperUser",
        [typeof(CustomFields.Application.Queries.GetFieldHistoryQueryHandler)] =
            "tests/CustomFields.Application.Tests/History/GetFieldHistoryQueryHandlerTests.cs::Handle_ShouldForbidAPlatformOwnedFieldForATenantUser",

        // The definition-permission gates. Both denial tests were added by mutation testing after
        // deleting the guard survived the suite -- the exact failure mode this gate generalizes.
        [typeof(CustomFields.Application.Commands.DeleteCustomFieldCommandHandler)] =
            "tests/CustomFields.Application.Tests/Commands/DeleteCustomFieldCommandHandlerTests.cs::Handle_ShouldRefuse_WhenTheCallerLacksThePermission",
        [typeof(CustomFields.Application.Commands.UpdateCustomFieldCommandHandler)] =
            "tests/CustomFields.Application.Tests/Commands/UpdateCustomFieldCommandHandlerTests.cs::Handle_ShouldRefuse_WhenTheCallerLacksThePermission",

        // The owning entity type's resource permission, on the value read/write paths.
        [typeof(CustomFields.Application.Commands.SaveEntityCustomFieldValuesCommandHandler)] =
            "tests/CustomFields.Application.Tests/Commands/SaveEntityCustomFieldValuesCommandHandlerTests.cs::Handle_ShouldReturnForbidden_WhenCallerLacksUpdatePermission",
        [typeof(CustomFields.Application.Queries.GetBulkEntityCustomFieldValuesQueryHandler)] =
            "tests/CustomFields.Application.Tests/Queries/GetBulkEntityCustomFieldValuesQueryHandlerTests.cs::Handle_ShouldReturnForbidden_WhenCallerLacksOwnerResourcePermission",
        [typeof(CustomFields.Application.Queries.ExportCustomFieldValuesQueryHandler)] =
            "tests/CustomFields.Application.Tests/Queries/ExportCustomFieldValuesQueryHandlerTests.cs::Handle_ShouldReturnForbidden_WhenCallerLacksOwnerResourcePermission",

        // The owning record's update permission, demanded before an upload may claim that record as
        // the media file's owner.
        [typeof(API.Controllers.UploadsController)] =
            "tests/Media.Application.Tests/UploadsControllerOwnerPairTests.cs::UploadImage_WithoutUpdatePermissionOnTheOwningRecord_IsRefused",
        [typeof(Media.Application.Commands.StartUploadSessionCommandHandler)] =
            "tests/Media.Application.Tests/Commands/StartUploadSessionCommandOwnerPairTests.cs::WithoutUpdatePermissionOnTheOwningRecord_IsRefused",

        // Operational scope grant management commands.
        [
            typeof(Identity.Application.Commands.IdentityContext.GrantOperationalScopeCommandHandler)
        ] =
            "tests/Identity.Application.Tests/OperationalScopeGrantCommandHandlerTests.cs::Grant_RejectsDirectDispatchWithoutScopeManagementPermission",
        [
            typeof(Identity.Application.Commands.IdentityContext.RevokeOperationalScopeCommandHandler)
        ] =
            "tests/Identity.Application.Tests/OperationalScopeGrantCommandHandlerTests.cs::Revoke_RejectsDirectDispatchWithoutScopeManagementPermission",

        // TenantsController self-tenant PBAC boundary refusal.
        [typeof(API.Controllers.TenantsController)] =
            "tests/API.UnitTests/Controllers/TenantsControllerAuthorizationTests.cs::GetTenant_WhenOtherTenantAndHasOnlyViewSelfPermission_ReturnsForbid",

        // Governed /overview layout and Venue operational scope endpoints (SCRIPE-825 BE-825-S1).
        [typeof(Identity.Application.Queries.Tenant.GetCurrentTenantOverviewLayoutQueryHandler)] =
            "tests/Identity.Application.Tests/Account/AccountAndOverviewPreferencesTests.cs::OverviewLayoutHandlers_EnforceRbacImpersonationConcurrencyAndAudit",
        [
            typeof(Identity.Application.Commands.Tenant.UpdateCurrentTenantOverviewLayoutCommandHandler)
        ] =
            "tests/Identity.Application.Tests/Account/AccountAndOverviewPreferencesTests.cs::OverviewLayoutHandlers_EnforceRbacImpersonationConcurrencyAndAudit",
        [typeof(Identity.Application.Queries.Tenant.GetCurrentTenantVenueScopeModeQueryHandler)] =
            "tests/Identity.Application.Tests/Account/AccountAndOverviewPreferencesTests.cs::VenueScopeModeHandlers_RequireSecurityPolicyPermission_BlockImpersonation_AndAudit",
        [
            typeof(Identity.Application.Commands.Tenant.UpdateCurrentTenantVenueScopeModeCommandHandler)
        ] =
            "tests/Identity.Application.Tests/Account/AccountAndOverviewPreferencesTests.cs::VenueScopeModeHandlers_RequireSecurityPolicyPermission_BlockImpersonation_AndAudit",

        // Contacts backfill search terms platform operator refusal.
        [typeof(Contacts.Application.Commands.BackfillContactLookupSearchTermsCommandHandler)] =
            "tests/Contacts.Application.Tests/Commands/BackfillContactLookupSearchTermsCommandHandlerTests.cs::Backfill_requires_platform_operator",

        // CRM PBAC denials. These point either to a dedicated refusal test or to a direct
        // no-permission handler assertion in the shared CRM hardening suite.
        [typeof(CRM.Application.Commands.Accounts.CreateAccountCommandHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::RemainingCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Commands.Accounts.UpdateAccountCommandHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::RemainingCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Commands.Activities.CreateActivityFollowUpCommandHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::RemainingCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Commands.Activities.CreateSalesActivityCommandHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::RemainingCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Commands.Contacts.CreateContactCommandHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::RemainingCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Commands.Contacts.UpdateContactCommandHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::RemainingCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Commands.Leads.AssignLeadOwnerCommandHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::AssignLeadOwner_RejectsRawGuidMissingPermForeignLeadAndCrossTenantOwner_AndHydratesOwnerDisplayNameOnSuccess",
        [typeof(CRM.Application.Commands.Leads.CreateLeadCommandHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::RemainingCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Commands.Leads.LinkContactToLeadCommandHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::RemainingCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Commands.Leads.QualifyLeadCommandHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::RemainingCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Commands.Leads.UpdateLeadCommandHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::RemainingCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Commands.Settings.UpdateCrmUserPreferencesCommandHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::CoreCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Queries.Accounts.GetAccountByIdQueryHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::RemainingCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Queries.Accounts.GetAccountsQueryHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::CoreCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Queries.Accounts.LookupCandidateContactsQueryHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::RemainingCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Queries.Activities.GetSalesActivitiesQueryHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::CoreCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Queries.Contacts.GetContactByIdQueryHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::RemainingCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Queries.Contacts.GetContactsQueryHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::CoreCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Queries.Leads.GetLeadByIdQueryHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::RemainingCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Queries.Leads.GetLeadsQueryHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::RemainingCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Queries.Opportunities.GetOpportunitiesQueryHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::RemainingCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Queries.Opportunities.GetOpportunityByIdQueryHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::RemainingCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Queries.Reports.GetPipelineReportQueryHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::CoreCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Queries.Settings.GetCrmGovernanceCatalogQueryHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::CoreCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Queries.Settings.GetCrmSettingsQueryHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::RemainingCrmHandlers_EnforceMissingPbacPermissions_WithForbidden",
        [typeof(CRM.Application.Queries.Settings.LookupCrmAssigneesQueryHandler)] =
            "tests/CRM.Application.Tests/CrmSecurityAndWorkflowHardeningTests.cs::LookupCrmAssignees_WithoutCrmPermissions_ReturnsForbidden",

        // Newly covered refusal handlers across CRM, Communication/Core, Venue, and Identity:
        [typeof(CRM.Application.Commands.Pipelines.UpdateDefaultPipelineCommandHandler)] =
            "tests/CRM.Application.Tests/CrmDefaultPipelineManagementTests.cs::UpdateDefaultPipeline_WithoutManagePermission_ShouldReturnForbidden",
        [typeof(CRM.Application.Queries.Pipelines.GetDefaultPipelineQueryHandler)] =
            "tests/CRM.Application.Tests/CrmDefaultPipelineManagementTests.cs::GetDefaultPipeline_WithoutReadPermission_ShouldReturnForbidden",
        [typeof(Core.Application.Features.Notification.Commands.SendNotificationCommandHandler)] =
            "tests/Communication.Application.Tests/SendNotificationCommandHandlerTests.cs::Handle_RejectsExplicitTenant_ForTenantlessNonProtectedCallerWithoutTenantAccess",
        [typeof(Identity.Application.Commands.User.TransferUserCommandHandler)] =
            "tests/Identity.Application.Tests/TransferUserTenantAccessTests.cs::Transfer_DeniesTargetTenantOutsideCallerScopeBeforeLoadingTenantOrRole",
        [typeof(Identity.Application.Commands.Role.AssignPermissionsToRoleCommandHandler)] =
            "tests/Identity.Application.Tests/RoleTenantAuthorizationTests.cs::AssignPermissions_DeniesSystemRoleBeforePermissionMutation",
        [typeof(Identity.Application.Commands.Tenant.CreateTenantCommandHandler)] =
            "tests/Identity.Application.Tests/Queries/Tenant/TenantDrilldownTenantAccessTests.cs::CreateTenant_RejectsTenantlessNonProtectedCallerCreatingRootTenant",
        [typeof(Identity.Application.Commands.Tenant.UpdateTenantPermissionsCommandHandler)] =
            "tests/Identity.Application.Tests/UpdateTenantPermissionsCommandHandlerTests.cs::Handle_RejectsTenantlessCallerBeforeReadingOrChangingTenantPermissions",
        [typeof(Identity.Application.Commands.UserGroup.BulkDeleteAllUserGroupsCommandHandler)] =
            "tests/Identity.Application.Tests/UserGroupBulkAuthorizationTests.cs::BulkDeleteAll_DeniesTenantlessNonProtectedCallerBeforeBroadQuery",
        [typeof(Identity.Application.Commands.UserGroup.BulkDeleteUserGroupsCommandHandler)] =
            "tests/Identity.Application.Tests/UserGroupBulkAuthorizationTests.cs::BulkDelete_DeniesTenantlessNonProtectedCallerBeforeRepositoryWrite",
        [
            typeof(Identity.Application.Commands.UserGroup.BulkUpdateAllUserGroupsStatusCommandHandler)
        ] =
            "tests/Identity.Application.Tests/UserGroupBulkAuthorizationTests.cs::BulkUpdateAll_DeniesTenantlessNonProtectedCallerBeforeBroadQuery",
        [typeof(Identity.Application.Commands.UserGroup.BulkUpdateUserGroupsStatusCommandHandler)] =
            "tests/Identity.Application.Tests/UserGroupBulkAuthorizationTests.cs::BulkUpdate_DeniesTenantlessNonProtectedCallerBeforeRepositoryWrite",
        [typeof(Identity.Application.Commands.UserGroup.CreateUserGroupCommandHandler)] =
            "tests/Identity.Application.Tests/CreateUserGroupCommandHandlerTests.cs::Handle_TenantOutsideCallerScope_Rejected",
        [
            typeof(Identity.Application.Commands.UserGroup.CreateCurrentTenantUserGroupCommandHandler)
        ] =
            "tests/Identity.Application.Tests/CreateCurrentTenantUserGroupCommandHandlerTests.cs::Handle_TenantlessNonProtectedCaller_CannotCreateSystemGroup",
        [typeof(Identity.Application.Queries.Role.GetRolesQueryHandler)] =
            "tests/Identity.Application.Tests/RoleTenantAuthorizationTests.cs::RoleList_DeniesTenantlessNonProtectedCallerFromPlatformRoles",
        [typeof(Identity.Application.Queries.Tenant.GetCurrentTenantChildrenQueryHandler)] =
            "tests/Identity.Application.Tests/Queries/Tenant/TenantDrilldownTenantAccessTests.cs::GetCurrentTenantChildren_RejectsTenantlessNonProtectedCallerBeforeReadingTenants",
        [typeof(Identity.Application.Queries.Tenant.GetCurrentTenantHierarchyQueryHandler)] =
            "tests/Identity.Application.Tests/Queries/Tenant/TenantDrilldownTenantAccessTests.cs::GetCurrentTenantHierarchy_RejectsTenantlessNonProtectedCallerBeforeReadingTenants",
        [typeof(Identity.Application.Queries.Tenant.GetTenantsQueryHandler)] =
            "tests/Identity.Application.Tests/Queries/Tenant/TenantDrilldownTenantAccessTests.cs::GetTenants_RejectsTenantlessNonProtectedCallerWithTenantViewPermission",
        [typeof(Identity.Application.Queries.UserGroup.GetCurrentTenantUserGroupsQueryHandler)] =
            "tests/Identity.Application.Tests/Queries/UserGroup/GetCurrentTenantUserGroupsQueryHandlerTests.cs::Handle_DeniesNonProtectedTenantlessCallerFromListingSystemGroups",
        [typeof(Identity.Application.Queries.UserGroup.GetUserGroupsQueryHandler)] =
            "tests/Identity.Application.Tests/Queries/UserGroup/GetUserGroupsByTenantQueryHandlerTests.cs::PagedList_DeniesTenantlessCallerWithUnrestrictedScopeForExplicitTenant",
        [typeof(Venue.Application.Commands.GenerateGuestAccessCommandHandler)] =
            "tests/Venue.Application.Tests/Commands/GuestExperienceCommandHandlerTests.cs::GenerateGuestAccess_WhenOperatorLacksCancelPermission_EmitsViewOnlyCredential",

        // ── Academy handlers with real refusal tests verified in Academy.Application.Tests ──
        [typeof(Academy.Application.Commands.ActivateEnrollmentCommandHandler)] =
            "tests/Academy.Application.Tests/Enrollments/EnrollmentAndTrialTests.cs::ActivateEnrollment_WhenInvoicedWithOverrideMissingPermission_FailsForbidden",
        [typeof(Academy.Application.Commands.AssignAthleteToGroupCommandHandler)] =
            "tests/Academy.Application.Tests/Security/AcademySecurityMatrixTests.cs::AssignmentScopeGuard_CoachAccessingUnassignedGroup_IsRejectedFailClosed",
        [typeof(Academy.Application.Commands.CreateExternalLocationCommandHandler)] =
            "tests/Academy.Application.Tests/Security/AcademyBranchAndFlsHardeningTests.cs::Offerings_Locations_Overview_And_IntakeQuotas_EnforceBranchScope_AndNumericLimits",
        [typeof(Academy.Application.Commands.CreateGovernedEnrollmentCommandHandler)] =
            "tests/Academy.Application.Tests/Enrollments/EnrollmentAndTrialTests.cs::CrossTenantTrialOrEnrollment_FailsClosedWithNotFound",
        [typeof(Academy.Application.Commands.CreateProgramOfferingCommandHandler)] =
            "tests/Academy.Application.Tests/Offerings/OfferingTests.cs::CreateOffering_UserWithoutBranchAuthority_IsForbidden",
        [typeof(Academy.Application.Commands.TrainingSessionCommandHandler)] =
            "tests/Academy.Application.Tests/Security/AcademyBranchAndFlsHardeningTests.cs::TrainingSessionService_GetGroupContextAsync_DeniesUnauthorizedBranchEvenWithCreateAndUpdatePermissions",
        [typeof(Academy.Application.Commands.TransferAthleteGroupCommandHandler)] =
            "tests/Academy.Application.Tests/Security/AcademySecurityMatrixTests.cs::AssignmentScopeGuard_CoachAccessingUnassignedAthlete_IsRejectedFailClosed",
        [typeof(Academy.Application.Queries.GetAcademyFeesReceivablesQueryHandler)] =
            "tests/Academy.Application.Tests/Finance/AcademyFeesReceivablesTests.cs::A7_05_ShouldFailClosedWhenAccessingUnauthorizedBranch",
        [typeof(Academy.Application.Queries.GetAcademyOperationalMetricsQueryHandler)] =
            "tests/Academy.Application.Tests/Analytics/AcademyOperationalMetricsTests.cs::A8_08_BranchRestrictedUser_RequestingUnauthorizedBranch_ShouldReturnForbidden",
        [typeof(Academy.Application.Queries.GetAcademyOverviewQueryHandler)] =
            "tests/Academy.Application.Tests/Security/AcademyBranchAndFlsHardeningTests.cs::Offerings_Locations_Overview_And_IntakeQuotas_EnforceBranchScope_AndNumericLimits",
        [typeof(Academy.Application.Queries.GetAthletesQueryHandler)] =
            "tests/Academy.Application.Tests/Security/AcademyBranchAndFlsHardeningTests.cs::GetAthletes_And_SearchGuardians_EnforceBranchScope_PreventBlindOraclePhoneSearch_AndRedactPii",
        [typeof(Academy.Application.Queries.GetEnrollmentsQueryHandler)] =
            "tests/Academy.Application.Tests/Enrollments/EnrollmentAndTrialTests.cs::GetEnrollments_WhenCallerCannotAccessBranch_ReturnsForbidden",
        [typeof(Academy.Application.Queries.GetExternalLocationsQueryHandler)] =
            "tests/Academy.Application.Tests/Security/AcademyBranchAndFlsHardeningTests.cs::Offerings_Locations_Overview_And_IntakeQuotas_EnforceBranchScope_AndNumericLimits",
        [typeof(Academy.Application.Queries.GetGroupRosterQueryHandler)] =
            "tests/Academy.Application.Tests/Security/AcademyBranchAndFlsHardeningTests.cs::YouthSafeguarding_EnforcesAuditFailClosed_CanonicalDsrPerm_AgeMinValue_Evaluator_AndGroupRosterRedaction",
        [typeof(Academy.Application.Queries.GetProgramOfferingsQueryHandler)] =
            "tests/Academy.Application.Tests/Security/AcademyBranchAndFlsHardeningTests.cs::Offerings_Locations_Overview_And_IntakeQuotas_EnforceBranchScope_AndNumericLimits",
        [typeof(Academy.Application.Queries.GetTrainingGroupsQueryHandler)] =
            "tests/Academy.Application.Tests/Security/AcademyBranchAndFlsHardeningTests.cs::Offerings_Locations_Overview_And_IntakeQuotas_EnforceBranchScope_AndNumericLimits",
        [typeof(Academy.Application.Queries.GetTrialsQueryHandler)] =
            "tests/Academy.Application.Tests/Enrollments/EnrollmentAndTrialTests.cs::GetTrials_WhenCallerCannotAccessBranch_ReturnsForbidden",
        [typeof(Academy.Application.Queries.SearchGuardiansQueryHandler)] =
            "tests/Academy.Application.Tests/Security/AcademyBranchAndFlsHardeningTests.cs::GetAthletes_And_SearchGuardians_EnforceBranchScope_PreventBlindOraclePhoneSearch_AndRedactPii",

        // ── Marketplace platform-only and tenant-isolation handlers ──
        [typeof(Marketplace.Application.Commands.ApproveSubmissionCommandHandler)] =
            "tests/Marketplace.Application.Tests/Security/MarketplaceTenantIsolationAndIdorTests.cs::PlatformOnlyVerificationAndSubmissionReview_RejectTenantUsers_AndAllowPlatformUser",
        [typeof(Marketplace.Application.Commands.CreateAppCategoryCommandHandler)] =
            "tests/Marketplace.Application.Tests/Security/MarketplaceTenantIsolationAndIdorTests.cs::GlobalCategoryMutations_RejectTenantUsers_AndAllowPlatformUser",
        [typeof(Marketplace.Application.Commands.DeleteAppCategoryCommandHandler)] =
            "tests/Marketplace.Application.Tests/Security/MarketplaceTenantIsolationAndIdorTests.cs::GlobalCategoryMutations_RejectTenantUsers_AndAllowPlatformUser",
        [typeof(Marketplace.Application.Commands.RejectSubmissionCommandHandler)] =
            "tests/Marketplace.Application.Tests/Security/MarketplaceTenantIsolationAndIdorTests.cs::PlatformOnlyVerificationAndSubmissionReview_RejectTenantUsers_AndAllowPlatformUser",
        [typeof(Marketplace.Application.Commands.RequestRevisionsCommandHandler)] =
            "tests/Marketplace.Application.Tests/Security/MarketplaceTenantIsolationAndIdorTests.cs::PlatformOnlyVerificationAndSubmissionReview_RejectTenantUsers_AndAllowPlatformUser",
        [typeof(Marketplace.Application.Commands.UpdateAppCategoryCommandHandler)] =
            "tests/Marketplace.Application.Tests/Security/MarketplaceTenantIsolationAndIdorTests.cs::GlobalCategoryMutations_RejectTenantUsers_AndAllowPlatformUser",
        [typeof(Marketplace.Application.Commands.VerifyDeveloperCommandHandler)] =
            "tests/Marketplace.Application.Tests/Security/MarketplaceTenantIsolationAndIdorTests.cs::PlatformOnlyVerificationAndSubmissionReview_RejectTenantUsers_AndAllowPlatformUser",
        [typeof(Marketplace.Application.Queries.GetAppSubmissionsQueryHandler)] =
            "tests/Marketplace.Application.Tests/Security/MarketplaceTenantIsolationAndIdorTests.cs::GetAppSubmissions_AndById_EnforceOwningDeveloperTenantIsolation",
        [typeof(Marketplace.Application.Queries.GetDeveloperProfilesQueryHandler)] =
            "tests/Marketplace.Application.Tests/Security/MarketplaceTenantIsolationAndIdorTests.cs::GetDeveloperProfiles_ScopesToCallerTenant_AndRejectsTenantlessNonUser",
    };

    /// <summary>
    /// Types that consult the caller's authority to shape what they return rather than to refuse.
    /// There is no refusal for a refusal test to assert; each entry records what the decision
    /// actually does, so a future reader can tell a genuine scoping decision from a
    /// mis-attributed gate.
    /// </summary>
    private static readonly Dictionary<Type, string> ScopeOnlyDecisions = new()
    {
        // ── "Platform user sees all tenants, tenant user sees its own" ────────
        [typeof(API.Controllers.ComplianceDashboardController)] =
            "IsSuperUser picks null (all tenants) or the caller's tenant as the query filter.",
        [typeof(API.Controllers.ComplianceReportsController)] =
            "IsSuperUser picks null (all tenants) or the caller's tenant as the query filter.",
        [typeof(CustomFields.Application.Queries.GetFieldUsageQueryHandler)] =
            "IsSuperUser decides whether platform-owned fields appear in the usage report.",
        [typeof(CustomFields.Application.Queries.GetTenantEncryptionStatusQueryHandler)] =
            "IsSuperUser determines whether Platform Master Keyring status is returned when tenant context is null.",
        [typeof(CustomFields.Application.Commands.CreateFieldVisibilityRuleCommandHandler)] =
            "IsSystemProtectedUser and IsSuperUser check only whether a null-tenant caller owns "
            + "the target FieldDefinition twin under platform RLS scope before advancing its concurrency "
            + "stamp; tenant callers creating rules on global fields skip the platform twin write.",
        [typeof(CustomFields.Application.Commands.ImportSchemaBundleCommandHandler)] =
            "Schema portability currently rejects every import before evaluating IsSuperUser. "
            + "The containment response is covered by "
            + "tests/CustomFields.Application.Tests/Commands/ImportSchemaBundleCommandHandlerTests.cs"
            + "::Handle_ShouldReturnStableConflictBeforeInspectingAValidBundle.",
        [typeof(Entitlements.Application.Queries.Editions.GetEditions.GetEditionsQueryHandler)] =
            "IsSystemProtectedUser decides whether unpublished editions are listed.",
        [typeof(Identity.Application.Commands.TenantDomain.UpdateTenantDomainCommandHandler)] =
            "IsSystemProtectedUser allows a platform caller with no tenant claim to update domain configuration.",

        // ── HRMS contracting operations: HasPermission toggles sensitive field redaction (non-refusing) ──
        [typeof(Hrms.Application.Commands.DailyWages.ApproveDailyWageEntryCommandHandler)] =
            "HasPermission toggles redaction of daily rate and total amount fields in the returned DTO.",
        [typeof(Hrms.Application.Commands.DailyWages.GetForemanMusterCrewQueryHandler)] =
            "HasPermission toggles redaction of default daily rate; site access is enforced via HrmsSiteScopeHelper.",
        [typeof(Hrms.Application.Commands.DailyWages.RejectDailyWageEntryCommandHandler)] =
            "HasPermission toggles redaction of daily rate and total amount fields in the returned DTO.",
        [typeof(Hrms.Application.Commands.DailyWages.SubmitDailyWageEntryCommandHandler)] =
            "HasPermission toggles redaction of daily rate and total amount fields in the returned DTO.",
        [typeof(Hrms.Application.Commands.EndOfService.CancelEndOfServiceSettlementCommandHandler)] =
            "HasPermission toggles redaction of salary and settlement figures in the returned DTO.",
        [typeof(Hrms.Application.Commands.EndOfService.ListEndOfServiceSettlementsQueryHandler)] =
            "HasPermission toggles redaction of salary and settlement figures in the returned DTO.",
        [typeof(Hrms.Application.Commands.EndOfService.UpdateEndOfServiceClearanceCommandHandler)] =
            "HasPermission toggles redaction of salary and settlement figures in the returned DTO.",
        [typeof(Hrms.Application.Commands.Payroll.GenerateDraftPayrollRunCommandHandler)] =
            "IsSuperUser/HasPermission toggles redaction of sensitive payroll totals in the returned DTO.",
        [typeof(Hrms.Application.Commands.Payroll.RecalculateDraftPayrollRunCommandHandler)] =
            "IsSuperUser/HasPermission toggles redaction of sensitive payroll totals in the returned DTO.",
        [typeof(Hrms.Application.Commands.ProjectCosts.FinalizeProjectLabourCostBatchCommandHandler)] =
            "HasPermission toggles redaction of wage and allocated cost amounts in the returned DTO.",
        [typeof(Hrms.Application.Queries.BankFiles.GetPayrollBankPaymentBatchByIdQueryHandler)] =
            "HasPermission toggles masking of bank identifiers and net payable amounts in the returned DTO.",
        [typeof(Hrms.Application.Queries.BankFiles.GetPayrollBankPaymentBatchesQueryHandler)] =
            "HasPermission toggles masking of bank batch totals in the returned DTO.",
        [typeof(Hrms.Application.Queries.BankFiles.PreviewPayrollBankPaymentFileQueryHandler)] =
            "HasPermission toggles masking of bank identifiers and net payable amounts in the preview DTO.",
        [typeof(Hrms.Application.Queries.DailyWages.GetDailyWageEntriesQueryHandler)] =
            "HasPermission toggles redaction of daily rate and total amount fields in the returned DTO.",
        [typeof(Hrms.Application.Queries.DailyWages.GetDailyWageSummaryQueryHandler)] =
            "HasPermission toggles redaction of total amount in the summary DTO.",
        [typeof(Hrms.Application.Queries.EmployeeOperations.GetEmployeeAdvancesQueryHandler)] =
            "HasPermission toggles redaction of principal and repayment amounts in the returned DTO.",
        [typeof(Hrms.Application.Queries.EmployeeOperations.GetEmployeePenaltiesQueryHandler)] =
            "HasPermission toggles redaction of monetary penalty amounts in the returned DTO.",
        [typeof(Hrms.Application.Queries.ProjectCosts.GetProjectLabourCostBatchByIdQueryHandler)] =
            "HasPermission toggles redaction of wage and allocated cost amounts in the returned DTO.",
        [typeof(Hrms.Application.Queries.ProjectCosts.GetProjectLabourCostBatchesQueryHandler)] =
            "HasPermission toggles redaction of payroll and allocated cost totals in the returned DTO.",
        [typeof(Hrms.Application.Queries.Statutory.GetEtaQuarterlyReportQueryHandler)] =
            "HasPermission toggles masking of National ID, Tax ID, and earnings totals in the returned report.",
        [typeof(Hrms.Application.Queries.Statutory.GetIncomeTaxReportQueryHandler)] =
            "HasPermission toggles masking of National ID, Tax ID, and earnings totals in the returned report.",
        [typeof(Hrms.Application.Queries.Statutory.GetNosiForm2ReportQueryHandler)] =
            "HasPermission toggles masking of National ID, SI number, and wage totals in the returned report.",
        [typeof(Hrms.Application.Queries.Statutory.GetSocialInsuranceReportQueryHandler)] =
            "HasPermission toggles masking of National ID, SI number, and wage totals in the returned report.",

        // ── Menu and navigation projection ──────────────────────────────────────
        [typeof(Identity.Application.Queries.Menu.GetAuthorizedNavigationQueryHandler)] =
            "IsSuperUser decides which menu items are projected for the caller.",
        [typeof(Identity.Application.Queries.Menu.GetAuthorizedRoutesQueryHandler)] =
            "IsSuperUser decides which routes are projected for the caller.",
        [typeof(Identity.Application.Queries.Menu.GetAuthorizedWorkspacesQueryHandler)] =
            "IsSuperUser decides which workspaces are projected for the caller.",
        [typeof(Identity.Application.Queries.Menu.GetLandingTargetsQueryHandler)] =
            "IsSystemProtectedUser restricts platform_role landing target projection for tenant-bound callers.",
        [typeof(Identity.Application.Queries.IdentityContext.GetActorContextQueryHandler)] =
            "Reports the caller's own IsSuperUser/IsSystemProtectedUser back to it as context.",

        // ── Filtering by reachable tenant ───────────────────────────────────────
        [
            typeof(Entitlements.Application.Commands.Billing.SendInvoiceEmail.SendInvoiceEmailCommandHandler)
        ] = "CanAccessTenantAsync decides whether the invoice is in scope before sending.",
        [
            typeof(Entitlements.Application.Queries.Analytics.GetTenantHealthById.GetTenantHealthByIdQueryHandler)
        ] = "CanAccessTenantAsync narrows the health lookup to reachable tenants.",
        [
            typeof(Entitlements.Application.Queries.Billing.GetInvoiceById.GetInvoiceByIdQueryHandler)
        ] = "CanAccessTenantAsync narrows the invoice lookup to reachable tenants.",
        [typeof(Entitlements.Application.Queries.Billing.GetInvoicePdf.GetInvoicePdfQueryHandler)] =
            "CanAccessTenantAsync narrows the invoice PDF lookup to reachable tenants.",
        [
            typeof(Identity.Application.Queries.Tenant.GetAvailablePermissionsForTenantCreationQueryHandler)
        ] = "CanAccessTenant filters the offered permission list to reachable tenants.",

        // ── Role and user movement ─────────────────────────────────────────────
        [typeof(Identity.Application.Commands.Role.CloneRoleCommandHandler)] =
            "IsSystemProtectedUser decides whether a system role may be cloned across tenants.",

        // ── Refusals the scanner cannot see: NotFound, not Forbidden ────────────
        [typeof(CustomFields.Application.Commands.UpdateFieldVisibilityRuleCommandHandler)] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context "
            + "caller editing a platform-owned rule. Covered by "
            + "tests/CustomFields.Application.Tests/Commands/FieldVisibilityRuleCrudTests.cs"
            + "::Update_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperUser.",
        [typeof(CustomFields.Application.Commands.DeleteFieldVisibilityRuleCommandHandler)] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context "
            + "caller deleting a platform-owned rule. Covered by "
            + "tests/CustomFields.Application.Tests/Commands/FieldVisibilityRuleCrudTests.cs"
            + "::Delete_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperUser.",

        // ── The 2026-08-27 null-tenant ownership-guard fix, NotFound-surface handlers ────────
        [typeof(Identity.Application.Commands.User.RemoveRoleFromUserCommandHandler)] =
            "IsSystemProtectedUser gates a real refusal (NotFound, not Forbidden) for a platform-context "
            + "caller. Covered by tests/AuthorizationGates.Tests/IdentityUserAndTenantDomainOwnershipRefusalTests.cs"
            + "::RemoveRoleFromUser_ShouldReturnNotFound_WhenCallerHasNoTenantClaimAndIsNotSystemProtected.",
        [typeof(Identity.Application.Commands.User.TransferProtectionCommandHandler)] =
            "IsSystemProtectedUser gates a real refusal (NotFound, not Forbidden) for a platform-context "
            + "caller. Covered by tests/AuthorizationGates.Tests/IdentityUserAndTenantDomainOwnershipRefusalTests.cs"
            + "::TransferProtection_ShouldReturnNotFound_WhenCallerHasNoTenantClaimAndIsNotSystemProtected.",
        [typeof(Identity.Application.Queries.TenantDomain.GetTenantDomainsQueryHandler)] =
            "IsSystemProtectedUser gates a real refusal (NotFound, not Forbidden) for a platform-context "
            + "caller. Covered by tests/AuthorizationGates.Tests/IdentityUserAndTenantDomainOwnershipRefusalTests.cs"
            + "::GetTenantDomains_ShouldReturnNotFound_WhenCallerHasNoTenantClaimAndIsNotSystemProtected.",

        [typeof(Compliance.Application.Queries.Dsr.GetDsrByIdQueryHandler)] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context caller. "
            + "Covered by tests/AuthorizationGates.Tests/ComplianceAndEntitlementsOwnershipRefusalTests.cs"
            + "::GetDsrById_ShouldReturnNotFound_WhenCallerHasNoTenantClaimAndIsNotSuperUser.",
        [
            typeof(Entitlements.Application.Commands.Commissions.RetryCommissionInvoiceCharge.RetryCommissionInvoiceChargeCommandHandler)
        ] =
            "IsSystemProtectedUser gates a real refusal (NotFound, not Forbidden) for a platform-context "
            + "caller. Covered by tests/AuthorizationGates.Tests/ComplianceAndEntitlementsOwnershipRefusalTests.cs"
            + "::RetryCommissionInvoiceCharge_ShouldReturnNotFound_WhenCallerHasNoTenantClaimAndIsNotSystemProtectedUser.",

        [typeof(CustomFields.Application.Commands.DeleteFieldGroupCommandHandler)] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context caller. "
            + "Covered by tests/AuthorizationGates.Tests/CustomFieldsOwnershipRefusalTests.cs"
            + "::DeleteFieldGroup_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperUser.",
        [typeof(CustomFields.Application.Commands.ReorderFieldGroupsCommandHandler)] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context caller. "
            + "Covered by tests/AuthorizationGates.Tests/CustomFieldsOwnershipRefusalTests.cs"
            + "::ReorderFieldGroups_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperUser.",
        [typeof(CustomFields.Application.Commands.UpdateFieldGroupCommandHandler)] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context caller. "
            + "Covered by tests/AuthorizationGates.Tests/CustomFieldsOwnershipRefusalTests.cs"
            + "::UpdateFieldGroup_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperUser.",
        [typeof(CustomFields.Application.FieldVersions.GetFieldVersionsQueryHandler)] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context caller. "
            + "Covered by tests/AuthorizationGates.Tests/CustomFieldsOwnershipRefusalTests.cs"
            + "::GetFieldVersions_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperUser.",
        [typeof(CustomFields.Application.OptionSets.CreateOptionSetVersionCommandHandler)] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context caller. "
            + "Covered by tests/AuthorizationGates.Tests/CustomFieldsOwnershipRefusalTests.cs"
            + "::CreateOptionSetVersion_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperUser.",
        [typeof(CustomFields.Application.OptionSets.DeleteOptionSetCommandHandler)] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context caller. "
            + "Covered by tests/AuthorizationGates.Tests/CustomFieldsOwnershipRefusalTests.cs"
            + "::DeleteOptionSet_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperUser.",
        [typeof(CustomFields.Application.OptionSets.GetOptionSetByIdQueryHandler)] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context caller. "
            + "Covered by tests/AuthorizationGates.Tests/CustomFieldsOwnershipRefusalTests.cs"
            + "::GetOptionSetById_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperUser.",
        [typeof(CustomFields.Application.OptionSets.GetOptionSetVersionQueryHandler)] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context caller. "
            + "Covered by tests/AuthorizationGates.Tests/CustomFieldsOwnershipRefusalTests.cs"
            + "::GetOptionSetVersion_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperUser.",
        [typeof(CustomFields.Application.OptionSets.PublishOptionSetVersionCommandHandler)] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context caller. "
            + "Covered by tests/AuthorizationGates.Tests/CustomFieldsOwnershipRefusalTests.cs"
            + "::PublishOptionSetVersion_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperUser.",
        [typeof(CustomFields.Application.OptionSets.UnbindOptionSetCommandHandler)] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context caller. "
            + "Covered by tests/AuthorizationGates.Tests/CustomFieldsOwnershipRefusalTests.cs"
            + "::UnbindOptionSet_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperUser.",
        [typeof(CustomFields.Application.OptionSets.UpdateOptionSetCommandHandler)] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context caller. "
            + "Covered by tests/AuthorizationGates.Tests/CustomFieldsOwnershipRefusalTests.cs"
            + "::UpdateOptionSet_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperUser.",
        [typeof(CustomFields.Application.OptionSets.UpdateOptionSetVersionCommandHandler)] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context caller. "
            + "Covered by tests/AuthorizationGates.Tests/CustomFieldsOwnershipRefusalTests.cs"
            + "::UpdateOptionSetVersion_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperUser.",

        [
            typeof(Communication.Application.Commands.Templates.ArchiveMessageTemplateCommandHandler)
        ] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context caller. "
            + "Covered by tests/AuthorizationGates.Tests/CommunicationAndWorkManagementOwnershipRefusalTests.cs"
            + "::ArchiveMessageTemplate_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperUser.",
        [
            typeof(Communication.Application.Commands.Templates.PublishMessageTemplateCommandHandler)
        ] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context caller. "
            + "Covered by tests/AuthorizationGates.Tests/CommunicationAndWorkManagementOwnershipRefusalTests.cs"
            + "::PublishMessageTemplate_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperUser.",
        [typeof(WorkManagement.Application.Commands.DeleteWorkItemCommandHandler)] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context caller. "
            + "Covered by tests/AuthorizationGates.Tests/CommunicationAndWorkManagementOwnershipRefusalTests.cs"
            + "::DeleteWorkItem_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperUser.",
        [typeof(WorkManagement.Application.Commands.UpdateWorkItemCommandHandler)] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context caller. "
            + "Covered by tests/AuthorizationGates.Tests/CommunicationAndWorkManagementOwnershipRefusalTests.cs"
            + "::UpdateWorkItem_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperUser.",

        [
            typeof(Core.Application.Features.MessageTemplates.Commands.UpdateMessageTemplateCommandHandler)
        ] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context caller. "
            + "Covered by tests/Core.Application.Tests/Features/MessageTemplates/MessageTemplateOwnershipGuardTests.cs"
            + "::Update_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperUser.",
        [
            typeof(Core.Application.Features.MessageTemplates.Commands.DeleteMessageTemplateCommandHandler)
        ] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context caller. "
            + "Covered by tests/Core.Application.Tests/Features/MessageTemplates/MessageTemplateOwnershipGuardTests.cs"
            + "::Delete_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperUser.",
        [
            typeof(Core.Application.Features.MessageTemplates.Commands.ResetMessageTemplateDesignCommandHandler)
        ] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context caller. "
            + "Covered by tests/Core.Application.Tests/Features/MessageTemplates/MessageTemplateOwnershipGuardTests.cs"
            + "::ResetDesign_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperUser.",
        [
            typeof(Core.Application.Features.MessageTemplates.Commands.CloneMessageTemplateCommandHandler)
        ] =
            "IsSuperUser gates a real refusal (NotFound, not Forbidden) for a platform-context caller. "
            + "Covered by tests/Communication.Application.Tests/MessageTemplateCloneAndLifecycleOwnershipTests.cs"
            + "::Handle_BlocksClone_WhenNullTenantCallerIsNotSuperUser.",

        [typeof(CustomFields.Application.Commands.StartTenantRewrapMigrationCommandHandler)] =
            "IsSuperUser decides whether cross-tenant migration is allowed without error.",

        [typeof(Venue.Application.Queries.VenueAttentionQueryHandler)] =
            "HasPermission checks scope and filters attention signals for the caller.",

        [typeof(Contacts.Application.Queries.GetContactsQueryHandler)] =
            "HasPermission decides whether people, organizations, contact points, and roles sub-entities are projected.",

        [typeof(Hrms.Application.Queries.GetExpiringContractsQueryHandler)] =
            "IsSuperUser/HasPermission decides only whether contract BaseSalary is included or nulled on tenant-scoped expiring contracts.",

        [typeof(Hrms.Application.Queries.Overview.GetHrmsOverviewQueryHandler)] =
            "HasPermission decides only whether compensation summary figures are returned or redacted in the tenant-scoped HRMS overview.",

        [typeof(Hrms.Application.Queries.Payroll.GetPayrollRunsQueryHandler)] =
            "HasPermission decides only whether gross/net totals are returned or redacted in the tenant-scoped payroll run list.",

        [typeof(Academy.Application.Commands.AddAthleteSportParticipationCommandHandler)] =
            "HasPermission/IsSystemProtectedUser scopes sport participation updates with cross-tenant and branch refusal verified in AcademyBranchAndFlsHardeningTests.",

        [typeof(Academy.Application.Commands.RotateAthleteQrCommandHandler)] =
            "HasPermission/IsSystemProtectedUser scopes athlete QR rotation with branch isolation verified in AcademyBranchAndFlsHardeningTests.",

        [typeof(Academy.Application.Queries.GetAthleteQrQueryHandler)] =
            "HasPermission/IsSystemProtectedUser scopes athlete QR retrieval with branch isolation verified in AcademyBranchAndFlsHardeningTests.",

        // ── Identity Role, Tenant, and UserGroup NotFound-surface and scope-only handlers ──
        [typeof(Identity.Application.Commands.Role.CreateRoleCommandHandler)] =
            "HasPermissionForTenant gates a real refusal (NotFound, not Forbidden) for unauthorized tenant role creation. Covered by tests/Identity.Application.Tests/RoleTenantAuthorizationTests.cs::CreateRole_DeniesGlobalRoleToNonProtectedCaller.",
        [typeof(Identity.Application.Commands.Role.DeleteRoleCommandHandler)] =
            "HasPermissionForTenant gates a real refusal (NotFound, not Forbidden) for unauthorized tenant role deletion. Covered by tests/Identity.Application.Tests/RoleTenantAuthorizationTests.cs::DeleteRole_DeniesSystemRoleBeforeGuardianOrDelete.",
        [typeof(Identity.Application.Commands.Role.RemovePermissionFromRoleCommandHandler)] =
            "HasPermissionForTenant gates a real refusal (NotFound, not Forbidden) for unauthorized role permission removal. Covered by tests/Identity.Application.Tests/RoleTenantAuthorizationTests.cs::RemovePermission_DeniesSystemRoleBeforeMutation.",
        [typeof(Identity.Application.Commands.Role.UpdateRoleCommandHandler)] =
            "HasPermissionForTenant gates a real refusal (NotFound, not Forbidden) for unauthorized tenant role update. Covered by tests/Identity.Application.Tests/RoleTenantAuthorizationTests.cs::UpdateRole_DeniesSystemRoleToNonProtectedCaller.",
        [typeof(Identity.Application.Commands.Tenant.UploadTenantLogoCommandHandler)] =
            "CanAccessTenant and HasPermission gate a real refusal (NotFound, not Forbidden) for unauthorized tenant logo upload.",
        [typeof(Identity.Application.Commands.UserGroup.AddMembersToGroupCommandHandler)] =
            "HasPermissionForTenant gates a real refusal (NotFound, not Forbidden) for unauthorized group member addition.",
        [typeof(Identity.Application.Commands.UserGroup.DeleteUserGroupCommandHandler)] =
            "HasPermissionForTenant gates a real refusal (NotFound, not Forbidden) for unauthorized user group deletion.",
        [typeof(Identity.Application.Commands.UserGroup.RemoveMemberFromGroupCommandHandler)] =
            "HasPermissionForTenant gates a real refusal (NotFound, not Forbidden) for unauthorized group member removal.",
        [typeof(Identity.Application.Commands.UserGroup.SetGroupRestrictionsCommandHandler)] =
            "HasPermissionForTenant gates a real refusal (NotFound, not Forbidden) for unauthorized group restriction mutation.",
        [typeof(Identity.Application.Commands.UserGroup.SetGroupRolesCommandHandler)] =
            "HasPermissionForTenant gates a real refusal (NotFound, not Forbidden) for unauthorized group role mutation.",
        [typeof(Identity.Application.Commands.UserGroup.UpdateUserGroupCommandHandler)] =
            "HasPermissionForTenant gates a real refusal (NotFound, not Forbidden) for unauthorized user group update.",
        [typeof(Identity.Application.Queries.Role.GetCurrentTenantRolesQueryHandler)] =
            "HasPermissionForTenant gates a real refusal (NotFound, not Forbidden) for unauthorized tenant role list. Covered by tests/Identity.Application.Tests/RoleTenantAuthorizationTests.cs::CurrentTenantRoleList_DeniesTenantlessNonProtectedCallerFromPlatformRoles.",
        [typeof(Identity.Application.Queries.Role.GetRoleUserCountQueryHandler)] =
            "HasPermissionForTenant gates a real refusal (NotFound, not Forbidden) for unauthorized role user count. Covered by tests/Identity.Application.Tests/RoleTenantAuthorizationTests.cs::RoleUserCount_DeniesCallerOutsideTargetTenantBeforeCounting.",
        [typeof(Identity.Application.Queries.Role.GetRoleByIdQueryHandler)] =
            "HasPermissionForTenant gates a real refusal (NotFound, not Forbidden) for unauthorized role lookup. Covered by tests/Identity.Application.Tests/RoleTenantAuthorizationTests.cs::RoleDetails_DeniesCallerOutsideTargetTenant.",
        [typeof(Identity.Application.Queries.Role.GetRolePermissionsQueryHandler)] =
            "HasPermissionForTenant gates a real refusal (NotFound, not Forbidden) for unauthorized role permissions lookup.",
        [typeof(Identity.Application.Queries.Role.GetRoleWorkspaceEntriesQueryHandler)] =
            "HasPermissionForTenant gates a real refusal (NotFound, not Forbidden) for unauthorized role workspace entry lookup. Covered by tests/AuthorizationGates.Tests/IdentityWorkspaceEntryRefusalTests.cs::GetRoleWorkspaceEntries_CrossTenantOrPlatform_ReturnsNotFound.",
        [typeof(Identity.Application.Queries.Tenant.GetTenantUsersQueryHandler)] =
            "CanAccessTenant and HasPermission gate a real refusal (NotFound, not Forbidden) for unauthorized tenant users list. Covered by tests/Identity.Application.Tests/Queries/Tenant/TenantDrilldownTenantAccessTests.cs::GetTenantUsers_RejectsTenantlessCallerEvenWhenPermissionScopeIsUnrestricted.",
        [typeof(Identity.Application.Queries.Tenant.GetTenantByIdQueryHandler)] =
            "CanAccessTenant and HasPermission gate a real refusal (NotFound, not Forbidden) for unauthorized tenant detail lookup.",
        [typeof(Identity.Application.Queries.Tenant.GetTenantChildrenQueryHandler)] =
            "CanAccessTenant and HasPermission gate a real refusal (NotFound, not Forbidden) for unauthorized tenant children lookup. Covered by tests/Identity.Application.Tests/Queries/Tenant/GetTenantChildrenScopeAuthorizationTests.cs::Handle_RejectsTenantlessNonProtectedUserEvenWithUnrestrictedPermissionScope.",
        [typeof(Identity.Application.Queries.Tenant.GetTenantDescendantCountQueryHandler)] =
            "CanAccessTenant and HasPermission gate a real refusal (NotFound, not Forbidden) for unauthorized tenant descendant count.",
        [typeof(Identity.Application.Queries.Tenant.GetTenantPermissionsGroupedQueryHandler)] =
            "CanAccessTenant and HasPermission gate a real refusal (NotFound, not Forbidden) for unauthorized grouped tenant permissions lookup.",
        [typeof(Identity.Application.Queries.Tenant.GetTenantPermissionsQueryHandler)] =
            "CanAccessTenant and HasPermission gate a real refusal (NotFound, not Forbidden) for unauthorized tenant permissions lookup.",
        [typeof(Identity.Application.Queries.Tenant.GetTenantRolesQueryHandler)] =
            "CanAccessTenant and HasPermission gate a real refusal (NotFound, not Forbidden) for unauthorized tenant roles lookup. Covered by tests/Identity.Application.Tests/Queries/Tenant/TenantDrilldownTenantAccessTests.cs::GetTenantRoles_RejectsTenantlessCallerBeforeReadingTenant.",
        [typeof(Identity.Application.Queries.Tenant.GetTenantSettingsQueryHandler)] =
            "CanAccessTenant and HasPermission gate a real refusal (NotFound, not Forbidden) for unauthorized tenant settings lookup.",
        [typeof(Identity.Application.Queries.Tenant.GetTenantStatsQueryHandler)] =
            "CanAccessTenant and HasPermission gate a real refusal (NotFound, not Forbidden) for unauthorized tenant stats lookup.",
        [typeof(Identity.Application.Queries.UserGroup.GetUserGroupByIdQueryHandler)] =
            "HasPermissionForTenant gates a real refusal (NotFound, not Forbidden) for unauthorized user group detail lookup.",
        [typeof(Identity.Application.Queries.UserGroup.GetUserGroupsByTenantQueryHandler)] =
            "CanAccessTenant and HasPermission gate a real refusal (NotFound, not Forbidden) for unauthorized tenant user groups lookup.",
        [typeof(Identity.Application.Commands.IdentityContext.GrantScopedAccessCommandHandler)] =
            "AccountScopePolicyHelper.IsSystemProtectedUser and RecordScope escalation validation gate self-grant, AllTenants, PlatformOnly, and non-protected tenant_wide/hierarchy/delegation overrides. Covered by tests/AuthorizationGates.Tests/IdentityAuthorizationRefusalTests.cs::GrantScopedAccess_ShouldRefuse_WhenNonProtectedCallerGrantsSelfOrAllTenants.",

        // ── OrganizationCore TeamMembership NotFound-surface query ────────────────
        [typeof(OrganizationCore.Application.Queries.GetTeamMembersQueryHandler)] =
            "HasPermissionForTenant gates a real refusal (NotFound, not Forbidden) for unauthorized or cross-tenant team membership lookup. Covered by tests/AuthorizationGates.Tests/OrganizationCoreOwnershipRefusalTests.cs::GetTeamMembers_ShouldReturnNotFound_WhenCallerLacksTeamsViewForTeamTenant.",

        // ── Marketplace NotFound-surface query ──────────────────────────────────
        [typeof(Marketplace.Application.Queries.GetAppSubmissionByIdQueryHandler)] =
            "IsSystemProtectedUser gates a real refusal (NotFound, not Forbidden) for a tenantless non-platform caller without querying StrictTenant DeveloperProfile under platform RLS scope. Covered by tests/Marketplace.Application.Tests/Security/MarketplaceTenantIsolationAndIdorTests.cs::GetAppSubmissions_AndById_EnforceOwningDeveloperTenantIsolation.",
    };

    [Fact]
    [Trait("Category", "RuntimeArchitecture")]
    public void EveryRemoteCoverageClaim_NamesATestThatStillExists()
    {
        // What keeps RefusalCoveredInAModuleTestProject from becoming a suppression list. The
        // typeof half of each entry cannot rot, but the test it points at lives in an assembly
        // this one cannot see, so the only way to hold the claim to account is to read the file.
        // Source-text assertion, the same technique RuntimeArchitectureTests already uses for
        // properties reflection cannot reach.
        var backendRoot = FindBackendRoot();
        var broken = new List<string>();

        foreach (var (type, claim) in RefusalCoveredInAModuleTestProject)
        {
            var separator = claim.IndexOf("::", StringComparison.Ordinal);
            if (separator < 0)
            {
                broken.Add($"{type.Name}: claim \"{claim}\" is not in 'path::TestMethodName' form");
                continue;
            }

            var relativePath = claim[..separator];
            var testMethod = claim[(separator + 2)..];
            var fullPath = Path.Combine(
                backendRoot,
                relativePath.Replace('/', Path.DirectorySeparatorChar)
            );

            if (!File.Exists(fullPath))
            {
                broken.Add($"{type.Name}: {relativePath} does not exist");
            }
            else if (!File.ReadAllText(fullPath).Contains(testMethod, StringComparison.Ordinal))
            {
                broken.Add(
                    $"{type.Name}: {relativePath} no longer contains a test named {testMethod}"
                );
            }
        }

        broken
            .Should()
            .BeEmpty(
                "each remotely-covered type must still name a real test. If the test moved, update the "
                    + "claim; if it was deleted, the type is uncovered and belongs in "
                    + $"{nameof(KnownUncoveredRefusals)}:{Environment.NewLine}  "
                    + string.Join(Environment.NewLine + "  ", broken)
            );
    }

    /// <summary>Walks up from the test binaries to the directory holding the solution file.</summary>
    private static string FindBackendRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (
            directory is not null
            && !File.Exists(Path.Combine(directory.FullName, "SCRIPE-Backend.slnx"))
            && !File.Exists(Path.Combine(directory.FullName, "SCRIPE-Backend.slnx"))
        )
        {
            directory = directory.Parent;
        }

        directory.Should().NotBeNull();
        return directory!.FullName;
    }
}
