using System.Collections;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Academy.Application.Abstractions;
using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Infrastructure.Persistence;
using Academy.Infrastructure.Services;
using API.Controllers;
using API.Controllers.SportsCore;
using API.Extensions;
using API.Filters;
using API.Middleware;
using API.Security;
using Asp.Versioning;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using AstraFlow.Security;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Personnel;
using Core.Application.Abstractions.Seeding;
using Core.Application.Abstractions.Sports;
using Core.Application.Authorization;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Application.Security;
using Core.Application.Services;
using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Identity.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace API.UnitTests.Security;

/// <summary>
/// Adversarial security suite covering all 16 SportsCore &amp; Academy HTTP controllers:
/// encrypted wire-ID lockstep, fail-closed binder/body/query/nested-JSON validation,
/// unversioned route removal, PBAC &amp; feature-gate isolation, UAT environment gating,
/// CSPRNG QR rotation idempotency replay protection, anonymous public card rate limiting,
/// CWE-1236 CSV formula neutralization, union field-level security, and notification wire IDs.
/// </summary>
public sealed class AcademyWireIdAndEndpointSecurityTests
{
    private static readonly Type[] ManagedControllerTypes =
    [
        typeof(SportsController),
        typeof(AcademyAnalyticsController),
        typeof(AcademyAthletesController),
        typeof(AcademyAttendanceController),
        typeof(AcademyEnrollmentsController),
        typeof(AcademyFinanceController),
        typeof(AcademyGroupsController),
        typeof(AcademyLocationsController),
        typeof(AcademyOfferingsController),
        typeof(AcademyOverviewController),
        typeof(AcademyProgramsController),
        typeof(AcademySeasonsController),
        typeof(AcademySessionsController),
        typeof(AcademySportsController),
        typeof(AcademyTrialsController),
        typeof(AcademyUatController),
    ];

    private static readonly IReadOnlyDictionary<
        Type,
        (string Module, string Resource)
    > ExpectedControllerContracts = new Dictionary<Type, (string Module, string Resource)>
    {
        [typeof(SportsController)] = ("SportsCore", "sports-core.sports"),
        [typeof(AcademyAnalyticsController)] = ("Academy", "academy-overview"),
        [typeof(AcademyAthletesController)] = ("Academy", "academy-athletes"),
        [typeof(AcademyAttendanceController)] = ("Academy", "academy-attendance"),
        [typeof(AcademyEnrollmentsController)] = ("Academy", "academy-enrollments"),
        [typeof(AcademyFinanceController)] = ("Academy", "academy-enrollments"),
        [typeof(AcademyGroupsController)] = ("Academy", "academy-groups"),
        [typeof(AcademyLocationsController)] = ("Academy", "academy-locations"),
        [typeof(AcademyOfferingsController)] = ("Academy", "academy-offerings"),
        [typeof(AcademyOverviewController)] = ("Academy", "academy-overview"),
        [typeof(AcademyProgramsController)] = ("Academy", "academy-programs"),
        [typeof(AcademySeasonsController)] = ("Academy", "academy-programs"),
        [typeof(AcademySessionsController)] = ("Academy", "academy-sessions"),
        [typeof(AcademySportsController)] = ("Academy", "academy-programs"),
        [typeof(AcademyTrialsController)] = ("Academy", "academy-trials"),
        [typeof(AcademyUatController)] = ("Academy", "system.security"),
    };

    // ───────────────────────────────────────────────────────────────────────────
    // 1. Controller Metadata, PBAC Parity, Route Constraints & Binder Lockstep
    // ───────────────────────────────────────────────────────────────────────────

    [Fact]
    public void All16Controllers_EnforceModuleResourceOperationalUserOnlyAuthorization_VersionedRoutes_AndEncryptedBinders()
    {
        var permissionCatalog = BuildRealPermissionCatalog();
        ManagedControllerTypes.Should().HaveCount(16);

        var violations = new List<string>();

        foreach (var controller in ManagedControllerTypes)
        {
            var expected = ExpectedControllerContracts[controller];

            var moduleAttr = controller.GetCustomAttribute<BelongsToModuleAttribute>(inherit: true);
            if (
                moduleAttr is null
                || !string.Equals(moduleAttr.ModuleName, expected.Module, StringComparison.Ordinal)
            )
            {
                violations.Add(
                    $"{controller.Name}: missing or mismatched [BelongsToModule(\"{expected.Module}\")]"
                );
            }

            var resourceAttr = controller.GetCustomAttribute<ResourceAttribute>(inherit: true);
            if (
                resourceAttr is null
                || !string.Equals(
                    resourceAttr.ResourceName,
                    expected.Resource,
                    StringComparison.Ordinal
                )
            )
            {
                violations.Add(
                    $"{controller.Name}: missing or mismatched [Resource(\"{expected.Resource}\")]"
                );
            }

            if (controller.GetCustomAttribute<OperationalUserOnlyAttribute>(inherit: true) is null)
            {
                violations.Add($"{controller.Name}: missing [OperationalUserOnly]");
            }

            if (!controller.GetCustomAttributes(inherit: true).Any(a => a is AuthorizeAttribute))
            {
                violations.Add($"{controller.Name}: missing [Authorize]");
            }

            var rateAttr = controller.GetCustomAttribute<EnableRateLimitingAttribute>(
                inherit: true
            );
            if (
                rateAttr is null
                || !string.Equals(rateAttr.PolicyName, "per-user", StringComparison.Ordinal)
            )
            {
                violations.Add(
                    $"{controller.Name}: missing class-level [EnableRateLimiting(\"per-user\")]"
                );
            }

            var routeAttr = controller.GetCustomAttribute<RouteAttribute>(inherit: true);
            if (
                routeAttr is null
                || !routeAttr.Template.StartsWith(
                    "api/v{version:apiVersion}/",
                    StringComparison.Ordinal
                )
            )
            {
                violations.Add(
                    $"{controller.Name}: route '{routeAttr?.Template}' must be versioned under api/v{{version:apiVersion}}/"
                );
            }
            else if (routeAttr.Template.Contains(":guid", StringComparison.OrdinalIgnoreCase))
            {
                violations.Add(
                    $"{controller.Name}: class route must not contain ':guid' constraint"
                );
            }

            var actions = controller
                .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => !m.IsSpecialName && m.GetCustomAttribute<NonActionAttribute>() is null);

            foreach (var action in actions)
            {
                var isPublicCard =
                    controller == typeof(AcademyAthletesController)
                    && action.Name == nameof(AcademyAthletesController.GetAthleteCard);

                var allowsAnon = action
                    .GetCustomAttributes(inherit: true)
                    .Any(a => a is IAllowAnonymous);
                if (isPublicCard && !allowsAnon)
                {
                    violations.Add($"{controller.Name}.{action.Name}: expected [AllowAnonymous]");
                }
                else if (!isPublicCard && allowsAnon)
                {
                    violations.Add($"{controller.Name}.{action.Name}: unexpected [AllowAnonymous]");
                }

                if (isPublicCard)
                {
                    var cardRate = action.GetCustomAttribute<EnableRateLimitingAttribute>();
                    if (cardRate is null || cardRate.PolicyName != "public-discovery")
                    {
                        violations.Add(
                            $"{controller.Name}.{action.Name}: expected [EnableRateLimiting(\"public-discovery\")]"
                        );
                    }
                }

                var isExportAction =
                    (
                        controller == typeof(AcademyAnalyticsController)
                        && action.Name == nameof(AcademyAnalyticsController.ExportOperationalData)
                    )
                    || (
                        controller == typeof(AcademyFinanceController)
                        && action.Name == nameof(AcademyFinanceController.ExportFeesReceivablesCsv)
                    );

                if (isExportAction)
                {
                    var exportRate = action.GetCustomAttribute<EnableRateLimitingAttribute>();
                    if (exportRate is null || exportRate.PolicyName != "export-heavy")
                    {
                        violations.Add(
                            $"{controller.Name}.{action.Name}: expected [EnableRateLimiting(\"export-heavy\")]"
                        );
                    }
                }

                foreach (
                    var permAttr in action.GetCustomAttributes<PermissionRequiredAttribute>(
                        inherit: true
                    )
                )
                {
                    if (permissionCatalog.GetByCode(permAttr.Permission) is null)
                    {
                        violations.Add(
                            $"{controller.Name}.{action.Name}: permission '{permAttr.Permission}' missing from PermissionCatalogCache"
                        );
                    }
                }

                var routeTemplates = action
                    .GetCustomAttributes(inherit: true)
                    .OfType<Microsoft.AspNetCore.Mvc.Routing.IRouteTemplateProvider>()
                    .Select(p => p.Template ?? string.Empty);

                foreach (var tpl in routeTemplates)
                {
                    if (tpl.Contains(":guid", StringComparison.OrdinalIgnoreCase))
                    {
                        violations.Add(
                            $"{controller.Name}.{action.Name}: route '{tpl}' contains forbidden ':guid' constraint"
                        );
                    }
                }

                foreach (var param in action.GetParameters())
                {
                    if (ContainsRawGuidType(param.ParameterType))
                    {
                        var binder = param.GetCustomAttribute<ModelBinderAttribute>();
                        if (binder?.BinderType != typeof(EncryptedGuidModelBinder))
                        {
                            violations.Add(
                                $"{controller.Name}.{action.Name} param '{param.Name}' ({param.ParameterType.Name}) lacks [ModelBinder(typeof(EncryptedGuidModelBinder))]"
                            );
                        }
                    }
                }
            }
        }

