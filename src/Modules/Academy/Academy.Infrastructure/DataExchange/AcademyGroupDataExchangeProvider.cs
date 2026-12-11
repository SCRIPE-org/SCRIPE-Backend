using System.Globalization;
using System.Runtime.CompilerServices;
using Academy.Application.Abstractions;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Infrastructure.Persistence;
using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Microsoft.EntityFrameworkCore;

namespace Academy.Infrastructure.DataExchange;

/// <summary>
/// SCRIPE Data Exchange provider for Academy training groups (<c>academy.group</c>).
/// Child of <c>academy.offering</c>. Enforces <c>Academy.MaxTrainingGroups</c> quota,
/// parent offering tenant/branch scope, encrypted IDs, FLS, and <see cref="CsvFormulaGuard"/>.
/// </summary>
public sealed class AcademyGroupDataExchangeProvider(
    IAcademyRepository<TrainingGroup> groupRepository,
    IAcademyRepository<ProgramOffering> offeringRepository,
    IAcademyUnitOfWork unitOfWork,
    IFeatureChecker featureChecker,
    IOperationalScopeAccessResolver scopeAccessResolver,
    IIdEncryptionService idEncryption,
    IRestrictedFieldsResolver restrictedFieldsResolver,
    AcademyDbContext? dbContext = null
) : IEntityDataExchangeProvider
{
    public string EntityKey => "academy.group";

    public ValueTask<DataExchangeEntityDescriptor> GetDescriptorAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        IReadOnlyList<DataExchangeColumnDescriptor> columns =
        [
            AcademyDataExchangeHelpers.BuildIdColumn(),
            new(
                "OfferingId",
                "Program Offering",
                "عرض البرنامج",
                DataExchangeColumnType.Lookup,
                IsRequired: true,
                IsNullable: false,
                LookupEntityKey: "academy.offering",
                Aliases: ["offering_id", "offering"]
            ),
            new(
                "Code",
                "Group Code",
                "رمز المجموعة",
                DataExchangeColumnType.String,
                IsNaturalKey: true,
                MaxLength: 60,
                Aliases: ["group_code", "code"]
            ),
            new(
                "NameEn",
                "Name (EN)",
                "الاسم (EN)",
                DataExchangeColumnType.String,
                IsRequired: true,
                IsNullable: false,
                MaxLength: 150,
                Aliases: ["name_en", "name"]
            ),
            new(
                "NameAr",
                "Name (AR)",
                "الاسم (AR)",
                DataExchangeColumnType.String,
                IsRequired: true,
                IsNullable: false,
                MaxLength: 150,
                Aliases: ["name_ar"]
            ),
            new(
                "MinCapacity",
                "Minimum Capacity",
                "الحد الأدنى للسعة",
                DataExchangeColumnType.Int,
                MinValue: 1,
                SampleValueEn: "4",
                Aliases: ["min_capacity"]
            ),
            new(
                "MaxCapacity",
                "Maximum Capacity",
                "الحد الأقصى للسعة",
                DataExchangeColumnType.Int,
                IsRequired: true,
                IsNullable: false,
                MinValue: 1,
                SampleValueEn: "16",
                Aliases: ["max_capacity", "capacity"]
            ),
            new(
                "Status",
                "Status",
                "الحالة",
                DataExchangeColumnType.Enum,
                AllowedValues: ["Draft", "Active", "Full", "Closed"],
                SampleValueEn: "Active",
                Aliases: ["status"]
            ),
            new(
                "ScheduleDaysOfWeek",
                "Schedule Days",
                "أيام الجدول",
                DataExchangeColumnType.String,
                MaxLength: 40,
                SampleValueEn: "1,3",
                Aliases: ["schedule_days"]
            ),
            new(
                "ScheduleStartTime",
                "Start Time",
                "وقت البدء",
                DataExchangeColumnType.String,
                MaxLength: 16,
                SampleValueEn: "16:00",
                Aliases: ["start_time"]
            ),
            new(
                "ScheduleEndTime",
                "End Time",
                "وقت الانتهاء",
                DataExchangeColumnType.String,
                MaxLength: 16,
                SampleValueEn: "17:30",
                Aliases: ["end_time"]
            ),
            new(
                "ScheduleTimeZoneId",
                "Time Zone",
                "المنطقة الزمنية",
                DataExchangeColumnType.String,
                MaxLength: 80,
                SampleValueEn: "Asia/Riyadh",
                Aliases: ["timezone", "time_zone_id"]
            ),
            new(
                "ActiveMemberCount",
                "Active Members",
                "عدد الأعضاء النشطين",
                DataExchangeColumnType.Int,
                IsAutoGenerated: true,
                IsMappable: false,
                Direction: DataExchangeFieldDirection.ExportOnly,
                Aliases: ["active_member_count"]
            ),
            AcademyDataExchangeHelpers.BuildCreatedAtColumn(),
            AcademyDataExchangeHelpers.BuildUpdatedAtColumn(),
        ];

        return ValueTask.FromResult(
            new DataExchangeEntityDescriptor(
                EntityKey: EntityKey,
                OwningModule: "Academy",
                DisplayNameEn: "Training Groups",
                DisplayNameAr: "المجموعات التدريبية",
                DescriptionEn: "Import and export Academy training groups within offerings.",
                DescriptionAr: "استيراد وتصدير المجموعات التدريبية.",
                RequiredFeatureKey: "Academy.Enabled",
                ModuleImportFeatureKey: "DataTransfer.Import",
                RequiredImportPermission: "datatransfer.jobs.manage",
                RequiredExportPermission: "datatransfer.jobs.view",
                RequiredCreatePermission: "academy-groups.create",
                RequiredUpdatePermission: "academy-groups.update",
                RequiredViewPermission: "academy-groups.view",
                QuotaResourceType: "Academy.MaxTrainingGroups",
                SupportsBulkAutoCreateLookup: false,
                SupportsIdentityOnboardingModes: false,
                SupportedModes:
                [
                    DataExchangeImportMode.Insert,
                    DataExchangeImportMode.Update,
                    DataExchangeImportMode.Upsert,
                ],
                ParentEntityKeys: ["academy.offering"],
                Columns: columns,
                QuotaFeatureKey: "Academy.MaxTrainingGroups"
            )
        );
    }

    public ValueTask<IReadOnlyList<DataExchangeRowValidationError>> ValidateRowAsync(
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context
    )
    {
        var errors = new List<DataExchangeRowValidationError>();
        if (
            !AcademyDataExchangeHelpers.TryResolveEncryptedOrLookupId(
                row,
                idEncryption,
                "OfferingId",
                out _
            )
        )
        {
            errors.Add(
                new DataExchangeRowValidationError(
                    row.RowNumber,
                    row.SheetName,
                    "OfferingId",
                    "InvalidLookup",
                    "OfferingId must be a valid encrypted identifier or resolved offering."
                )
            );
        }

        if (string.IsNullOrWhiteSpace(AcademyDataExchangeHelpers.GetValue(row.Values, "NameEn")))
        {
            errors.Add(
                new DataExchangeRowValidationError(
                    row.RowNumber,
                    row.SheetName,
                    "NameEn",
                    "Required",
                    "NameEn is required."
                )
            );
        }

        if (string.IsNullOrWhiteSpace(AcademyDataExchangeHelpers.GetValue(row.Values, "NameAr")))
        {
            errors.Add(
                new DataExchangeRowValidationError(
                    row.RowNumber,
                    row.SheetName,
                    "NameAr",
                    "Required",
                    "NameAr is required."
                )
            );
        }

        if (
            !AcademyDataExchangeHelpers.TryParseIntStrict(
                AcademyDataExchangeHelpers.GetValue(row.Values, "MaxCapacity"),
                out var maxCap
            )
            || maxCap < 1
        )
        {
            errors.Add(
                new DataExchangeRowValidationError(
                    row.RowNumber,
                    row.SheetName,
                    "MaxCapacity",
                    "InvalidNumber",
                    "MaxCapacity must be an integer >= 1."
                )
            );
        }

        return ValueTask.FromResult<IReadOnlyList<DataExchangeRowValidationError>>(errors);
    }

    public async ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context
    )
    {
        if (rows.Count == 0)
            return new DataExchangeChunkResult([], 0);

        var outcomes = new List<DataExchangeRowOutcome>(rows.Count);
        var offeringMap = (
            await offeringRepository.FindAsync(
                o => o.TenantId == context.TenantId && !o.IsDeleted,
                context.CancellationToken
            )
        ).ToDictionary(o => o.Id);

        var existingGroups = (
            await groupRepository.FindAsync(
                g => g.TenantId == context.TenantId && !g.IsDeleted,
                context.CancellationToken
            )
        ).ToList();

        var existingByCode = existingGroups
            .Where(g => !string.IsNullOrWhiteSpace(g.Code))
            .ToDictionary(g => g.Code!, StringComparer.OrdinalIgnoreCase);

        var maxGroups = await AcademyDataExchangeHelpers.ResolveNumericQuotaLimitAsync(
            featureChecker,
            context.TenantId,
            "Academy.MaxTrainingGroups",
            context.CancellationToken
        );
        var currentCount = existingGroups.Count;
        var confirmedNew = 0;

        foreach (var row in rows)
        {
            var validation = await ValidateRowAsync(row, context);
            if (validation.Count > 0)
            {
                var first = validation[0];
                outcomes.Add(
                    AcademyDataExchangeHelpers.RejectedOutcome(
                        row,
                        first.ErrorCode,
                        first.ColumnKey,
                        first.ErrorMessage
                    )
                );
                continue;
            }

            AcademyDataExchangeHelpers.TryResolveEncryptedOrLookupId(
                row,
                idEncryption,
                "OfferingId",
                out var offeringId
            );
            if (!offeringMap.TryGetValue(offeringId, out var offering))
            {
                outcomes.Add(
                    AcademyDataExchangeHelpers.RejectedOutcome(
                        row,
                        "OfferingNotFound",
                        "OfferingId",
                        "Referenced ProgramOffering does not exist in this tenant."
                    )
                );
                continue;
            }

            if (
                !await scopeAccessResolver.CanAccessBranchAsync(
                    context.TenantId,
                    offering.BranchId,
                    AcademyDataExchangeHelpers.BranchOverridePermission,
                    context.CancellationToken
                )
            )
            {
                outcomes.Add(
                    AcademyDataExchangeHelpers.RejectedOutcome(
                        row,
                        "BranchScopeDenied",
                        "OfferingId",
                        "Caller is not authorized for the offering's branch."
                    )
                );
                continue;
            }

            var code = AcademyDataExchangeHelpers.GetValue(row.Values, "Code");
            TrainingGroup? existing = null;
            if (!string.IsNullOrWhiteSpace(code))
            {
                existingByCode.TryGetValue(code, out existing);
            }

            if (context.Mode == DataExchangeImportMode.Insert && existing is not null)
            {
                outcomes.Add(
                    AcademyDataExchangeHelpers.RejectedOutcome(
                        row,
                        "DuplicateNaturalKey",
                        "Code",
                        $"TrainingGroup '{code}' already exists."
                    )
                );
                continue;
            }

            if (context.Mode == DataExchangeImportMode.Update && existing is null)
            {
                outcomes.Add(
                    AcademyDataExchangeHelpers.RejectedOutcome(
                        row,
                        "NotFound",
                        "Code",
                        "Target TrainingGroup was not found for update."
                    )
                );
                continue;
            }

            if (existing is not null)
            {
                ApplyColumns(existing, row, offeringId);
                groupRepository.Update(existing);
                outcomes.Add(
                    new DataExchangeRowOutcome(
                        row.RowNumber,
                        true,
                        existing.Id,
                        false,
                        row.ExternalKey,
                        null,
                        null,
                        null
                    )
                );
                continue;
            }

            if (maxGroups >= 0 && currentCount + confirmedNew >= maxGroups)
            {
                outcomes.Add(
                    AcademyDataExchangeHelpers.RejectedOutcome(
                        row,
                        "QuotaExceeded",
                        "Code",
                        $"Academy.MaxTrainingGroups quota ({maxGroups}) reached."
                    )
                );
                continue;
            }

            var group = new TrainingGroup
            {
                Id = Guid.NewGuid(),
                TenantId = context.TenantId,
                OfferingId = offeringId,
                Status = TrainingGroupStatus.Draft,
            };
            ApplyColumns(group, row, offeringId);
            await groupRepository.AddAsync(group, context.CancellationToken);
            if (!string.IsNullOrWhiteSpace(group.Code))
                existingByCode[group.Code] = group;
            confirmedNew++;

            outcomes.Add(
                new DataExchangeRowOutcome(
                    row.RowNumber,
                    true,
                    group.Id,
                    true,
                    row.ExternalKey,
                    null,
                    null,
                    null
                )
            );
        }

        if (outcomes.Any(o => o.Success))
            await unitOfWork.SaveChangesAsync(context.CancellationToken);

        return new DataExchangeChunkResult(outcomes, confirmedNew);
    }

    public async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> ExportRowsAsync(
        DataExchangeExportQuery query,
        [EnumeratorCancellation] CancellationToken ct = default
    )
    {
        var selected = AcademyDataExchangeHelpers.BuildSelectedColumnSet(query);
        var restricted = new HashSet<string>(
            query.RestrictedFields,
            StringComparer.OrdinalIgnoreCase
        );
        foreach (
            var field in await restrictedFieldsResolver.GetRestrictedFieldsAsync(
                "academy-groups",
                ct
            )
        )
        {
            restricted.Add(field);
        }

        var maxRows = Math.Max(1, query.MaxRows);
        var emitted = 0;

        if (dbContext is not null)
        {
            const int batchSize = 500;
            var offeringCache = new Dictionary<Guid, ProgramOffering>();
            var branchAccessCache = new Dictionary<Guid, bool>();
            DateTime? lastCreatedAt = null;
            Guid? lastId = null;

            while (emitted < maxRows)
            {
                if (ct.IsCancellationRequested)
                    yield break;

                var baseQuery = dbContext
                    .TrainingGroups.AsNoTracking()
                    .Where(g => g.TenantId == query.TenantId && !g.IsDeleted);

                if (lastCreatedAt.HasValue && lastId.HasValue)
                {
                    var cursorCreatedAt = lastCreatedAt.Value;
                    var cursorId = lastId.Value;
                    baseQuery = baseQuery.Where(g =>
                        g.CreatedAt < cursorCreatedAt
                        || (g.CreatedAt == cursorCreatedAt && g.Id.CompareTo(cursorId) > 0)
                    );
                }

                var batch = await baseQuery
                    .OrderByDescending(g => g.CreatedAt)
                    .ThenBy(g => g.Id)
                    .Take(batchSize)
                    .ToListAsync(ct);

                if (batch.Count == 0)
                    yield break;

                var missingOfferingIds = batch
                    .Select(g => g.OfferingId)
                    .Where(id => !offeringCache.ContainsKey(id))
                    .Distinct()
                    .ToList();

                if (missingOfferingIds.Count > 0)
                {
                    var loadedOfferings = await dbContext
                        .Offerings.AsNoTracking()
                        .Where(o =>
                            o.TenantId == query.TenantId
                            && !o.IsDeleted
                            && missingOfferingIds.Contains(o.Id)
                        )
                        .ToListAsync(ct);

                    foreach (var off in loadedOfferings)
                        offeringCache[off.Id] = off;

                    await AcademyDataExchangeHelpers.PopulateBranchAccessCacheAsync(
                        scopeAccessResolver,
                        query.TenantId,
                        loadedOfferings.Select(o => (Guid?)o.BranchId),
                        branchAccessCache,
                        ct
                    );
                }

                foreach (var group in batch)
                {
                    if (ct.IsCancellationRequested || emitted >= maxRows)
                        yield break;

                    if (!offeringCache.TryGetValue(group.OfferingId, out var offering))
                        continue;
                    if (
                        !AcademyDataExchangeHelpers.IsBranchPermitted(
                            offering.BranchId,
                            branchAccessCache
                        )
                    )
                        continue;

                    emitted++;
                    yield return BuildExportRow(group, query, selected, restricted);
                }

                var last = batch[^1];
                lastCreatedAt = last.CreatedAt;
                lastId = last.Id;

                if (batch.Count < batchSize)
                    yield break;
            }

            yield break;
        }

        var offeringMap = (
            await offeringRepository.FindAsync(
                o => o.TenantId == query.TenantId && !o.IsDeleted,
                ct
            )
        ).ToDictionary(o => o.Id);

        var rows = (
            await groupRepository.FindAsync(g => g.TenantId == query.TenantId && !g.IsDeleted, ct)
        )
            .OrderBy(g => g.NameEn, StringComparer.OrdinalIgnoreCase)
            .ThenBy(g => g.Id)
            .ToList();

        var allowedBranches = await AcademyDataExchangeHelpers.ResolveAccessibleBranchSetAsync(
            scopeAccessResolver,
            query.TenantId,
            offeringMap.Values.Select(o => (Guid?)o.BranchId),
            ct
        );

        foreach (var group in rows)
        {
            if (ct.IsCancellationRequested || emitted >= maxRows)
                yield break;

            if (!offeringMap.TryGetValue(group.OfferingId, out var offering))
                continue;
            if (!AcademyDataExchangeHelpers.IsBranchPermitted(offering.BranchId, allowedBranches))
                continue;

            emitted++;
            yield return BuildExportRow(group, query, selected, restricted);
        }
    }

    private Dictionary<string, string?> BuildExportRow(
        TrainingGroup group,
        DataExchangeExportQuery query,
        IReadOnlySet<string>? selected,
        IReadOnlySet<string> restricted
    )
    {
        var dict = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        AcademyDataExchangeHelpers.AddTransientEntityIdIfCustomFieldsRequested(
            dict,
            query,
            group.Id
        );
        AcademyDataExchangeHelpers.TryAddEncryptedIdColumn(
            dict,
            selected,
            restricted,
            idEncryption,
            "Id",
            group.Id
        );
        AcademyDataExchangeHelpers.TryAddEncryptedIdColumn(
            dict,
            selected,
            restricted,
            idEncryption,
            "OfferingId",
            group.OfferingId
        );
        AcademyDataExchangeHelpers.TryAddColumn(dict, selected, restricted, "Code", group.Code);
        AcademyDataExchangeHelpers.TryAddColumn(dict, selected, restricted, "NameEn", group.NameEn);
        AcademyDataExchangeHelpers.TryAddColumn(dict, selected, restricted, "NameAr", group.NameAr);
        AcademyDataExchangeHelpers.TryAddColumn(
            dict,
            selected,
            restricted,
            "MinCapacity",
            group.MinCapacity.ToString(CultureInfo.InvariantCulture)
        );
        AcademyDataExchangeHelpers.TryAddColumn(
            dict,
            selected,
            restricted,
            "MaxCapacity",
            group.MaxCapacity.ToString(CultureInfo.InvariantCulture)
        );
        AcademyDataExchangeHelpers.TryAddColumn(
            dict,
            selected,
            restricted,
            "Status",
            group.Status.ToString()
        );
        AcademyDataExchangeHelpers.TryAddColumn(
            dict,
            selected,
            restricted,
            "ScheduleDaysOfWeek",
            group.ScheduleDaysOfWeek
        );
        AcademyDataExchangeHelpers.TryAddColumn(
            dict,
            selected,
            restricted,
            "ScheduleStartTime",
            group.ScheduleStartTime
        );
        AcademyDataExchangeHelpers.TryAddColumn(
            dict,
            selected,
            restricted,
            "ScheduleEndTime",
            group.ScheduleEndTime
        );
        AcademyDataExchangeHelpers.TryAddColumn(
            dict,
            selected,
            restricted,
            "ScheduleTimeZoneId",
            group.ScheduleTimeZoneId
        );
        AcademyDataExchangeHelpers.TryAddColumn(
            dict,
            selected,
            restricted,
            "ActiveMemberCount",
            group.ActiveMemberCount.ToString(CultureInfo.InvariantCulture)
        );
        AcademyDataExchangeHelpers.AddAuditTimestampColumns(
            dict,
            selected,
            restricted,
            group.CreatedAt,
            group.ModifiedAt
        );
        return dict;
    }

    public async ValueTask<int> GetCurrentUsageCountAsync(
        Guid tenantId,
        CancellationToken ct = default
    ) => await groupRepository.CountAsync(g => g.TenantId == tenantId && !g.IsDeleted, ct);

    private static void ApplyColumns(
        TrainingGroup target,
        DataExchangeRowPayload row,
        Guid offeringId
    )
    {
        target.OfferingId = offeringId;
        target.Code = AcademyDataExchangeHelpers.GetValue(row.Values, "Code") ?? target.Code;
        target.NameEn = AcademyDataExchangeHelpers.GetValue(row.Values, "NameEn") ?? target.NameEn;
        target.NameAr = AcademyDataExchangeHelpers.GetValue(row.Values, "NameAr") ?? target.NameAr;

        if (
            AcademyDataExchangeHelpers.TryParseIntStrict(
                AcademyDataExchangeHelpers.GetValue(row.Values, "MinCapacity"),
                out var minCap
            )
            && minCap >= 1
        )
        {
            target.MinCapacity = minCap;
        }

        if (
            AcademyDataExchangeHelpers.TryParseIntStrict(
                AcademyDataExchangeHelpers.GetValue(row.Values, "MaxCapacity"),
                out var maxCap
            )
            && maxCap >= 1
        )
        {
            target.MaxCapacity = maxCap;
        }

        if (
            AcademyDataExchangeHelpers.TryResolveEnum<TrainingGroupStatus>(
                AcademyDataExchangeHelpers.GetValue(row.Values, "Status"),
                out var status
            )
        )
        {
            target.Status = status;
        }

        target.ScheduleDaysOfWeek = AcademyDataExchangeHelpers.GetValue(
            row.Values,
            "ScheduleDaysOfWeek"
        ) ?? target.ScheduleDaysOfWeek;
        target.ScheduleStartTime = AcademyDataExchangeHelpers.GetValue(
            row.Values,
            "ScheduleStartTime"
        ) ?? target.ScheduleStartTime;
        target.ScheduleEndTime = AcademyDataExchangeHelpers.GetValue(row.Values, "ScheduleEndTime")
            ?? target.ScheduleEndTime;
        target.ScheduleTimeZoneId = AcademyDataExchangeHelpers.GetValue(
            row.Values,
            "ScheduleTimeZoneId"
        ) ?? target.ScheduleTimeZoneId;
    }
}
