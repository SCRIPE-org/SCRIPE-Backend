using Academy.Application.Security;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.Security;
using NSubstitute;

namespace Academy.Application.Tests;

internal static class AcademyTestDoubles
{
    public static IFeatureChecker EnabledFeatures()
    {
        var checker = Substitute.For<IFeatureChecker>();
        checker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        checker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);
        return checker;
    }

    public static IOperationalScopeAccessResolver AllowAllBranches()
    {
        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        resolver
            .CanAccessBranchAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        resolver
            .GetAccessibleBranchIdsAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => Task.FromResult(ci.ArgAt<IReadOnlyCollection<Guid>>(1)));
        return resolver;
    }

    public static IOperationalScopeAccessResolver SingleBranchScope(params Guid[] allowedBranchIds)
    {
        var allowed = allowedBranchIds.ToHashSet();
        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        resolver
            .CanAccessBranchAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => Task.FromResult(allowed.Contains(ci.ArgAt<Guid>(1))));
        resolver
            .GetAccessibleBranchIdsAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                Task.FromResult<IReadOnlyCollection<Guid>>(
                    ci.ArgAt<IReadOnlyCollection<Guid>>(1).Where(allowed.Contains).ToList()
                )
            );
        return resolver;
    }

    public static IAcademyAssignmentScopeGuard UnrestrictedScopeGuard()
    {
        var guard = Substitute.For<IAcademyAssignmentScopeGuard>();
        guard.IsAssignmentRestricted(Arg.Any<string>(), Arg.Any<string?>()).Returns(false);
        guard
            .IsAssignedCoachForGroupAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        guard
            .IsAssignedCoachForSessionAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        guard
            .IsAssignedCoachForAthleteAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        guard
            .IsAssignedCoachForEnrollmentAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        guard
            .IsAssignedCoachForTrialAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        return guard;
    }

    public static IIdEncryptionService PassthroughIdEncryption()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.ArgAt<Guid>(0):N}");
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var raw = ci.ArgAt<string>(0);
                if (string.IsNullOrWhiteSpace(raw))
                    return null;
                if (
                    raw.StartsWith("enc-", StringComparison.Ordinal)
                    && Guid.TryParse(raw[4..], out var parsed)
                )
                    return parsed;
                return Guid.TryParse(raw, out var plain) ? plain : null;
            });
        return enc;
    }

    public static ITenantInfoResolver DefaultTenantInfoResolver()
    {
        var resolver = Substitute.For<ITenantInfoResolver>();
        resolver
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ci => new TenantBasicInfo(ci.ArgAt<Guid>(0), "Test Academy", "TEST"));
        return resolver;
    }

    public static IRestrictedFieldsResolver UnrestrictedFieldsResolver()
    {
        var resolver = Substitute.For<IRestrictedFieldsResolver>();
        resolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        return resolver;
    }

    public static IContextualFieldRestrictionEvaluator NoOpContextualEvaluator()
    {
        var evaluator = Substitute.For<IContextualFieldRestrictionEvaluator>();
        evaluator.CanEvaluate(Arg.Any<FieldRestrictionContext>()).Returns(false);
        evaluator
            .GetRestrictedFieldsAsync(
                Arg.Any<FieldRestrictionContext>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
                Task.FromResult<IReadOnlySet<string>>(
                    new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                )
            );
        return evaluator;
    }

    public static ISportsCoreContract DefaultSportsContract()
    {
        var sports = Substitute.For<ISportsCoreContract>();
        sports
            .GetActiveSportsAsync(Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(Result.Success<IReadOnlyList<SportDto>>(Array.Empty<SportDto>()))
            );
        sports
            .GetSportByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                Task.FromResult(
                    Result.Success<SportDto?>(
                        new SportDto(ci.ArgAt<Guid>(0), "SPORT", "Sport", "رياضة", null, null, true)
                    )
                )
            );
        sports
            .GetDisciplinesBySportAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    Result.Success<IReadOnlyList<DisciplineDto>>(Array.Empty<DisciplineDto>())
                )
            );
        sports
            .GetOrCreateAthleteProfileAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                Task.FromResult(
                    Result.Success(
                        new AthleteProfileDto(
                            Guid.NewGuid(),
                            ci.ArgAt<Guid>(1),
                            ci.ArgAt<Guid>(0),
                            true,
                            Array.Empty<AthleteSportParticipationDto>()
                        )
                    )
                )
            );
        sports
            .AddSportParticipationAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid?>(),
                Arg.Any<string?>(),
                Arg.Any<DateOnly>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                Task.FromResult(
                    Result.Success(
                        new AthleteSportParticipationDto(
                            Guid.NewGuid(),
                            ci.ArgAt<Guid>(1),
                            ci.ArgAt<Guid>(2),
                            "Sport",
                            "رياضة",
                            ci.ArgAt<Guid?>(3),
                            null,
                            null,
                            ci.ArgAt<string?>(4),
                            ci.ArgAt<DateOnly>(5),
                            true
                        )
                    )
                )
            );
        sports
            .EndSportParticipationAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult(Result.Success(true)));
        sports
            .GetAthleteParticipationsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    Result.Success<IReadOnlyList<AthleteSportParticipationDto>>(
                        Array.Empty<AthleteSportParticipationDto>()
                    )
                )
            );
        sports
            .GetAthleteParticipationsAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Task.FromResult(
                    Result.Success<IReadOnlyList<AthleteSportParticipationDto>>(
                        Array.Empty<AthleteSportParticipationDto>()
                    )
                )
            );
        sports
            .GetCoachProfilesAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(
                    Result.Success<IReadOnlyList<CoachSportProfileDto>>(
                        Array.Empty<CoachSportProfileDto>()
                    )
                )
            );
        sports
            .IsCoachQualifiedForSportAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult(Result.Success(true)));
        return sports;
    }
}