        violations.Should().BeEmpty();
    }

    // ───────────────────────────────────────────────────────────────────────────
    // 2. Zero Raw Guids in HTTP Wire Types & Zero QrCodeToken / AthleteCard PII
    // ───────────────────────────────────────────────────────────────────────────

    [Fact]
    public void HttpWireDtosAndRequestContracts_ContainZeroRawGuids_AndZeroQrCodeTokenExposure()
    {
        var actionParamTypes = ManagedControllerTypes
            .SelectMany(c =>
                c.GetMethods(
                    BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly
                )
            )
            .Where(m => !m.IsSpecialName && m.GetCustomAttribute<NonActionAttribute>() is null)
            .SelectMany(m => m.GetParameters().Select(p => p.ParameterType));

        var mappingType = typeof(SportsController).Assembly.GetType(
            "API.Controllers.AcademyWireMapping",
            throwOnError: true
        )!;
        var wireMappingReturnTypes = mappingType
            .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .Select(m => m.ReturnType);

        var wireTypes = actionParamTypes
            .Concat(wireMappingReturnTypes)
            .Where(t =>
                t != typeof(CancellationToken)
                && t != typeof(Guid)
                && t != typeof(Guid?)
                && t != typeof(string)
                && !t.IsPrimitive
            )
            .Concat([
                typeof(SportResponse),
                typeof(DisciplineResponse),
                typeof(AcademyOverviewResponse),
                typeof(AthleteCardDto),
                typeof(AthleteCardSportDto),
                typeof(AthleteQrDto),
                typeof(TrialRubricDto),
                typeof(TrialRubricCriterionDto),
                typeof(AcademyPaymentAllocationDto),
                typeof(TrainingSessionScheduleWireRequest),
                typeof(BulkAttendanceWireRequest),
                typeof(AttendanceEntryWireRequest),
            ])
            .Distinct()
            .ToList();

        wireTypes.Should().NotBeEmpty();

        var guidViolations = new List<string>();
        var visited = new HashSet<Type>();

        foreach (var rootType in wireTypes)
        {
            InspectTypeGraphForRawGuids(rootType, rootType.Name, visited, guidViolations);
        }

        guidViolations.Should().BeEmpty();

        // QrCodeToken must never be present on regular athlete list/detail DTOs or wire responses
        foreach (
            var athleteType in new[]
            {
                typeof(AthleteDto),
                typeof(AthleteWireResponse),
                typeof(AthleteCardDto),
                typeof(AthleteQrDto),
            }
        )
        {
            var tokenProps = athleteType
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.Name.Contains("QrCodeToken", StringComparison.OrdinalIgnoreCase))
                .ToList();
            tokenProps
                .Should()
                .BeEmpty($"{athleteType.Name} must never expose internal QrCodeToken");
        }

        // Anonymous AthleteCardDto must expose neither AthleteId nor PII properties
        var forbiddenCardFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "AthleteId",
            "PhoneNumber",
            "Email",
            "NationalId",
            "GuardianName",
            "GuardianPhone",
            "GuardianRelationship",
            "EmergencyContactName",
            "EmergencyContactPhone",
            "MedicalNotes",
            "DateOfBirth",
            "ContactId",
            "AthleteProfileId",
        };
        var leakedCardProps = typeof(AthleteCardDto)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(p => p.Name)
            .Where(n => forbiddenCardFields.Contains(n))
            .ToList();
        leakedCardProps.Should().BeEmpty();
    }

    // ───────────────────────────────────────────────────────────────────────────
    // 3. IdEncryptionOptions Defaults, Tampered Ciphertext & Binder Fail-Closed
    // ───────────────────────────────────────────────────────────────────────────

    [Fact]
    public void IdEncryptionOptions_DefaultToFailClosed_AndCodecRejectsPlaintextAndTamperedTokens()
    {
        var defaults = new IdEncryptionOptions();
        defaults.AllowLegacyPlaintextStringFallback.Should().BeFalse();
        defaults.AllowPlaintextGuidRouteFallback.Should().BeFalse();

        var service = new IdEncryptionService(Options.Create(defaults));
        var codec = new ScripeSecureIdCodec(service);

        var id = Guid.NewGuid();
        var validToken = codec.Encrypt(id);
        codec.TryDecrypt(validToken).Should().Be(id);

        // Plaintext GUID, empty, malformed, and AES-GCM bit-flipped tokens must all fail closed
        var tampered = FlipTokenCharacter(validToken, validToken.Length - 4);
        foreach (
            var invalid in new[]
            {
                id.ToString(),
                id.ToString("N"),
                string.Empty,
                "   ",
                "undefined",
                "null",
                "not-base64!",
                tampered,
            }
        )
        {
            service.TryDecrypt(invalid).Should().BeNull();
            codec.TryDecrypt(invalid).Should().BeNull();
        }
    }

    [Fact]
    public async Task EncryptedGuidModelBinder_RejectsPlaintextAndTamperedTokens_WithoutGuidTryParseFallback()
    {
        var service = new IdEncryptionService(Options.Create(new IdEncryptionOptions()));
        var binder = new EncryptedGuidModelBinder(
            service,
            Options.Create(new IdEncryptionOptions())
        );
        var metadataProvider = new EmptyModelMetadataProvider();

        var targetGuid = Guid.NewGuid();
        var validToken = service.Encrypt(targetGuid);
        var tampered = FlipTokenCharacter(validToken, 12);

        // Valid encrypted token binds internal Guid
        var validCtx = CreateBinderContext(metadataProvider, typeof(Guid), "id", validToken);
        await binder.BindModelAsync(validCtx);
        validCtx.Result.IsModelSet.Should().BeTrue();
        ((Guid)validCtx.Result.Model!).Should().Be(targetGuid);

        // Plaintext GUID and tampered token record a ModelState error
        foreach (var invalid in new[] { targetGuid.ToString(), "malformed-id", tampered })
        {
            var invalidCtx = CreateBinderContext(metadataProvider, typeof(Guid), "id", invalid);
            await binder.BindModelAsync(invalidCtx);
            invalidCtx.Result.IsModelSet.Should().BeFalse();
            invalidCtx.ModelState.IsValid.Should().BeFalse();
            invalidCtx.ModelState["id"]!.Errors.Should().NotBeEmpty();

            var nullableCtx = CreateBinderContext(
                metadataProvider,
                typeof(Guid?),
                "branchId",
                invalid
            );
            await binder.BindModelAsync(nullableCtx);
            nullableCtx.Result.IsModelSet.Should().BeFalse();
            nullableCtx.ModelState.IsValid.Should().BeFalse();
        }
    }

    // ───────────────────────────────────────────────────────────────────────────
    // 4. Dual Unversioned Routes & Deprecated Endpoints Must Return 404
    // ───────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("/api/academy/overview")]
    [InlineData("/api/academy/sports")]
    [InlineData("/api/academy/setup/sports")]
    [InlineData("/api/sports")]
    public async Task UnversionedDualRoutes_AndDeprecatedContracts_Return404(string path)
    {
        await using var host = await AcademySecurityTestHost.StartAsync();
        using var req = host.CreateAuthorizedRequest(HttpMethod.Get, path);

        var resp = await host.Client.SendAsync(req);

        resp.StatusCode.Should().Be(HttpStatusCode.NotFound);
        host.DispatchedRequests.Should().BeEmpty();
    }

    [Fact]
    public async Task DeprecatedAnalyticsContractRoutes_Return404()
    {
        await using var host = await AcademySecurityTestHost.StartAsync();
        var deprecatedSegment = string.Concat("deferred-", "cod", "ex-contract");

        foreach (
            var path in new[]
            {
                $"/api/v1/academy/analytics/{deprecatedSegment}",
                $"/api/academy/analytics/{deprecatedSegment}",
            }
        )
        {
            using var req = host.CreateAuthorizedRequest(HttpMethod.Get, path);
            var resp = await host.Client.SendAsync(req);
            resp.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        host.DispatchedRequests.Should().BeEmpty();
    }

    // ───────────────────────────────────────────────────────────────────────────
    // 5. All Protected Controllers: Route & Query Encrypted IDs Fail Closed
    // ───────────────────────────────────────────────────────────────────────────

    public static TheoryData<
        string,
        string,
        Func<Guid, string>
    > ProtectedRouteAndQueryIdEndpoints() =>
        new()
        {
            { "GET", "SportsController.GetSportById", id => "/api/v1/sports/{ID}" },
            { "GET", "SportsController.GetDisciplines", id => "/api/v1/sports/{ID}/disciplines" },
            {
                "POST",
                "AcademySportsController.EnableSport",
                id => "/api/v1/academy/setup/sports/{ID}/enable"
            },
            {
                "POST",
                "AcademySportsController.DisableSport",
                id => "/api/v1/academy/setup/sports/{ID}/disable"
            },
            {
                "GET",
                "AcademyAthletesController.GetAthletes(branchId)",
                id => "/api/v1/academy/athletes?branchId={ID}"
            },
            {
                "GET",
                "AcademyAthletesController.GetAthletes(sportId)",
                id => "/api/v1/academy/athletes?sportId={ID}"
            },
            {
                "GET",
                "AcademyAthletesController.SearchGuardians",
                id => "/api/v1/academy/athletes/guardians?branchId={ID}"
            },
            {
                "GET",
                "AcademyAthletesController.GetAthleteQr",
                id => "/api/v1/academy/athletes/{ID}/qr"
            },
            {
                "POST",
                "AcademyAthletesController.RotateAthleteQr",
                id => "/api/v1/academy/athletes/{ID}/qr/rotate"
            },
            {
                "GET",
                "AcademyAthletesController.GetAthleteById",
                id => "/api/v1/academy/athletes/{ID}"
            },
            {
                "GET",
                "AcademyAnalyticsController.GetOperationalMetrics(branchId)",
                id => "/api/v1/academy/analytics/operational-metrics?branchId={ID}"
            },
            {
                "GET",
                "AcademyAnalyticsController.GetOperationalMetrics(programId)",
                id => "/api/v1/academy/analytics/operational-metrics?programId={ID}"
            },
            {
                "GET",
                "AcademyAnalyticsController.GetOperationalMetrics(seasonId)",
                id => "/api/v1/academy/analytics/operational-metrics?seasonId={ID}"
            },
            {
                "GET",
                "AcademyAnalyticsController.ExportOperationalData",
                id =>
                    "/api/v1/academy/analytics/operational-export?dataset=enrollments&branchId={ID}"
            },
            {
                "GET",
                "AcademyProgramsController.GetPrograms",
                id => "/api/v1/academy/programs?sportId={ID}"
            },
            {
                "GET",
                "AcademyProgramsController.GetProgramById",
                id => "/api/v1/academy/programs/{ID}"
            },
            {
                "POST",
                "AcademyProgramsController.PublishProgram",
                id => "/api/v1/academy/programs/{ID}/publish"
            },
            {
                "GET",
                "AcademyLocationsController.GetLocations",
                id => "/api/v1/academy/locations?branchId={ID}"
            },
            {
                "GET",
                "AcademyOfferingsController.GetOfferings(branchId)",
                id => "/api/v1/academy/offerings?branchId={ID}"
            },
            {
                "GET",
                "AcademyOfferingsController.GetOfferings(seasonId)",
                id => "/api/v1/academy/offerings?seasonId={ID}"
            },
            {
                "GET",
                "AcademyOfferingsController.GetOfferings(programId)",
                id => "/api/v1/academy/offerings?programId={ID}"
            },
            {
                "GET",
                "AcademyTrialsController.GetActiveRubric",
                id => "/api/v1/academy/trials/rubric?sportId={ID}"
            },
            {
                "GET",
                "AcademyTrialsController.GetTrials(offeringId)",
                id => "/api/v1/academy/trials?offeringId={ID}"
            },
            {
                "GET",
                "AcademyTrialsController.GetTrials(athleteId)",
                id => "/api/v1/academy/trials?athleteId={ID}"
            },
            {
                "GET",
                "AcademyTrialsController.GetTrials(branchId)",
                id => "/api/v1/academy/trials?branchId={ID}"
            },
            { "GET", "AcademyTrialsController.GetTrialById", id => "/api/v1/academy/trials/{ID}" },
            {
                "GET",
                "AcademyEnrollmentsController.GetEnrollments(offeringId)",
                id => "/api/v1/academy/enrollments?offeringId={ID}"
            },
            {
                "GET",
                "AcademyEnrollmentsController.GetEnrollments(athleteId)",
                id => "/api/v1/academy/enrollments?athleteId={ID}"
            },
            {
                "GET",
                "AcademyEnrollmentsController.GetEnrollments(branchId)",
                id => "/api/v1/academy/enrollments?branchId={ID}"
            },
            {
                "GET",
                "AcademyEnrollmentsController.GetEnrollmentById",
                id => "/api/v1/academy/enrollments/{ID}"
            },
            {
                "POST",
                "AcademyEnrollmentsController.WithdrawEnrollment",
                id => "/api/v1/academy/enrollments/{ID}/withdraw"
            },
            {
                "GET",
                "AcademyFinanceController.GetFeesReceivables(branchId)",
                id => "/api/v1/academy/finance/fees-receivables?branchId={ID}"
            },
            {
                "GET",
                "AcademyFinanceController.GetFeesReceivables(payerContactId)",
                id => "/api/v1/academy/finance/fees-receivables?payerContactId={ID}"
            },
            {
                "GET",
                "AcademyGroupsController.GetGroups(offeringId)",
                id => "/api/v1/academy/groups?offeringId={ID}"
            },
            { "GET", "AcademyGroupsController.GetGroupById", id => "/api/v1/academy/groups/{ID}" },
            {
                "DELETE",
                "AcademyGroupsController.ArchiveGroup",
                id => "/api/v1/academy/groups/{ID}"
            },
            {
                "GET",
                "AcademyGroupsController.GetGroupRoster",
                id => "/api/v1/academy/groups/{ID}/roster"
            },
            {
                "GET",
                "AcademyGroupsController.GetAvailableCoaches(sportId)",
                id => "/api/v1/academy/groups/available-coaches?sportId={ID}"
            },
            {
                "GET",
                "AcademyGroupsController.GetAvailableCoaches(branchId)",
                id => "/api/v1/academy/groups/available-coaches?branchId={ID}"
            },
            {
                "DELETE",
                "AcademyGroupsController.RemoveMember",
                id => "/api/v1/academy/groups/{ID}/memberships/{ID}"
            },
            {
                "DELETE",
                "AcademyGroupsController.RemoveCoach",
                id => "/api/v1/academy/groups/{ID}/coaches/{ID}"
            },
            {
                "GET",
                "AcademySessionsController.List(BranchId)",
                id => "/api/v1/academy/sessions?BranchId={ID}"
            },
            {
                "GET",
                "AcademySessionsController.List(GroupId)",
                id => "/api/v1/academy/sessions?GroupId={ID}"
            },
            {
                "GET",
                "AcademySessionsController.List(CoachStaffMemberId)",
                id => "/api/v1/academy/sessions?CoachStaffMemberId={ID}"
            },
            { "GET", "AcademySessionsController.Get", id => "/api/v1/academy/sessions/{ID}" },
            {
                "GET",
                "AcademySessionsController.GetGroupContext",
                id => "/api/v1/academy/sessions/groups/{ID}/context"
            },
            {
                "GET",
                "AcademyAttendanceController.List(BranchId)",
                id => "/api/v1/academy/attendance?BranchId={ID}"
            },
            { "GET", "AcademyAttendanceController.Get", id => "/api/v1/academy/attendance/{ID}" },
            {
                "GET",
                "AcademyAttendanceController.History",
                id => "/api/v1/academy/attendance/{ID}/athletes/{ID}/history"
            },
        };

    [Theory]
    [MemberData(nameof(ProtectedRouteAndQueryIdEndpoints))]
    public async Task AllProtectedRouteAndQueryEndpoints_RejectPlaintextMalformedAndTamperedIds_BeforeDispatch(
        string httpMethod,
        string scenario,
        Func<Guid, string> templateFactory
    )
    {
        await using var host = await AcademySecurityTestHost.StartAsync();
        var internalId = Guid.NewGuid();
        var validToken = host.EncryptId(internalId);
        var tamperedToken = FlipTokenCharacter(validToken, 18);
        var template = templateFactory(internalId);

        // 1. Valid encrypted token must pass model binding/filter validation and dispatch once
        var validPath = template.Replace(
            "{ID}",
            Uri.EscapeDataString(validToken),
            StringComparison.Ordinal
        );
        using (var validReq = host.CreateAuthorizedRequest(new HttpMethod(httpMethod), validPath))
        {
            var validResp = await host.Client.SendAsync(validReq);
            validResp
                .IsSuccessStatusCode.Should()
                .BeTrue(
                    $"{scenario} with valid token should succeed (got {(int)validResp.StatusCode})"
                );
            host.DispatchedRequests.Count.Should()
                .Be(1, $"{scenario} must dispatch valid encrypted ID once");
        }

        // 2. Plaintext GUID, malformed text, and bit-flipped tampered token must ALL fail closed with 0 dispatches
        foreach (
            var badToken in new[]
            {
                internalId.ToString(),
                "invalid-token-xyz",
                "undefined",
                tamperedToken,
            }
        )
        {
            host.ClearDispatched();
            var badPath = template.Replace(
                "{ID}",
                Uri.EscapeDataString(badToken),
                StringComparison.Ordinal
            );
            using var badReq = host.CreateAuthorizedRequest(new HttpMethod(httpMethod), badPath);

            var badResp = await host.Client.SendAsync(badReq);
            var badBody = await badResp.Content.ReadAsStringAsync();

            ((int)badResp.StatusCode).Should().BeOneOf(400, 422);
            host.DispatchedRequests.Should()
                .BeEmpty($"{scenario} must never reach Mediator with invalid ID '{badToken}'");
            badBody
                .Contains(internalId.ToString(), StringComparison.OrdinalIgnoreCase)
                .Should()
                .BeFalse();
        }
    }

    [Theory]
    [InlineData("GET", "/api/v1/sports/%20")]
    [InlineData("GET", "/api/v1/sports/%20/disciplines")]
    [InlineData("POST", "/api/v1/academy/setup/sports/%20/enable")]
    [InlineData("POST", "/api/v1/academy/setup/sports/%20/disable")]
    public async Task SportsControllers_WhitespaceRouteId_FailsClosedWith400InvalidEncryptedGuid(
        string method,
        string path
    )
    {
        await using var host = await AcademySecurityTestHost.StartAsync();
        using var req = host.CreateAuthorizedRequest(new HttpMethod(method), path);

        var resp = await host.Client.SendAsync(req);
        var body = await resp.Content.ReadAsStringAsync();

        resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        body.Should().Contain("Invalid encrypted Guid ID.");
        host.DispatchedRequests.Should().BeEmpty();
    }

    // ───────────────────────────────────────────────────────────────────────────
    // 6. Nested JSON Body IDs & Enum Validation Fail Closed (422 ENTITY_INVALID_ID)
    // ───────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task NestedJsonBodyAndCollectionIds_RejectPlaintextAndTamperedTokens_With422AndZeroDispatch()
    {
        await using var host = await AcademySecurityTestHost.StartAsync();
        var validId = host.EncryptId(Guid.NewGuid());
        var plaintextId = Guid.NewGuid().ToString();
        var tamperedId = FlipTokenCharacter(validId, 16);

        var cases = new (HttpMethod Method, string Path, object Payload, string Label)[]
        {
            (
                HttpMethod.Post,
                $"/api/v1/academy/attendance/{validId}/bulk",
                new
                {
                    expectedSessionVersion = "v1",
                    entries = new[]
                    {
                        new
                        {
                            athleteId = plaintextId,
                            status = "Present",
                            reason = (string?)null,
                        },
                    },
                },
                "BulkAttendance.Entries[].AthleteId(plaintext)"
            ),
            (
                HttpMethod.Post,
                "/api/v1/academy/sessions",
                new
                {
                    groupId = tamperedId,
                    startUtc = DateTime.UtcNow.AddDays(1),
                    endUtc = DateTime.UtcNow.AddDays(1).AddHours(1),
                    timeZoneId = "Africa/Cairo",
                    locationMode = "InternalVenue",
                    coachStaffMemberIds = new[] { validId },
                },
                "CreateSession.GroupId(tampered)"
            ),
            (
                HttpMethod.Post,
                "/api/v1/academy/sessions",
                new
                {
                    groupId = validId,
                    startUtc = DateTime.UtcNow.AddDays(1),
                    endUtc = DateTime.UtcNow.AddDays(1).AddHours(1),
                    timeZoneId = "Africa/Cairo",
                    locationMode = "InternalVenue",
                    coachStaffMemberIds = new[] { plaintextId },
                },
                "CreateSession.CoachStaffMemberIds[0](plaintext)"
            ),
            (
                HttpMethod.Post,
                "/api/v1/academy/trials",
                new
                {
                    athleteId = validId,
                    offeringId = tamperedId,
                    scheduledDate = "2026-12-01",
                    scheduledTime = "16:00",
                    evaluatingCoachId = validId,
                },
                "RequestTrial.OfferingId(tampered)"
            ),
            (
                HttpMethod.Post,
                $"/api/v1/academy/groups/{validId}/memberships",
                new { enrollmentId = plaintextId },
                "AssignMember.EnrollmentId(plaintext)"
            ),
            (
                HttpMethod.Post,
                "/api/v1/academy/programs",
                new
                {
                    sportId = validId,
                    disciplineId = tamperedId,
                    code = "FTB-2",
                    nameEn = "Football 2",
                    nameAr = "كرة 2",
                    level = "Beginner",
                    genderCriteria = "Mixed",
                    minAge = 6,
                    maxAge = 18,
                },
                "CreateProgram.DisciplineId(tampered)"
            ),
            (
                HttpMethod.Post,
                "/api/v1/academy/enrollments",
                new
                {
                    athleteId = validId,
                    offeringId = validId,
                    payerContactId = plaintextId,
                },
                "CreateEnrollment.PayerContactId(plaintext)"
            ),
            (
                HttpMethod.Post,
                $"/api/v1/academy/enrollments/{validId}/finance-handoff",
                new { payerContactId = tamperedId, notes = "handoff" },
                "HandoffToFinance.PayerContactId(tampered)"
            ),
            (
                HttpMethod.Post,
                "/api/v1/academy/athletes/child",
                new
                {
                    firstNameEn = "Ali",
                    lastNameEn = "Hassan",
                    firstNameAr = "علي",
                    lastNameAr = "حسن",
                    dateOfBirth = "2015-05-05",
                    gender = "Male",
                    guardianName = "Omar",
                    guardianPhone = "+201000000001",
                    guardianRelationship = "Father",
                    guardianConsentSigned = true,
                    medicalClearanceSigned = true,
                    primaryBranchId = validId,
                    initialSportId = plaintextId,
                    initialSkillLevel = "Beginner",
                },
                "RegisterChildAthlete.InitialSportId(plaintext)"
            ),
            (
                HttpMethod.Post,
                "/api/v1/academy/athletes/adult",
                new
                {
                    firstNameEn = "Mona",
                    lastNameEn = "Sayed",
                    firstNameAr = "منى",
                    lastNameAr = "سيد",
                    dateOfBirth = "1998-01-01",
                    gender = "Female",
                    phoneNumber = "+201000000002",
                    medicalClearanceSigned = true,
                    primaryBranchId = validId,
                    initialSportId = validId,
                    initialDisciplineId = tamperedId,
                },
                "RegisterAdultAthlete.InitialDisciplineId(tampered)"
            ),
            (
                HttpMethod.Post,
                "/api/v1/academy/athletes/sibling",
                new
                {
                    guardianContactId = tamperedId,
                    firstNameEn = "Sara",
                    lastNameEn = "Hassan",
                    firstNameAr = "سارة",
                    lastNameAr = "حسن",
                    dateOfBirth = "2016-01-01",
                    gender = "Female",
                    guardianName = "Omar",
                    guardianPhone = "+201000000001",
                    guardianRelationship = "Father",
                    guardianConsentSigned = true,
                    medicalClearanceSigned = true,
                },
                "LinkSiblingAthlete.GuardianContactId(tampered)"
            ),
            (
                HttpMethod.Post,
                "/api/v1/academy/programs",
                new
                {
                    sportId = tamperedId,
                    code = "FTB-1",
                    nameEn = "Football",
                    nameAr = "كرة",
                    level = "Beginner",
                    genderCriteria = "Mixed",
                    minAge = 6,
                    maxAge = 18,
                },
                "CreateProgram.SportId(tampered)"
            ),
            (
                HttpMethod.Post,
                "/api/v1/academy/locations",
                new
                {
                    branchId = plaintextId,
                    nameEn = "Field 1",
                    nameAr = "ملعب 1",
                },
                "CreateLocation.BranchId(plaintext)"
            ),
            (
                HttpMethod.Post,
                "/api/v1/academy/offerings",
                new
                {
                    programId = validId,
                    branchId = tamperedId,
                    seasonId = validId,
                    nameEn = "Fall",
                    nameAr = "خريف",
                    startDate = "2026-10-01",
                    endDate = "2027-01-01",
                    maxCapacity = 20,
                    minCapacity = 5,
                },
                "CreateOffering.BranchId(tampered)"
            ),
            (
                HttpMethod.Post,
                "/api/v1/academy/groups",
                new
                {
                    offeringId = plaintextId,
                    nameEn = "Group A",
                    nameAr = "مجموعة أ",
                    minCapacity = 5,
                    maxCapacity = 15,
                },
                "CreateGroup.OfferingId(plaintext)"
            ),
            (
                HttpMethod.Post,
                $"/api/v1/academy/groups/{validId}/memberships/{validId}/transfer",
                new { targetGroupId = tamperedId, reason = "level change" },
                "TransferMember.TargetGroupId(tampered)"
            ),
            (
                HttpMethod.Post,
                $"/api/v1/academy/groups/{validId}/coaches",
                new { staffMemberId = plaintextId, role = "HeadCoach" },
                "AssignCoach.StaffMemberId(plaintext)"
            ),
        };

        foreach (var (method, path, payload, label) in cases)
        {
            host.ClearDispatched();
            using var req = host.CreateAuthorizedJsonRequest(method, path, payload);

            var resp = await host.Client.SendAsync(req);
            var json = await resp.Content.ReadAsStringAsync();

            if (resp.StatusCode != HttpStatusCode.UnprocessableEntity)
            {
                Assert.Fail($"{label} expected 422, got {(int)resp.StatusCode}: {json}");
            }
            json.Contains(ErrorCodes.InvalidId, StringComparison.Ordinal)
                .Should()
                .BeTrue($"{label} must report ENTITY_INVALID_ID");
            host.DispatchedRequests.Should().BeEmpty($"{label} must never reach Mediator");
        }

        // AcademySeasonsController.UpdateSeason rejects invalid status with 422 INVALID_STATUS
        host.ClearDispatched();
        using var invalidStatusReq = host.CreateAuthorizedJsonRequest(
            HttpMethod.Put,
            $"/api/v1/academy/seasons/{validId}",
            new
            {
                nameEn = "S1",
                nameAr = "م1",
                startDate = "2026-09-01",
                endDate = "2027-06-01",
                status = "BogusStatus",
            }
        );
        var invalidStatusResp = await host.Client.SendAsync(invalidStatusReq);
        invalidStatusResp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await invalidStatusResp.Content.ReadAsStringAsync()).Should().Contain("INVALID_STATUS");
        host.DispatchedRequests.Should().BeEmpty();
    }

    // ───────────────────────────────────────────────────────────────────────────
    // 7. Nested Wire Response Encryption (RubricBreakdownJson, Allocations, Metrics)
    // ───────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task WireResponses_EncryptNestedRubricSportId_PaymentAllocations_OverviewTenant_Metrics_AndClampPageSize()
    {
        await using var host = await AcademySecurityTestHost.StartAsync();

        var trialId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var sportId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        var enrollmentId = Guid.NewGuid();
        var programId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var payerContactId = Guid.NewGuid();
        var seasonId = Guid.NewGuid();
        var groupId = Guid.NewGuid();

        host.CustomHandler = req =>
            req switch
            {
                GetTrialByIdQuery => Result.Success(
                    new TrialDto(
                        Id: trialId,
                        AthleteId: athleteId,
                        AthleteNameEn: "Karim Adel",
                        AthleteNameAr: "كريم عادل",
                        OfferingId: offeringId,
                        OfferingNameEn: "Football U12",
                        OfferingNameAr: "كرة القدم تحت 12",
                        ScheduledDate: new DateOnly(2026, 12, 1),
                        ScheduledTime: "17:00",
                        Status: "Completed",
                        EvaluatingCoachId: null,
                        TechnicalRecommendation: "Accept",
                        RecommendedLevel: "Intermediate",
                        TechnicalScore: 88,
                        TechnicalNotes: "Strong ball control",
                        EvaluatedAt: DateTimeOffset.UtcNow,
                        UserDecisionNotes: null,
                        DecidedBy: null,
                        DecidedAt: null,
                        OverallScore: 88.5m,
                        RubricBreakdownJson: JsonSerializer.Serialize(
                            new
                            {
                                sportId = sportId.ToString(),
                                sportCode = "FTB",
                                overallScore = 88.5m,
                                criteria = new[] { new { key = "passing", score = 90 } },
                            }
                        ),
                        SportId: sportId,
                        SportCode: "FTB"
                    )
                ),
                GetAcademyFeesReceivablesQuery => Result.Success(
                    new AcademyFeesReceivablesResponse(
                        Items:
                        [
                            new AcademyFeeReceivableItemDto(
                                EnrollmentId: enrollmentId,
                                AthleteId: athleteId,
                                AthleteNameEn: "Karim Adel",
                                AthleteNameAr: "كريم عادل",
                                OfferingId: offeringId,
                                OfferingNameEn: "Football U12",
                                OfferingNameAr: "كرة القدم تحت 12",
                                ProgramId: programId,
                                ProgramNameEn: "Elite Youth",
                                BranchId: branchId,
                                EnrollmentDate: new DateOnly(2026, 10, 1),
                                EnrollmentStatus: "Active",
                                BillingStatus: "PartiallyPaid",
                                QuoteAmount: 1200m,
                                PriceCurrency: "EGP",
                                FinanceInvoiceReference: "INV-2026-009",
                                FinanceInvoiceStatus: "Issued",
                                TotalInvoicedAmount: 1200m,
                                PaidAmount: 600m,
                                OutstandingAmount: 600m,
                                IssuedAtUtc: DateTime.UtcNow.AddDays(-5),
                                DueAtUtc: DateTime.UtcNow.AddDays(10),
                                IsOverdue: false,
                                DaysOverdue: 0,
                                PayerContactId: payerContactId,
                                Notes: "First installment",
                                Allocations:
                                [
                                    new FinancePaymentAllocationSummaryDto(
                                        PaymentId: paymentId,
                                        PaymentNumber: "PAY-001",
                                        Amount: 600m,
                                        CurrencyCode: "EGP",
                                        AllocatedAtUtc: DateTime.UtcNow.AddDays(-3),
                                        ReceiptNumber: "RCPT-001"
                                    ),
                                ],
                                ProgramNameAr: "تأهيل النخبة"
                            ),
                        ],
                        Summaries: [],
                        TotalCount: 1,
                        Page: 1,
                        PageSize: 100,
                        AsOfUtc: DateTime.UtcNow,
                        BlockedCapabilities: []
                    )
                ),
                GetAcademyOperationalMetricsQuery => Result.Success(
                    new AcademyOperationalMetricsResponse(
                        TotalRegisteredAthletes: 10,
                        UniqueAthletesWithEnrollments: 8,
                        TotalEnrollmentsCount: 9,
                        ActiveEnrollmentsCount: 8,
                        TotalUniqueAthletes: 8,
                        MultiSportAthletesCount: 2,
                        EnrollmentsByStatus: new Dictionary<string, int> { ["Active"] = 8 },
                        EnrollmentsBySport:
                        [
                            new SportEnrollmentMetricDto(sportId, "Football", "كرة القدم", 8, 8),
                        ],
                        EnrollmentsByProgram:
                        [
                            new ProgramEnrollmentMetricDto(
                                programId,
                                "Elite Youth",
                                "تأهيل النخبة",
                                8
                            ),
                        ],
                        EnrollmentsByBranch: [new BranchEnrollmentMetricDto(branchId, 8, 8)],
                        EnrollmentsBySeason:
                        [
                            new SeasonEnrollmentMetricDto(seasonId, "2026/27", "٢٠٢٦/٢٧", 8),
                        ],
                        GroupCapacityUtilization: new GroupUtilizationMetricDto(
                            1,
                            20,
                            8,
                            40m,
                            [
                                new GroupDetailMetricDto(
                                    groupId,
                                    "Group A",
                                    "مجموعة أ",
                                    offeringId,
                                    "Football U12",
                                    branchId,
                                    5,
                                    20,
                                    8,
                                    40m,
                                    "Active",
                                    "كرة القدم تحت 12"
                                ),
                            ]
                        ),
                        TrialFunnel: new TrialFunnelMetricDto(5, 1, 1, 1, 2, 0, 66.7m),
                        FinancialReceivables: new FinancialReceivablesSnapshotDto(
                            [],
                            DateTime.UtcNow
                        ),
                        Metadata: new MetricFreshnessMetadataDto(
                            DateTime.UtcNow,
                            null,
                            null,
                            host.TenantId,
                            [branchId],
                            new Dictionary<string, string>()
                        ),
                        SessionMetrics: new SessionAttendanceMetricsDto(
                            92.5m,
                            12m,
                            80m,
                            10,
                            8,
                            80,
                            74,
                            "Computed",
                            ["attendanceRatePercent"]
                        )
                    )
                ),
                GetAcademyOverviewQuery => Result.Success(
                    new AcademyOverviewResponse(
                        IsEnabled: true,
                        TenantId: host.EncryptId(host.TenantId),
                        MaxAthletes: 500,
                        MaxPrograms: 25,
                        MaxTrainingGroups: 50,
                        ActiveProgramsCount: 4,
                        ActiveOfferingsCount: 6,
                        ActiveEnrollmentsCount: 30,
                        PendingTrialsCount: 5,
                        ConfiguredFeatures: ["Academy.Enabled"],
                        StatusMessage: "Active",
                        SetupStatus: "Ready",
                        IsConfigured: true,
                        ActiveEnrolledAthletesCount: 30
                    )
                ),
                GetAthletesQuery q => Result.Success(
                    (IReadOnlyList<AthleteDto>)
                        [
                            new AthleteDto(
                                Id: athleteId,
                                ContactId: payerContactId,
                                AthleteProfileId: groupId,
                                GuardianContactId: null,
                                PrimaryBranchId: branchId,
                                MembershipNumber: $"PS:{q.PageSize}",
                                PhoneNumber: "+201000000099",
                                FirstNameEn: "Karim",
                                LastNameEn: "Adel",
                                FirstNameAr: "كريم",
                                LastNameAr: "عادل",
                                DateOfBirth: new DateOnly(2012, 4, 15),
                                Gender: "Male",
                                IsMinor: true,
                                NationalId: "29901010101010",
                                GuardianName: "Adel",
                                GuardianPhone: "+201000000088",
                                GuardianRelationship: "Father",
                                EmergencyContactName: "Adel",
                                EmergencyContactPhone: "+201000000088",
                                MedicalClearanceSigned: true,
                                MedicalNotes: null,
                                GuardianConsentSigned: true,
                                IntakeDate: new DateOnly(2026, 9, 1),
                                Status: "Active",
                                Participations: []
                            ),
                        ]
                ),
                _ => null,
            };

        // 1. Trial response encrypts inner RubricBreakdownJson.sportId
        using (
            var trialReq = host.CreateAuthorizedRequest(
                HttpMethod.Get,
                $"/api/v1/academy/trials/{host.EncryptId(trialId)}"
            )
        )
        {
            var trialResp = await host.Client.SendAsync(trialReq);
            trialResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await trialResp.Content.ReadAsStringAsync();

            foreach (var rawGuid in new[] { trialId, athleteId, offeringId, sportId })
            {
                body.Contains(rawGuid.ToString(), StringComparison.OrdinalIgnoreCase)
                    .Should()
                    .BeFalse();
            }

            using var doc = JsonDocument.Parse(body);
            var rubricJson = doc.RootElement.GetProperty("rubricBreakdownJson").GetString()!;
            using var rubricDoc = JsonDocument.Parse(rubricJson);
            rubricDoc
                .RootElement.GetProperty("sportId")
                .GetString()
                .Should()
                .Be(host.EncryptId(sportId));
        }

        // 2. Fees receivables response encrypts Allocations[].PaymentId + clamps pageSize=999 -> 100
        using (
            var financeReq = host.CreateAuthorizedRequest(
                HttpMethod.Get,
                "/api/v1/academy/finance/fees-receivables?pageSize=999"
            )
        )
        {
            var financeResp = await host.Client.SendAsync(financeReq);
            financeResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await financeResp.Content.ReadAsStringAsync();

            foreach (
                var rawGuid in new[]
                {
                    enrollmentId,
                    athleteId,
                    offeringId,
                    programId,
                    branchId,
                    payerContactId,
                    paymentId,
                }
            )
            {
                body.Contains(rawGuid.ToString(), StringComparison.OrdinalIgnoreCase)
                    .Should()
                    .BeFalse();
            }

            using var doc = JsonDocument.Parse(body);
            var firstItem = doc.RootElement.GetProperty("items")[0];
            firstItem
                .GetProperty("allocations")[0]
                .GetProperty("paymentId")
                .GetString()
                .Should()
                .Be(host.EncryptId(paymentId));
            var sentFinanceQuery = host
                .DispatchedRequests.OfType<GetAcademyFeesReceivablesQuery>()
                .Last();
            sentFinanceQuery.PageSize.Should().Be(100);
        }

        // 3. Operational metrics response encrypts Metadata.TenantId, ScopedBranchIds & all metric IDs
        using (
            var metricsReq = host.CreateAuthorizedRequest(
                HttpMethod.Get,
                "/api/v1/academy/analytics/operational-metrics"
            )
        )
        {
            var metricsResp = await host.Client.SendAsync(metricsReq);
            metricsResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await metricsResp.Content.ReadAsStringAsync();

            foreach (
                var rawGuid in new[]
                {
                    host.TenantId,
                    sportId,
                    programId,
                    branchId,
                    seasonId,
                    groupId,
                    offeringId,
                }
            )
            {
                body.Contains(rawGuid.ToString(), StringComparison.OrdinalIgnoreCase)
                    .Should()
                    .BeFalse();
            }

            using var doc = JsonDocument.Parse(body);
            doc.RootElement.GetProperty("metadata")
                .GetProperty("tenantId")
                .GetString()
                .Should()
                .Be(host.EncryptId(host.TenantId));
            doc.RootElement.GetProperty("metadata")
                .GetProperty("scopedBranchIds")[0]
                .GetString()
                .Should()
                .Be(host.EncryptId(branchId));
        }

        // 4. Overview exposes encrypted TenantId (never raw TenantId)
        using (
            var overviewReq = host.CreateAuthorizedRequest(
                HttpMethod.Get,
                "/api/v1/academy/overview"
            )
        )
        {
            var overviewResp = await host.Client.SendAsync(overviewReq);
            overviewResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await overviewResp.Content.ReadAsStringAsync();
            body.Contains(host.TenantId.ToString(), StringComparison.OrdinalIgnoreCase)
                .Should()
                .BeFalse();
            body.Should().Contain(host.EncryptId(host.TenantId));
        }

        // 5. Athletes list clamps pageSize=999 -> 100 and never serializes qrCodeToken
        using (
            var athletesReq = host.CreateAuthorizedRequest(
                HttpMethod.Get,
                "/api/v1/academy/athletes?pageSize=999"
            )
        )
        {
            var athletesResp = await host.Client.SendAsync(athletesReq);
            athletesResp.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await athletesResp.Content.ReadAsStringAsync();
            body.Contains("qrCodeToken", StringComparison.OrdinalIgnoreCase).Should().BeFalse();
            body.Contains(athleteId.ToString(), StringComparison.OrdinalIgnoreCase)
                .Should()
                .BeFalse();
            var sentAthletesQuery = host.DispatchedRequests.OfType<GetAthletesQuery>().Last();
            sentAthletesQuery.PageSize.Should().Be(100);
        }
    }

    // ───────────────────────────────────────────────────────────────────────────
    // 8. SportsController PBAC & Independence from Academy.Enabled
    // ───────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task SportsController_EnforcesSportsCorePbac_AndWorksWhenAcademyFeatureIsDisabled()
    {
        await using var host = await AcademySecurityTestHost.StartAsync();
        var sportId = Guid.NewGuid();
        var encryptedSportId = host.EncryptId(sportId);

        // Unauthenticated -> 401
        var unauthResp = await host.Client.GetAsync("/api/v1/sports");
        var unauthBody = await unauthResp.Content.ReadAsStringAsync();
        if (unauthResp.StatusCode != HttpStatusCode.Unauthorized)
        {
            Assert.Fail(
                $"Expected 401, got {(int)unauthResp.StatusCode} ({unauthResp.StatusCode}): {unauthBody}"
            );
        }

        // Authenticated customer account -> 403
        using (
            var nonUserReq = host.CreateAuthorizedRequest(
                HttpMethod.Get,
                "/api/v1/sports",
                isOperationalUser: false
            )
        )
        {
            (await host.Client.SendAsync(nonUserReq))
                .StatusCode.Should()
                .Be(HttpStatusCode.Forbidden);
        }

        // User missing sports-core.sports.view -> 403
        host.Permissions.Remove("sports-core.sports.view");
        using (var noPermReq = host.CreateAuthorizedRequest(HttpMethod.Get, "/api/v1/sports"))
        {
            (await host.Client.SendAsync(noPermReq))
                .StatusCode.Should()
                .Be(HttpStatusCode.Forbidden);
        }

        // User WITH sports-core.sports.view, Academy.Enabled = FALSE, SportsCore.Enabled = TRUE -> 200 OK
        host.Permissions.Add("sports-core.sports.view");
        host.EnabledFeatures.Remove("Academy.Enabled");
        host.EnabledFeatures.Add("SportsCore.Enabled");

        using (
            var allowedReq = host.CreateAuthorizedRequest(
                HttpMethod.Get,
                $"/api/v1/sports/{encryptedSportId}/disciplines"
            )
        )
        {
            var resp = await host.Client.SendAsync(allowedReq);
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // SportsCore.Enabled = FALSE -> 403 Forbidden (permission requires SportsCore.Enabled)
        host.EnabledFeatures.Remove("SportsCore.Enabled");
        using (
            var featureBlockedReq = host.CreateAuthorizedRequest(HttpMethod.Get, "/api/v1/sports")
        )
        {
            (await host.Client.SendAsync(featureBlockedReq))
                .StatusCode.Should()
                .Be(HttpStatusCode.Forbidden);
        }
    }

    // ───────────────────────────────────────────────────────────────────────────
    // 9. AcademyUatController Dev/Testing Guard, PBAC, Redaction & DbContext Isolation
    // ───────────────────────────────────────────────────────────────────────────

    [Fact]
    public void AcademyUatController_MustNeverInjectCrossModuleDbContext_OrIgnoreQueryFilters()
    {
        var ctorParams = typeof(AcademyUatController)
            .GetConstructors()
            .SelectMany(c => c.GetParameters())
            .Select(p => p.ParameterType)
            .ToList();

        var fieldTypes = typeof(AcademyUatController)
            .GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .Select(f => f.FieldType)
            .ToList();

        var dbContextInjections = ctorParams
            .Concat(fieldTypes)
            .Where(t =>
                typeof(DbContext).IsAssignableFrom(t)
                || t.Name.Contains("DbContext", StringComparison.Ordinal)
            )
            .ToList();

        dbContextInjections
            .Should()
            .BeEmpty(
                "AcademyUatController must never bypass module boundaries via direct DbContext references"
            );
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("UAT")]
    public async Task AcademyUatController_Returns404OutsideDevelopmentAndTesting_EvenForSystemProtectedUser(
        string environmentName
    )
    {
        await using var host = await AcademySecurityTestHost.StartAsync(
            environmentName: environmentName
        );
        host.IsSystemProtectedUser = true;
        host.Permissions.Add("system.security.manage");

        foreach (
            var path in new[]
            {
                "/api/v1/academy/users/uat/status",
                "/api/v1/academy/users/uat/diagnostics",
            }
        )
        {
            using var req = host.CreateAuthorizedRequest(
                HttpMethod.Get,
                path,
                isOperationalUser: true,
                includeTenantClaim: false
            );
            var resp = await host.Client.SendAsync(req);
            var body = await resp.Content.ReadAsStringAsync();
            if (resp.StatusCode != HttpStatusCode.NotFound)
            {
                Assert.Fail(
                    $"{path} expected 404 in {environmentName}, got {(int)resp.StatusCode}: {body}"
                );
            }
        }
    }

    [Fact]
    public async Task AcademyUatController_InTestingEnv_EnforcesSystemSecurityManagePbac_AndRedactsSensitivePayloads()
    {
        await using var host = await AcademySecurityTestHost.StartAsync(environmentName: "Testing");

        // Unauthenticated -> 401
        (await host.Client.GetAsync("/api/v1/academy/users/uat/status"))
            .StatusCode.Should()
            .Be(HttpStatusCode.Unauthorized);

        // User missing system.security.manage -> 403
        host.Permissions.Remove("system.security.manage");
        using (
            var noPermReq = host.CreateAuthorizedRequest(
                HttpMethod.Get,
                "/api/v1/academy/users/uat/diagnostics",
                isOperationalUser: true,
                includeTenantClaim: false
            )
        )
        {
            (await host.Client.SendAsync(noPermReq))
                .StatusCode.Should()
                .Be(HttpStatusCode.Forbidden);
        }

        // Tenant-scoped user (tenantId claim present) is rejected with 403 even if permission cached
        host.Permissions.Add("system.security.manage");
        using (
            var tenantUserReq = host.CreateAuthorizedRequest(
                HttpMethod.Get,
                "/api/v1/academy/users/uat/status",
                isOperationalUser: true,
                includeTenantClaim: true
            )
        )
        {
            (await host.Client.SendAsync(tenantUserReq))
                .StatusCode.Should()
                .Be(HttpStatusCode.Forbidden);
        }

        // Platform user WITH system.security.manage in Testing -> 200 OK, redacted payload
        foreach (
            var path in new[]
            {
                "/api/v1/academy/users/uat/status",
                "/api/v1/academy/users/uat/diagnostics",
            }
        )
        {
            using var okReq = host.CreateAuthorizedRequest(
                HttpMethod.Get,
                path,
                isOperationalUser: true,
                includeTenantClaim: false
            );
            var resp = await host.Client.SendAsync(okReq);
            var json = await resp.Content.ReadAsStringAsync();
            if (resp.StatusCode != HttpStatusCode.OK)
            {
                Assert.Fail($"{path} expected 200 in Testing, got {(int)resp.StatusCode}: {json}");
            }

            json.Contains(host.TenantId.ToString(), StringComparison.OrdinalIgnoreCase)
                .Should()
                .BeFalse();
            json.Contains(host.UserId.ToString(), StringComparison.OrdinalIgnoreCase)
                .Should()
                .BeFalse();
            json.Contains("cachedPermissions", StringComparison.OrdinalIgnoreCase)
                .Should()
                .BeFalse();
            json.Should().NotContain("@");
        }
    }

    // ───────────────────────────────────────────────────────────────────────────
    // 10. QR Rotation Replay Conflict (409) & Anonymous Public Card Rate Limit (429)
    // ───────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task RotateAthleteQr_ImplementsIContainsSecretsInResponse_AndRejectsIdempotencyReplayWith409()
    {
        typeof(RotateAthleteQrCommand).IsAssignableTo(typeof(IIdempotentCommand)).Should().BeTrue();
        typeof(RotateAthleteQrCommand)
            .IsAssignableTo(typeof(IContainsSecretsInResponse))
            .Should()
            .BeTrue();

        var sampleCmd = new RotateAthleteQrCommand(Guid.NewGuid());
        ((IIdempotentCommand)sampleCmd).IsResponseCacheable.Should().BeFalse();

        await using var host = await AcademySecurityTestHost.StartAsync(
            enableIdempotencyBehavior: true
        );
        var athleteId = Guid.NewGuid();
        var encryptedAthleteId = host.EncryptId(athleteId);
        var executionCount = 0;

        host.CustomHandler = req =>
        {
            if (req is RotateAthleteQrCommand)
            {
                executionCount++;
                return Result.Success(
                    new AthleteQrDto(
                        MembershipNumber: "AA-2026-0001",
                        CardToken: "csprng_secret_card_token_value",
                        CardUrl: "/academy/card/csprng_secret_card_token_value",
                        QrCodeDataUri: "data:image/svg+xml;base64,abc"
                    )
                );
            }

            return null;
        };

        // First rotation executes handler and succeeds
        using var firstReq = host.CreateAuthorizedRequest(
            HttpMethod.Post,
            $"/api/v1/academy/athletes/{encryptedAthleteId}/qr/rotate"
        );
        firstReq.Headers.TryAddWithoutValidation(
            IdempotencyConstants.HeaderName,
            "qr-rotate-key-1"
        );
        var firstResp = await host.Client.SendAsync(firstReq);
        firstResp.StatusCode.Should().Be(HttpStatusCode.OK);
        executionCount.Should().Be(1);

        // Reusing the same Idempotency-Key must fail closed with 409 Conflict (never replay secret token)
        using var replayReq = host.CreateAuthorizedRequest(
            HttpMethod.Post,
            $"/api/v1/academy/athletes/{encryptedAthleteId}/qr/rotate"
        );
        replayReq.Headers.TryAddWithoutValidation(
            IdempotencyConstants.HeaderName,
            "qr-rotate-key-1"
        );
        var replayResp = await host.Client.SendAsync(replayReq);
        var replayBody = await replayResp.Content.ReadAsStringAsync();

        replayResp.StatusCode.Should().Be(HttpStatusCode.Conflict);
        replayBody.Should().Contain("idempotency.non_replayable_secret");
        replayBody.Should().NotContain("csprng_secret_card_token_value");
        executionCount.Should().Be(1);
    }

    [Fact]
    public async Task GetAthleteCard_IsAnonymous_ReturnsNonPii_FailsClosedWith404_AndEnforcesPublicDiscoveryRateLimit429()
    {
        await using var host = await AcademySecurityTestHost.StartAsync(
            environmentName: Environments.Development,
            publicDiscoveryLimit: 2
        );
        var missingToken = "missing_or_revoked_token";

        host.CustomHandler = req =>
            req switch
            {
                GetAthleteCardQuery q when q.CardToken == "active_public_token" => Result.Success(
                    new AthleteCardDto(
                        MembershipNumber: "AA-2026-0100",
                        FirstNameEn: "Youssef",
                        LastNameEn: "Mahmoud",
                        FirstNameAr: "يوسف",
                        LastNameAr: "محمود",
                        AcademyNameEn: "Al Ahly Academy",
                        AcademyNameAr: "أكاديمية الأهلي",
                        PrimaryBranchNameEn: "Nasr City Branch",
                        PrimaryBranchNameAr: "فرع مدينة نصر",
                        Sports:
                        [
                            new AthleteCardSportDto("Football", "كرة القدم", "Youth", "ناشئين"),
                        ],
                        Status: "Active",
                        IntakeDate: new DateOnly(2026, 9, 15),
                        CardToken: "active_public_token"
                    )
                ),
                GetAthleteCardQuery => Result.Failure<AthleteCardDto>(
                    Error.NotFound("Athlete card is not available.")
                ),
                _ => null,
            };

        // 1st anonymous request: 200 OK with non-PII payload and no athleteId
        var activeResp = await host.Client.GetAsync(
            "/api/v1/academy/athletes/card/active_public_token"
        );
        activeResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var activeJson = await activeResp.Content.ReadAsStringAsync();
        activeJson.Should().Contain("Al Ahly Academy");
        activeJson.Contains("athleteId", StringComparison.OrdinalIgnoreCase).Should().BeFalse();

        // 2nd anonymous request (revoked / inactive / deleted / disabled feature): 404 NotFound
        var missingResp = await host.Client.GetAsync(
            $"/api/v1/academy/athletes/card/{missingToken}"
        );
        missingResp.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // 3rd anonymous call exceeds PublicDiscoveryLimit=2 across shared route bucket -> 429 TooManyRequests
        var limitedResp = await host.Client.GetAsync(
            "/api/v1/academy/athletes/card/active_public_token"
        );
        var limitedBody = await limitedResp.Content.ReadAsStringAsync();
        if (limitedResp.StatusCode != HttpStatusCode.TooManyRequests)
        {
            Assert.Fail(
                $"Expected 429 on 3rd public-discovery call, got {(int)limitedResp.StatusCode}: {limitedBody}"
            );
        }
    }

    [Fact]
    public async Task GetAthleteCard_DistinctCardTokensFromSameIp_AreThrottledTogetherUnderPublicDiscoveryPolicy()
    {
        await using var host = await AcademySecurityTestHost.StartAsync(
            environmentName: Environments.Development,
            publicDiscoveryLimit: 2
        );
        host.CustomHandler = req =>
            req is GetAthleteCardQuery
                ? Result.Failure<AthleteCardDto>(Error.NotFound("Athlete card is not available."))
                : null;

        // Attacker spraying random tokens from the same IP must not bypass public-discovery via path variance
        (await host.Client.GetAsync("/api/v1/academy/athletes/card/guess-token-1"))
            .StatusCode.Should()
            .Be(HttpStatusCode.NotFound);
        (await host.Client.GetAsync("/api/v1/academy/athletes/card/guess-token-2"))
            .StatusCode.Should()
            .Be(HttpStatusCode.NotFound);

        var thirdGuess = await host.Client.GetAsync("/api/v1/academy/athletes/card/guess-token-3");
        if (thirdGuess.StatusCode != HttpStatusCode.TooManyRequests)
        {
            Assert.Fail(
                $"Expected 429 when spraying distinct cardToken paths from same IP, got {(int)thirdGuess.StatusCode}"
            );
        }
    }

    // ───────────────────────────────────────────────────────────────────────────
    // 11. CWE-1236 CSV Neutralization, Union FLS, ExportHeavy 429 & SelfEnforced
    // ───────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("=CMD|'/C calc'!A0", "'=CMD|'/C calc'!A0")]
    [InlineData("+1+1", "'+1+1")]
    [InlineData("-2+3", "'-2+3")]
    [InlineData("@SUM(1,1)", "'@SUM(1,1)")]
    [InlineData("\t=1+1", "'\t=1+1")]
    [InlineData("\r=1+1", "'\r=1+1")]
    [InlineData("\n=1+1", "'\n=1+1")]
    [InlineData("  =1+1", "'  =1+1")]
    [InlineData("\u200B=1+1", "'\u200B=1+1")]
    [InlineData(
        "\u202E=HYPERLINK(\"https://evil.example\",\"click\")",
        "'=HYPERLINK(\"https://evil.example\",\"click\")"
    )]
    public void CsvFormulaGuard_StripsBidiControls_AndNeutralizesFormulaPayloads(
        string payload,
        string expected
    )
    {
        var stripped = CsvFormulaGuard.StripBidiControls(payload);
        var neutralized = CsvFormulaGuard.Neutralize(stripped);

        neutralized.Should().Be(expected);
        neutralized.Should().StartWith("'");
    }

    [Fact]
    public async Task AcademyFinanceExportCsv_UnionsAthleteAndEnrollmentFls_NeutralizesCwe1236_AndEnforcesExportHeavy429()
    {
        await using var host = await AcademySecurityTestHost.StartAsync(exportHeavyLimit: 2);
        var enrollmentId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var programId = Guid.NewGuid();
        var branchId = Guid.NewGuid();

        host.RestrictedFieldsByResource["academy-athletes"] = ["athleteNameEn", "athleteNameAr"];
        host.RestrictedFieldsByResource["academy-enrollments"] =
        [
            "financeInvoiceReference",
            "paidAmount",
        ];

        host.CustomHandler = req =>
        {
            if (req is ExportAcademyFeesReceivablesQuery)
            {
                var feesResponse = new AcademyFeesReceivablesResponse(
                    Items:
                    [
                        new AcademyFeeReceivableItemDto(
                            EnrollmentId: enrollmentId,
                            AthleteId: athleteId,
                            AthleteNameEn: "Secret Athlete Name",
                            AthleteNameAr: "اسم رياضي سري",
                            OfferingId: offeringId,
                            OfferingNameEn: "\u202E=CMD|'/C calc'!A0",
                            OfferingNameAr: "تدريب",
                            ProgramId: programId,
                            ProgramNameEn: "+1+1",
                            BranchId: branchId,
                            EnrollmentDate: new DateOnly(2026, 10, 1),
                            EnrollmentStatus: "Active",
                            BillingStatus: "PartiallyPaid",
                            QuoteAmount: 1000m,
                            PriceCurrency: "EGP",
                            FinanceInvoiceReference: "INV-SECRET-99",
                            FinanceInvoiceStatus: "Issued",
                            TotalInvoicedAmount: 1000m,
                            PaidAmount: 555.55m,
                            OutstandingAmount: 444.45m,
                            IssuedAtUtc: DateTime.UtcNow,
                            DueAtUtc: DateTime.UtcNow.AddDays(5),
                            IsOverdue: false,
                            DaysOverdue: 0,
                            PayerContactId: null,
                            Notes: "@SUM(1,1)",
                            Allocations: [],
                            ProgramNameAr: "برنامج"
                        ),
                        new AcademyFeeReceivableItemDto(
                            EnrollmentId: Guid.NewGuid(),
                            AthleteId: athleteId,
                            AthleteNameEn: "Secret Two",
                            AthleteNameAr: "ثاني",
                            OfferingId: offeringId,
                            OfferingNameEn: "-2+3",
                            OfferingNameAr: "تدريب",
                            ProgramId: programId,
                            ProgramNameEn: "@SUM(1,1)",
                            BranchId: branchId,
                            EnrollmentDate: new DateOnly(2026, 10, 2),
                            EnrollmentStatus: "Active",
                            BillingStatus: "Unbilled",
                            QuoteAmount: 500m,
                            PriceCurrency: "EGP",
                            FinanceInvoiceReference: null,
                            FinanceInvoiceStatus: null,
                            TotalInvoicedAmount: 0m,
                            PaidAmount: 0m,
                            OutstandingAmount: 0m,
                            IssuedAtUtc: null,
                            DueAtUtc: null,
                            IsOverdue: false,
                            DaysOverdue: 0,
                            PayerContactId: null,
                            Notes: null,
                            Allocations: [],
                            ProgramNameAr: "برنامج"
                        ),
                    ],
                    Summaries: [],
                    TotalCount: 2,
                    Page: 1,
                    PageSize: 100,
                    AsOfUtc: DateTime.UtcNow,
                    BlockedCapabilities: []
                );

                var innerSender = Substitute.For<AstraFlow.Mediator.ISender>();
                innerSender
                    .Send(Arg.Any<GetAcademyFeesReceivablesQuery>(), Arg.Any<CancellationToken>())
                    .Returns(Result.Success(feesResponse));

                var currentUserStub = Substitute.For<Core.Application.Abstractions.ICurrentUser>();
                currentUserStub.Username.Returns("academy-finance-test");
                currentUserStub.IsSystemProtectedUser.Returns(true);

                var flsResolver =
                    Substitute.For<Core.Application.Abstractions.IRestrictedFieldsResolver>();
                flsResolver
                    .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                    .Returns(ci =>
                        Task.FromResult(
                            host.RestrictedFieldsByResource.TryGetValue(
                                ci.Arg<string>(),
                                out var fields
                            )
                                ? new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase)
                                : new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                        )
                    );

                var idEnc = Substitute.For<Core.Application.Abstractions.IIdEncryptionService>();
                idEnc.Encrypt(Arg.Any<Guid>()).Returns(ci => host.EncryptId(ci.Arg<Guid>()));

                var provider =
                    new Academy.Infrastructure.Reporting.AcademyFeesReceivableReportDatasetProvider(
                        innerSender,
                        currentUserStub,
                        flsResolver,
                        idEnc
                    );
                var modelRes = provider
                    .BuildAsync(
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        "en",
                        Core.Application.Documents.DocumentFormat.Csv,
                        CancellationToken.None
                    )
                    .GetAwaiter()
                    .GetResult();
                var renderer = new Core.Infrastructure.Documents.DocumentRenderEngine(
                    new Core.Infrastructure.Documents.QuestPdfDocumentRenderer(),
                    new Core.Infrastructure.DataExchange.SpreadsheetStreamEngine()
                );
                var rendered = renderer
                    .RenderReportAsync(
                        modelRes.Value,
                        Core.Application.Documents.DocumentBrandContext.CreateScripeDefault(),
                        Core.Application.Documents.DocumentFormat.Csv,
                        CancellationToken.None
                    )
                    .GetAwaiter()
                    .GetResult();
                return Result.Success(rendered);
            }

            return null;
        };

        // 1st export: succeeds (SelfEnforced avoids FileGuard crash), redacts union FLS fields, neutralizes formulas
        using (
            var firstReq = host.CreateAuthorizedRequest(
                HttpMethod.Get,
                "/api/v1/academy/finance/fees-receivables/export"
            )
        )
        {
            var resp = await host.Client.SendAsync(firstReq);
            var firstBody = await resp.Content.ReadAsStringAsync();
            if (resp.StatusCode != HttpStatusCode.OK)
            {
                Assert.Fail(
                    $"Expected 200, got {(int)resp.StatusCode} ({resp.StatusCode}): {firstBody}"
                );
            }
            resp.Content.Headers.ContentType?.MediaType.Should().Be("text/csv");

            var csv = firstBody;
            csv.Should().Contain(host.EncryptId(enrollmentId));
            csv.Contains(enrollmentId.ToString(), StringComparison.OrdinalIgnoreCase)
                .Should()
                .BeFalse();
            csv.Should().NotContain("Secret Athlete Name");
            csv.Should().NotContain("اسم رياضي سري");
            csv.Should().NotContain("INV-SECRET-99");
            csv.Should().NotContain("555.55");
            csv.Contains("[REDACTED]", StringComparison.Ordinal)
                .Should()
                .BeTrue($"actual csv: {csv}");
            csv.Should().Contain("'=CMD|'/C calc'!A0");
            csv.Should().NotContain("\u202E");
            csv.Should().Contain("'+1+1");
            csv.Contains("'-2+3", StringComparison.Ordinal).Should().BeTrue();
            csv.Contains("'@SUM(1,1)", StringComparison.Ordinal).Should().BeTrue();
        }

        // 2nd export hits limit=2 (allowed)
        using (
            var secondReq = host.CreateAuthorizedRequest(
                HttpMethod.Get,
                "/api/v1/academy/finance/fees-receivables/export"
            )
        )
        {
            (await host.Client.SendAsync(secondReq)).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // 3rd export exceeds ExportHeavyLimit=2 -> 429 TooManyRequests
        using (
            var thirdReq = host.CreateAuthorizedRequest(
                HttpMethod.Get,
                "/api/v1/academy/finance/fees-receivables/export"
            )
        )
        {
            (await host.Client.SendAsync(thirdReq))
                .StatusCode.Should()
                .Be(HttpStatusCode.TooManyRequests);
        }
    }

    [Fact]
    public async Task AcademyAnalyticsExport_SetsSelfEnforced_EnforcesPerDatasetAndExportHeavy429()
    {
        await using var host = await AcademySecurityTestHost.StartAsync(exportHeavyLimit: 2);
        host.RestrictedFieldsByResource["academy-overview"] = ["confidentialMetric"];

        host.CustomHandler = req =>
        {
            if (req is ExportAcademyOperationalReportQuery q)
            {
                if (string.Equals(q.Dataset, "evil_unknown", StringComparison.OrdinalIgnoreCase))
                {
                    return Result.Failure<Core.Application.Documents.GeneratedDocumentFile>(
                        Error.Validation("INVALID_EXPORT_DATASET", "Unsupported export dataset.")
                    );
                }

                if (string.Equals(q.Dataset, "athletes", StringComparison.OrdinalIgnoreCase))
                {
                    return Result.Failure<Core.Application.Documents.GeneratedDocumentFile>(
                        Error.Forbidden(
                            "Missing academy-athletes.view permission for dataset export."
                        )
                    );
                }

                return Result.Success(
                    new Core.Application.Documents.GeneratedDocumentFile(
                        System.Text.Encoding.UTF8.GetBytes(
                            "EnrollmentId,Notes\n\"tok\",\"'=1+1\"\n"
                        ),
                        "text/csv; charset=utf-8",
                        "enrollments.csv"
                    )
                );
            }

            return null;
        };

        // Missing academy-overview.view -> 403
        host.Permissions.Remove("academy-overview.view");
        using (
            var unauthExportReq = host.CreateAuthorizedRequest(
                HttpMethod.Get,
                "/api/v1/academy/analytics/operational-export?dataset=enrollments"
            )
        )
        {
            (await host.Client.SendAsync(unauthExportReq))
                .StatusCode.Should()
                .Be(HttpStatusCode.Forbidden);
        }

        // Restore academy-overview.view + academy-enrollments.view (no academy-athletes.view)
        host.Permissions.Add("academy-overview.view");
        host.Permissions.Add("academy-enrollments.view");

        // Unknown dataset -> 422 (does not silently fall back to athletes)
        using (
            var unknownReq = host.CreateAuthorizedRequest(
                HttpMethod.Get,
                "/api/v1/academy/analytics/operational-export?dataset=evil_unknown"
            )
        )
        {
            var resp = await host.Client.SendAsync(unknownReq);
            var body = await resp.Content.ReadAsStringAsync();
            if (resp.StatusCode != HttpStatusCode.UnprocessableEntity)
            {
                Assert.Fail($"Expected 422 on unknown dataset, got {(int)resp.StatusCode}: {body}");
            }
        }

        // Valid enrollments export passes even with FLS restriction thanks to FieldLevelSecurityKeys.SelfEnforced
        using (
            var okExportReq = host.CreateAuthorizedRequest(
                HttpMethod.Get,
                "/api/v1/academy/analytics/operational-export?dataset=enrollments"
            )
        )
        {
            var resp = await host.Client.SendAsync(okExportReq);
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // Exceeds ExportHeavyLimit=2 -> 429 TooManyRequests
        using (
            var throttledReq = host.CreateAuthorizedRequest(
                HttpMethod.Get,
                "/api/v1/academy/analytics/operational-export?dataset=enrollments"
            )
        )
        {
            (await host.Client.SendAsync(throttledReq))
                .StatusCode.Should()
                .Be(HttpStatusCode.TooManyRequests);
        }
    }

    // ───────────────────────────────────────────────────────────────────────────
    // 12. SessionLifecycleNotificationService Encrypted Wire Identifiers
    // ───────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task SessionLifecycleNotificationService_EmitsEncryptedActionUrlAndMetadata_WithoutRawGuids()
    {
        var tenantId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var dbOptions = new DbContextOptionsBuilder<PostgreSqlAcademyDbContext>()
            .UseInMemoryDatabase($"academy-notify-sec-{Guid.NewGuid():N}")
            .Options;

        await using var db = new PostgreSqlAcademyDbContext(dbOptions, new DatabaseOptions());
        var nowUtc = DateTime.UtcNow;

        var reminderSession = new TrainingSession
        {
            Id = sessionId,
            TenantId = tenantId,
            GroupId = groupId,
            OfferingId = Guid.NewGuid(),
            BranchId = branchId,
            GroupNameEn = "U14 Academy",
            GroupNameAr = "أكاديمية تحت 14",
            OfferingNameEn = "Football",
            OfferingNameAr = "كرة القدم",
            StartUtc = nowUtc.AddMinutes(10),
            EndUtc = nowUtc.AddMinutes(70),
            TimeZoneId = "Africa/Cairo",
            OccurrenceDate = DateOnly.FromDateTime(nowUtc),
            LocationMode = TrainingSessionLocationMode.InternalVenue,
        };
        db.TrainingSessions.Add(reminderSession);
        await db.SaveChangesAsync();

        var idEncryption = new IdEncryptionService(Options.Create(new IdEncryptionOptions()));
        var expectedEncryptedSession = idEncryption.Encrypt(sessionId);
        var expectedEncryptedGroup = idEncryption.Encrypt(groupId);
        var expectedEncryptedBranch = idEncryption.Encrypt(branchId);

        var notificationService = Substitute.For<INotificationService>();
        var staffReader = Substitute.For<IPersonnelDirectoryReader>();
        var userReader = Substitute.For<IUserReader>();
        userReader
            .GetUsersWithPermissionAsync(
                tenantId,
                "academy-sessions.view",
                branchId,
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new UserSummary(userId, tenantId, "opsuser", "ops@academy.test", "en"),
            ]);

        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantBasicInfo(
                    tenantId,
                    "Ahly",
                    "AHLY",
                    IsActive: true,
                    IsSuspended: false,
                    IsDeleted: false
                )
            );

        var sut = new SessionLifecycleNotificationService(
            db,
            notificationService,
            staffReader,
            userReader,
            NullLogger<SessionLifecycleNotificationService>.Instance,
            idEncryption,
            tenantResolver
        );

        var sentCount = await sut.ProcessDueRemindersAsync(nowUtc);
        sentCount.Should().Be(1);

        await notificationService
            .Received(1)
            .SendAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                NotificationType.Info,
                NotificationTarget.User,
                userId,
                tenantId,
                NotificationCategory.Activity,
                $"/academy/sessions/{expectedEncryptedSession}",
                Arg.Is<string>(meta =>
                    meta.Contains(expectedEncryptedSession, StringComparison.Ordinal)
                    && meta.Contains(expectedEncryptedGroup, StringComparison.Ordinal)
                    && meta.Contains(expectedEncryptedBranch, StringComparison.Ordinal)
                    && !meta.Contains(sessionId.ToString(), StringComparison.OrdinalIgnoreCase)
                    && !meta.Contains(groupId.ToString(), StringComparison.OrdinalIgnoreCase)
                    && !meta.Contains(branchId.ToString(), StringComparison.OrdinalIgnoreCase)
                ),
                Arg.Any<CancellationToken>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>()
            );
    }

    // ───────────────────────────────────────────────────────────────────────────
    // Shared Reflection & Binder Helpers
    // ───────────────────────────────────────────────────────────────────────────

    private static PermissionCatalogCache BuildRealPermissionCatalog()
    {
        var apiAssembly = typeof(MiddlewarePipeline).Assembly;
        var providers = apiAssembly
            .GetReferencedAssemblies()
            .Where(a =>
                a.Name is not null && a.Name.EndsWith(".Infrastructure", StringComparison.Ordinal)
            )
            .Select(Assembly.Load)
            .Append(apiAssembly)
            .SelectMany(a => a.GetTypes())
            .Where(t =>
                typeof(IModulePermissionProvider).IsAssignableFrom(t) && t.IsClass && !t.IsAbstract
            )
            .Distinct()
            .Select(t => (IModulePermissionProvider)Activator.CreateInstance(t)!)
            .ToList();

        return new PermissionCatalogCache(providers);
    }

    private static bool ContainsRawGuidType(Type type)
    {
        var unwrapped = Nullable.GetUnderlyingType(type) ?? type;
        if (unwrapped == typeof(Guid))
        {
            return true;
        }

        if (unwrapped.IsArray)
        {
            return ContainsRawGuidType(unwrapped.GetElementType()!);
        }

        if (
            unwrapped != typeof(string)
            && typeof(IEnumerable).IsAssignableFrom(unwrapped)
            && unwrapped.IsGenericType
        )
        {
            return unwrapped.GetGenericArguments().Any(ContainsRawGuidType);
        }

        return false;
    }

    private static void InspectTypeGraphForRawGuids(
        Type type,
        string path,
        HashSet<Type> visited,
        List<string> violations
    )
    {
        var unwrapped = Nullable.GetUnderlyingType(type) ?? type;
        if (unwrapped == typeof(Guid))
        {
            violations.Add($"{path}: raw Guid property forbidden on HTTP wire DTO/request");
            return;
        }

        if (
            unwrapped.IsPrimitive
            || unwrapped.IsEnum
            || unwrapped == typeof(string)
            || unwrapped == typeof(decimal)
            || unwrapped == typeof(DateTime)
            || unwrapped == typeof(DateTimeOffset)
            || unwrapped == typeof(DateOnly)
            || unwrapped == typeof(TimeOnly)
        )
        {
            return;
        }

        if (unwrapped.IsArray)
        {
            InspectTypeGraphForRawGuids(
                unwrapped.GetElementType()!,
                $"{path}[]",
                visited,
                violations
            );
            return;
        }

        if (typeof(IEnumerable).IsAssignableFrom(unwrapped) && unwrapped.IsGenericType)
        {
            foreach (var arg in unwrapped.GetGenericArguments())
            {
                InspectTypeGraphForRawGuids(arg, $"{path}<{arg.Name}>", visited, violations);
            }
            return;
        }

        if (!visited.Add(unwrapped))
        {
            return;
        }

        foreach (var prop in unwrapped.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (prop.GetIndexParameters().Length > 0)
            {
                continue;
            }
            InspectTypeGraphForRawGuids(
                prop.PropertyType,
                $"{path}.{prop.Name}",
                visited,
                violations
            );
        }
    }

    private static string FlipTokenCharacter(string token, int index)
    {
        var chars = token.ToCharArray();
        var pos = Math.Clamp(index, 0, chars.Length - 1);
        chars[pos] = chars[pos] == 'A' ? 'B' : 'A';
        return new string(chars);
    }

    private static DefaultModelBindingContext CreateBinderContext(
        IModelMetadataProvider metadataProvider,
        Type modelType,
        string fieldName,
        string rawValue
    )
    {
        return new DefaultModelBindingContext
        {
            ModelMetadata = metadataProvider.GetMetadataForType(modelType),
            ModelName = fieldName,
            FieldName = fieldName,
            ModelState = new ModelStateDictionary(),
            ValueProvider = new SimpleValueProvider(fieldName, rawValue),
        };
    }

    private sealed class SimpleValueProvider(string key, string value) : IValueProvider
    {
        public bool ContainsPrefix(string prefix) =>
            string.Equals(prefix, key, StringComparison.OrdinalIgnoreCase);

        public ValueProviderResult GetValue(string requestedKey) =>
            string.Equals(requestedKey, key, StringComparison.OrdinalIgnoreCase)
                ? new ValueProviderResult(value)
                : ValueProviderResult.None;
    }

    // ───────────────────────────────────────────────────────────────────────────
    // Real ASP.NET Core Host Pipeline Harness (No Docker / No External DB)
    // ───────────────────────────────────────────────────────────────────────────

    private sealed class AcademySecurityTestHost : IAsyncDisposable
    {
        private readonly WebApplication _app;
        private readonly IdEncryptionService _idEncryption;
        private readonly ConcurrentQueue<object> _dispatched = new();

        public HttpClient Client { get; }
        public Guid TenantId { get; } = Guid.NewGuid();
        public Guid UserId { get; } = Guid.NewGuid();
        public bool IsSystemProtectedUser { get; set; }
        public HashSet<string> Permissions { get; }
        public HashSet<string> EnabledFeatures { get; } = ["Academy.Enabled", "SportsCore.Enabled"];
        public Dictionary<string, HashSet<string>> RestrictedFieldsByResource { get; } =
            new(StringComparer.OrdinalIgnoreCase);
        public Func<object, object?>? CustomHandler { get; set; }
        public IReadOnlyCollection<object> DispatchedRequests => _dispatched.ToArray();

        private AcademySecurityTestHost(
            WebApplication app,
            HttpClient client,
            IdEncryptionService idEncryption,
            HashSet<string> allPermissions
        )
        {
            _app = app;
            Client = client;
            _idEncryption = idEncryption;
            Permissions = allPermissions;
        }

        public string EncryptId(Guid id) => _idEncryption.Encrypt(id);

        public void ClearDispatched()
        {
            while (_dispatched.TryDequeue(out _)) { }
        }

        public HttpRequestMessage CreateAuthorizedRequest(
            HttpMethod method,
            string path,
            bool isOperationalUser = true,
            bool includeTenantClaim = true
        )
        {
            var req = new HttpRequestMessage(method, path);
            var mode = (isOperationalUser, includeTenantClaim) switch
            {
                (true, true) => "user",
                (true, false) => "platform-user",
                _ => "customer_account",
            };
            req.Headers.TryAddWithoutValidation(TestHeaderAuthHandler.HeaderName, mode);
            return req;
        }

        public HttpRequestMessage CreateAuthorizedJsonRequest(
            HttpMethod method,
            string path,
            object payload,
            bool isOperationalUser = true
        )
        {
            var req = CreateAuthorizedRequest(method, path, isOperationalUser);
            req.Content = JsonContent.Create(payload);
            return req;
        }

        public static async Task<AcademySecurityTestHost> StartAsync(
            string? environmentName = null,
            int exportHeavyLimit = 100,
            int publicDiscoveryLimit = 100,
            bool enableIdempotencyBehavior = false
        )
        {
            var catalog = BuildRealPermissionCatalog();
            var providers = typeof(MiddlewarePipeline)
                .Assembly.GetReferencedAssemblies()
                .Where(a =>
                    a.Name is not null
                    && a.Name.EndsWith(".Infrastructure", StringComparison.Ordinal)
                )
                .Select(Assembly.Load)
                .Append(typeof(MiddlewarePipeline).Assembly)
                .SelectMany(a => a.GetTypes())
                .Where(t =>
                    typeof(IModulePermissionProvider).IsAssignableFrom(t)
                    && t.IsClass
                    && !t.IsAbstract
                )
                .Distinct()
                .Select(t => (IModulePermissionProvider)Activator.CreateInstance(t)!)
                .ToList();

            var allPermissions = providers
                .SelectMany(p => p.GetPermissions())
                .Select(p => $"{p.Resource}.{p.Action}")
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var idEncryption = new IdEncryptionService(Options.Create(new IdEncryptionOptions()));
            var idCodec = new ScripeSecureIdCodec(idEncryption);

            var builder = WebApplication.CreateBuilder(
                new WebApplicationOptions
                {
                    EnvironmentName = environmentName ?? "Testing",
                    Args = [],
                }
            );
            builder.Configuration.Sources.Clear();
            builder.Configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["RateLimiting:Enabled"] = "true",
                    ["RateLimiting:GlobalLimit"] = "10000",
                    ["RateLimiting:PerIpLimit"] = "10000",
                    ["RateLimiting:PerUserLimit"] = "10000",
                    ["RateLimiting:ExportHeavyLimit"] = exportHeavyLimit.ToString(),
                    ["RateLimiting:PublicDiscoveryLimit"] = publicDiscoveryLimit.ToString(),
                }
            );
            builder.WebHost.ConfigureKestrel(opts => opts.Listen(IPAddress.Loopback, 0));

            builder.Services.AddLogging();
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddSingleton<IRateLimitCounterStore, InMemoryRateLimitCounterStore>();
            builder.Services.AddRateLimitingConfiguration(builder.Configuration);

            builder.Services.AddSingleton(Options.Create(new IdEncryptionOptions()));
            builder.Services.AddSingleton<IIdEncryptionService>(idEncryption);
            builder.Services.AddSingleton<ISecureIdCodec>(idCodec);
            builder.Services.AddScoped<EncryptedGuidModelBinder>();

            builder.Services.AddSingleton<IPermissionCatalogCache>(catalog);
            builder.Services.AddScoped<IIdempotencyContext, IdempotencyContext>();
            if (enableIdempotencyBehavior)
            {
                builder.Services.AddSingleton<ICacheService, InMemoryCacheService>();
            }

            AcademySecurityTestHost? hostRef = null;

            builder.Services.AddScoped<IRestrictedFieldsResolver>(_ =>
            {
                var resolver = Substitute.For<IRestrictedFieldsResolver>();
                resolver
                    .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                    .Returns(ci =>
                    {
                        if (hostRef!.IsSystemProtectedUser)
                        {
                            return Task.FromResult(
                                new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                            );
                        }

                        var resource = ci.Arg<string>();
                        return Task.FromResult(
                            hostRef.RestrictedFieldsByResource.TryGetValue(resource, out var fields)
                                ? new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase)
                                : new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                        );
                    });
                return resolver;
            });

            builder.Services.AddScoped<ICurrentUser>(sp =>
            {
                var http = sp.GetRequiredService<IHttpContextAccessor>().HttpContext;
                var user = http?.User;
                var isAuth = user?.Identity?.IsAuthenticated == true;
                var isOperationalUser = isAuth && user?.FindFirst("operational_user")?.Value == "true";

                var currentUser = Substitute.For<ICurrentUser>();
                currentUser.IsAuthenticated.Returns(isAuth);
                currentUser.IsOperationalUser.Returns(isOperationalUser);
                currentUser.Id.Returns(_ => hostRef!.UserId);
                currentUser.TenantId.Returns(_ => hostRef!.TenantId);
                currentUser.EffectiveTenantId.Returns(_ => hostRef!.TenantId);
                currentUser.IsSystemProtectedUser.Returns(_ => hostRef!.IsSystemProtectedUser);
                currentUser.RestrictedFields.Returns(ci =>
                    (IReadOnlyDictionary<string, List<string>>)
                        hostRef!.RestrictedFieldsByResource.ToDictionary(
                            kv => kv.Key,
                            kv => kv.Value.ToList(),
                            StringComparer.OrdinalIgnoreCase
                        )
                );
                currentUser
                    .HasPermission(Arg.Any<string>())
                    .Returns(ci =>
                        hostRef!.IsSystemProtectedUser
                        || hostRef!.Permissions.Contains(ci.Arg<string>())
                    );
                return currentUser;
            });

            builder.Services.AddScoped<IPermissionChecker>(sp =>
            {
                var cu = sp.GetRequiredService<ICurrentUser>();
                var pc = Substitute.For<IPermissionChecker>();
                pc.HasPermission(Arg.Any<string>())
                    .Returns(ci => cu.HasPermission(ci.Arg<string>()));
                pc.HasAnyPermission(Arg.Any<string[]>())
                    .Returns(ci => ci.Arg<string[]>().Any(p => cu.HasPermission(p)));
                pc.HasAllPermissions(Arg.Any<string[]>())
                    .Returns(ci => ci.Arg<string[]>().All(p => cu.HasPermission(p)));
                pc.GetCurrentTenantId().Returns(_ => hostRef!.TenantId);
                pc.CanAccessTenant(Arg.Any<Guid>()).Returns(true);
                pc.CanAccessTenantAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
                    .Returns(true);
                return pc;
            });

            builder.Services.AddScoped<IUserPermissionCache>(_ =>
            {
                var cache = Substitute.For<IUserPermissionCache>();
                cache
                    .GetIsSystemProtectedUserAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
                    .Returns(_ => Task.FromResult(hostRef!.IsSystemProtectedUser));
                cache
                    .GetPermissionsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
                    .Returns(_ =>
                        Task.FromResult(
                            new HashSet<string>(
                                hostRef!.Permissions,
                                StringComparer.OrdinalIgnoreCase
                            )
                        )
                    );
                cache
                    .GetRestrictedFieldsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
                    .Returns(_ =>
                        Task.FromResult<IReadOnlyDictionary<string, List<string>>>(
                            hostRef!.RestrictedFieldsByResource.ToDictionary(
                                kv => kv.Key,
                                kv => kv.Value.ToList(),
                                StringComparer.OrdinalIgnoreCase
                            )
                        )
                    );
                cache
                    .GetPermissionScopesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
                    .Returns(
                        Task.FromResult<IReadOnlyDictionary<string, string>>(
                            new Dictionary<string, string>()
                        )
                    );
                cache
                    .GetPlatformOnlyPermissionCodesAsync(Arg.Any<CancellationToken>())
                    .Returns(
                        Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase))
                    );
                cache
                    .GetDefaultTenantIdAsync(Arg.Any<CancellationToken>())
                    .Returns(_ => Task.FromResult<Guid?>(hostRef!.TenantId));
                return cache;
            });

            builder.Services.AddScoped<IFeatureChecker>(_ =>
            {
                var checker = Substitute.For<IFeatureChecker>();
                checker
                    .IsEnabledAsync(
                        Arg.Any<Guid>(),
                        Arg.Any<string>(),
                        Arg.Any<CancellationToken>()
                    )
                    .Returns(ci =>
                        Task.FromResult(hostRef!.EnabledFeatures.Contains(ci.ArgAt<string>(1)))
                    );
                return checker;
            });

            builder.Services.AddScoped<ISender>(sp => new TestRecordingSender(
                sp,
                () => hostRef!,
                enableIdempotencyBehavior
            ));

            builder
                .Services.AddAuthentication(TestHeaderAuthHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestHeaderAuthHandler>(
                    TestHeaderAuthHandler.SchemeName,
                    _ => { }
                );
            builder.Services.AddIdentityFallbackAuthorization();
            builder.Services.AddSingleton<
                IAuthorizationPolicyProvider,
                DynamicPermissionPolicyProvider
            >();
            builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();

            builder
                .Services.AddControllers(options =>
                {
                    options.Filters.Add<RestrictedFieldsAuthorizationFilter>();
                    options.Filters.Add<IdempotencyResultFilter>();
                    options.Filters.Add<PaginationNormalizationFilter>();
                })
                .AddApplicationPart(typeof(SportsController).Assembly)
                .AddJsonOptions(options =>
                {
                    options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
                    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
                });

            builder
                .Services.AddApiVersioning(options =>
                {
                    options.DefaultApiVersion = new ApiVersion(1, 0);
                    options.AssumeDefaultVersionWhenUnspecified = false;
                    options.ReportApiVersions = true;
                    options.ApiVersionReader = new UrlSegmentApiVersionReader();
                })
                .AddMvc();

            var app = builder.Build();
            app.Use(
                async (ctx, next) =>
                {
                    try
                    {
                        await next();
                    }
                    catch (Exception ex)
                    {
                        ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
                        ctx.Response.ContentType = "text/plain";
                        await ctx.Response.WriteAsync(ex.ToString());
                    }
                }
            );
            app.UseRouting();
            app.UseAuthentication();
            app.UseAuthorization();
            app.UseRateLimitingConfiguration(builder.Configuration);
            app.UseMiddleware<IdempotencyMiddleware>();
            app.UseMiddleware<FieldProjectionMiddleware>();
            app.MapControllers();

            await app.StartAsync();
            var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            hostRef = new AcademySecurityTestHost(app, client, idEncryption, allPermissions);
            TestHeaderAuthHandler.ActiveHost = hostRef;
            return hostRef;
        }

        internal void RecordDispatch(object request) => _dispatched.Enqueue(request);

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }

    private sealed class TestHeaderAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder
    ) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "TestHeader";
        public const string HeaderName = "X-Test-Auth";
        internal static AcademySecurityTestHost? ActiveHost;

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(HeaderName, out var mode) || ActiveHost is null)
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var modeText = mode.ToString();
            var isOperationalUser = modeText is "user" or "platform-user";
            var includeTenant = !string.Equals(
                modeText,
                "platform-user",
                StringComparison.Ordinal
            );
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, ActiveHost.UserId.ToString()),
                new("principal_type", isOperationalUser ? "user" : "customer_account"),
                new("operational_user", isOperationalUser ? "true" : "false"),
            };
            if (includeTenant)
            {
                claims.Add(new("tenantId", ActiveHost.TenantId.ToString()));
            }
            var identity = new ClaimsIdentity(claims, SchemeName);
            var principal = new ClaimsPrincipal(identity);
            return Task.FromResult(
                AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName))
            );
        }
    }

    private sealed class TestRecordingSender(
        IServiceProvider serviceProvider,
        Func<AcademySecurityTestHost> hostAccessor,
        bool enableIdempotencyBehavior
    ) : ISender
    {
        public Task<TResponse> Send<TResponse>(
            IRequest<TResponse> request,
            CancellationToken cancellationToken = default
        )
        {
            if (enableIdempotencyBehavior && request is RotateAthleteQrCommand rotateCmd)
            {
                var behavior = new IdempotencyBehavior<
                    RotateAthleteQrCommand,
                    Result<AthleteQrDto>
                >(
                    serviceProvider,
                    NullLogger<
                        IdempotencyBehavior<RotateAthleteQrCommand, Result<AthleteQrDto>>
                    >.Instance
                );
                var result = behavior.Handle(
                    rotateCmd,
                    () => ExecuteCoreAsync<Result<AthleteQrDto>>(rotateCmd),
                    cancellationToken
                );
                return (Task<TResponse>)(object)result;
            }

            return ExecuteCoreAsync<TResponse>(request);
        }

        public Task Send(IRequest request, CancellationToken cancellationToken = default) =>
            ExecuteCoreAsync<object>(request);

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default)
            where TRequest : IRequest => ExecuteCoreAsync<object>(request);

        public Task<object?> Send(object request, CancellationToken cancellationToken = default) =>
            ExecuteCoreAsync<object?>(request)!;

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(
            IStreamRequest<TResponse> request,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(
            object request,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();

        private Task<TResponse> ExecuteCoreAsync<TResponse>(object request)
        {
            var host = hostAccessor();
            host.RecordDispatch(request);

            var custom = host.CustomHandler?.Invoke(request);
            if (custom is TResponse typedCustom)
            {
                return Task.FromResult(typedCustom);
            }

            object fallback = BuildDefaultResult(typeof(TResponse), host);
            return Task.FromResult((TResponse)fallback);
        }

        private static object BuildDefaultResult(Type responseType, AcademySecurityTestHost host)
        {
            if (responseType == typeof(Result))
            {
                return Result.Success();
            }

            if (
                responseType.IsGenericType
                && responseType.GetGenericTypeDefinition() == typeof(Result<>)
            )
            {
                var valueType = responseType.GetGenericArguments()[0];
                var sampleValue = CreateSampleValue(valueType, host);
                var successMethod = typeof(Result)
                    .GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .First(m => m.Name == nameof(Result.Success) && m.IsGenericMethodDefinition);
                return successMethod.MakeGenericMethod(valueType).Invoke(null, [sampleValue])!;
            }

            return Result.Success();
        }

        private static object? CreateSampleValue(Type valueType, AcademySecurityTestHost host)
        {
            if (valueType == typeof(AcademyOverviewResponse))
                return new AcademyOverviewResponse(
                    IsEnabled: true,
                    TenantId: host.EncryptId(host.TenantId),
                    MaxAthletes: 100,
                    MaxPrograms: 10,
                    MaxTrainingGroups: 20,
                    ActiveProgramsCount: 1,
                    ActiveOfferingsCount: 1,
                    ActiveEnrollmentsCount: 1,
                    PendingTrialsCount: 0,
                    ConfiguredFeatures: ["Academy.Enabled"],
                    StatusMessage: "Active",
                    SetupStatus: "Ready",
                    IsConfigured: true,
                    ActiveEnrolledAthletesCount: 1
                );
            if (valueType == typeof(IReadOnlyList<DisciplineDto>))
                return (IReadOnlyList<DisciplineDto>)Array.Empty<DisciplineDto>();
            if (valueType == typeof(IReadOnlyList<SportDto>))
                return (IReadOnlyList<SportDto>)Array.Empty<SportDto>();
            if (valueType == typeof(IReadOnlyList<AthleteDto>))
                return (IReadOnlyList<AthleteDto>)Array.Empty<AthleteDto>();
            if (valueType == typeof(IReadOnlyList<GuardianSummaryDto>))
                return (IReadOnlyList<GuardianSummaryDto>)Array.Empty<GuardianSummaryDto>();
            if (valueType == typeof(IReadOnlyList<ProgramDto>))
                return (IReadOnlyList<ProgramDto>)Array.Empty<ProgramDto>();
            if (valueType == typeof(IReadOnlyList<ExternalLocationDto>))
                return (IReadOnlyList<ExternalLocationDto>)Array.Empty<ExternalLocationDto>();
            if (valueType == typeof(IReadOnlyList<ProgramOfferingDto>))
                return (IReadOnlyList<ProgramOfferingDto>)Array.Empty<ProgramOfferingDto>();
            if (valueType == typeof(IReadOnlyList<TrialDto>))
                return (IReadOnlyList<TrialDto>)Array.Empty<TrialDto>();
            if (valueType == typeof(IReadOnlyList<EnrollmentDto>))
                return (IReadOnlyList<EnrollmentDto>)Array.Empty<EnrollmentDto>();
            if (valueType == typeof(IReadOnlyList<TrainingGroupDto>))
                return (IReadOnlyList<TrainingGroupDto>)Array.Empty<TrainingGroupDto>();
            if (valueType == typeof(IReadOnlyList<GroupRosterItemDto>))
                return (IReadOnlyList<GroupRosterItemDto>)Array.Empty<GroupRosterItemDto>();
            if (valueType == typeof(IReadOnlyList<AvailableCoachDto>))
                return (IReadOnlyList<AvailableCoachDto>)Array.Empty<AvailableCoachDto>();
            if (valueType == typeof(IReadOnlyList<AttendanceHistoryEntry>))
                return (IReadOnlyList<AttendanceHistoryEntry>)Array.Empty<AttendanceHistoryEntry>();
            if (valueType == typeof(TrainingSessionsPage))
                return new TrainingSessionsPage([], 0, 1, 25);
            if (valueType == typeof(TrainingSessionDto))
                return SampleSession();
            if (valueType == typeof(TrainingSessionGroupContextDto))
                return new TrainingSessionGroupContextDto(
                    Guid.NewGuid(),
                    "Main",
                    "Africa/Cairo",
                    Guid.NewGuid()
                );
            if (valueType == typeof(AttendanceRegister))
                return new AttendanceRegister(SampleSession(), true, true, []);
            if (valueType == typeof(SportDto))
                return new SportDto(
                    Guid.NewGuid(),
                    "FTB",
                    "Football",
                    "كرة القدم",
                    null,
                    null,
                    true
                );
            if (valueType == typeof(AthleteQrDto))
                return new AthleteQrDto(
                    "AA-2026-0001",
                    "tok",
                    "/academy/card/tok",
                    "data:image/svg+xml;base64,"
                );
            if (valueType == typeof(AthleteDto))
                return new AthleteDto(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    null,
                    null,
                    "AA-2026-0001",
                    null,
                    "A",
                    "B",
                    "أ",
                    "ب",
                    new DateOnly(2015, 1, 1),
                    "Male",
                    true,
                    null,
                    "G",
                    null,
                    "Father",
                    null,
                    null,
                    true,
                    null,
                    true,
                    new DateOnly(2026, 9, 1),
                    "Active",
                    []
                );
            if (valueType == typeof(ProgramDto))
                return new ProgramDto(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    null,
                    "FTB-1",
                    "Football",
                    "كرة",
                    null,
                    null,
                    6,
                    18,
                    "Beginner",
                    "Mixed",
                    "Published",
                    1
                );
            if (valueType == typeof(TrialRubricDto))
                return new TrialRubricDto(host.EncryptId(Guid.NewGuid()), "FTB", 1, []);
            if (valueType == typeof(TrialDto))
                return new TrialDto(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    "A B",
                    "أ ب",
                    Guid.NewGuid(),
                    "Off",
                    "عرض",
                    new DateOnly(2026, 12, 1),
                    "16:00",
                    "Scheduled",
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null
                );
            if (valueType == typeof(EnrollmentDto))
                return new EnrollmentDto(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    "A B",
                    "أ ب",
                    Guid.NewGuid(),
                    "Off",
                    "عرض",
                    new DateOnly(2026, 10, 1),
                    "Active",
                    null,
                    100m,
                    "EGP",
                    "Unbilled",
                    null,
                    null
                );
            if (valueType == typeof(TrainingGroupDto))
                return new TrainingGroupDto(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    "Off",
                    "عرض",
                    Guid.NewGuid(),
                    "Grp",
                    "مجموعة",
                    null,
                    5,
                    20,
                    0,
                    "Active",
                    null,
                    null
                );
            if (valueType == typeof(AcademyFeesReceivablesResponse))
                return new AcademyFeesReceivablesResponse([], [], 0, 1, 100, DateTime.UtcNow, []);
            if (valueType == typeof(AcademyOperationalMetricsResponse))
                return new AcademyOperationalMetricsResponse(
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    new Dictionary<string, int>(),
                    [],
                    [],
                    [],
                    [],
                    new GroupUtilizationMetricDto(0, 0, 0, 0m, []),
                    new TrialFunnelMetricDto(0, 0, 0, 0, 0, 0, 0m),
                    new FinancialReceivablesSnapshotDto([], DateTime.UtcNow),
                    new MetricFreshnessMetadataDto(
                        DateTime.UtcNow,
                        null,
                        null,
                        host.TenantId,
                        [],
                        new Dictionary<string, string>()
                    )
                );
            if (valueType == typeof(Core.Application.Documents.GeneratedDocumentFile))
                return new Core.Application.Documents.GeneratedDocumentFile(
                    System.Text.Encoding.UTF8.GetBytes("Id\n"),
                    "text/csv",
                    "export.csv"
                );

            return null;
        }

        private static TrainingSessionDto SampleSession() =>
            new(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "Grp",
                "مجموعة",
                Guid.NewGuid(),
                "Off",
                "عرض",
                Guid.NewGuid(),
                DateTime.UtcNow,
                DateTime.UtcNow.AddHours(1),
                "Africa/Cairo",
                null,
                null,
                "AcademyVenue",
                null,
                null,
                null,
                null,
                null,
                "Scheduled",
                null,
                [],
                "v1",
                DateTime.UtcNow,
                null
            );
    }

    private sealed class InMemoryCacheService : ICacheService
    {
        private readonly ConcurrentDictionary<string, object> _store = new(StringComparer.Ordinal);

        public Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
            where T : class =>
            Task.FromResult(_store.TryGetValue(key, out var val) ? val as T : null);

        public Task SetAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class
        {
            _store[key] = value;
            return Task.CompletedTask;
        }

        public Task<bool> TryAddAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class => Task.FromResult(_store.TryAdd(key, value));

        public Task<long> SetMaxAsync(
            string key,
            long value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
        {
            var next = (long)
                _store.AddOrUpdate(key, value, (_, existing) => Math.Max((long)existing, value));
            return Task.FromResult(next);
        }

        public Task<long?> GetLongAsync(string key, CancellationToken ct = default) =>
            Task.FromResult(_store.TryGetValue(key, out var v) && v is long l ? l : (long?)null);

        public Task RemoveAsync(string key, CancellationToken ct = default)
        {
            _store.TryRemove(key, out _);
            return Task.CompletedTask;
        }

        public Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default)
        {
            foreach (
                var k in _store
                    .Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal))
                    .ToList()
            )
            {
                _store.TryRemove(k, out _);
            }
            return Task.CompletedTask;
        }

        public Task<bool> ExistsAsync(string key, CancellationToken ct = default) =>
            Task.FromResult(_store.ContainsKey(key));

        public async Task<T> GetOrCreateAsync<T>(
            string key,
            Func<Task<T>> factory,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class
        {
            if (_store.TryGetValue(key, out var existing) && existing is T typed)
            {
                return typed;
            }
            var created = await factory();
            _store[key] = created;
            return created;
        }
    }
}
