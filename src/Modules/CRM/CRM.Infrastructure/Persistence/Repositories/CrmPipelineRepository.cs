using Core.Domain.Specifications;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of ICrmPipelineRepository.
/// </summary>
public class CrmPipelineRepository : Repository<CrmPipeline, Guid>, ICrmPipelineRepository
{
    private readonly CRMDbContext _context;
    private bool _schemaEnsured;

    /// <summary>
    /// Initializes a new instance of the <see cref="CrmPipelineRepository"/> class.
    /// </summary>
    public CrmPipelineRepository(CRMDbContext context)
        : base(context)
    {
        _context = context;
    }

    /// <summary>
    /// Retrieves the tenant's default commercial pipeline with its ordered stages.
    /// </summary>
    public async Task<CrmPipeline?> GetDefaultPipelineAsync(CancellationToken ct = default)
    {
        await EnsurePipelineColumnsIfNeededAsync(ct);
        var activeDeal = await _context.Pipelines
            .Include(p => p.Stages)
            .Include(p => p.Transitions)
                .ThenInclude(t => t.Rules)
            .Where(new NotDeletedSpec<CrmPipeline>())
            .FirstOrDefaultAsync(p => p.EntityType == "deal" && p.IsDefault, ct);

        if (activeDeal != null)
        {
            if (EnsureCanonicalDefaultStageMetadata(activeDeal))
            {
                await _context.SaveChangesAsync(ct);
            }
            return activeDeal;
        }

        var fallbackDefault = await _context.Pipelines
            .Include(p => p.Stages)
            .Include(p => p.Transitions)
                .ThenInclude(t => t.Rules)
            .Where(new NotDeletedSpec<CrmPipeline>())
            .FirstOrDefaultAsync(p => p.Key == "default", ct);

        if (fallbackDefault != null && EnsureCanonicalDefaultStageMetadata(fallbackDefault))
        {
            await _context.SaveChangesAsync(ct);
        }

        return fallbackDefault;
    }

    /// <summary>
    /// Ensures that the default commercial pipeline stages have canonical win probabilities (10%, 25%, 50%, 75%, 90%)
    /// and SLA target days (7, 10, 14, 14, 21) when previously seeded with null or uniform 50% fallbacks.
    /// </summary>
    public static bool EnsureCanonicalDefaultStageMetadata(CrmPipeline pipeline)
    {
        if (!string.Equals(pipeline.Key, "default", StringComparison.OrdinalIgnoreCase) || pipeline.Stages.Count == 0)
        {
            return false;
        }

        var canonical = new Dictionary<string, (int Prob, int Sla, string Cat, string? ReqJson)>(StringComparer.OrdinalIgnoreCase)
        {
            ["default.discovery"] = (10, 7, "todo", null),
            ["default.qualification"] = (25, 10, "in_progress", null),
            ["default.solution_fit"] = (50, 14, "in_progress", "[\"solutionFitConfirmed\"]"),
            ["default.proposal"] = (75, 14, "in_progress", "[\"partyId\",\"estimatedAmount\"]"),
            ["default.negotiation"] = (90, 21, "in_progress", "[\"partyId\",\"targetCloseDate\"]"),
            ["default.closed_won"] = (100, 0, "done", null),
            ["terminal-won"] = (100, 0, "done", null),
            ["default.closed_lost"] = (0, 0, "lost", null),
            ["terminal-lost"] = (0, 0, "lost", null)
        };

        var activeStages = pipeline.Stages
            .Where(s => canonical.ContainsKey(s.StageKey) && !s.StageKey.Contains("won", StringComparison.OrdinalIgnoreCase) && !s.StageKey.Contains("lost", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var allUniform50OrNull = activeStages.Count >= 3 && activeStages.All(s => !s.ProbabilityPercent.HasValue || s.ProbabilityPercent.Value == 50);

        var modified = false;
        foreach (var stage in pipeline.Stages)
        {
            if (!canonical.TryGetValue(stage.StageKey, out var meta))
            {
                continue;
            }

            if (!stage.ProbabilityPercent.HasValue || (allUniform50OrNull && stage.ProbabilityPercent.Value != meta.Prob))
            {
                stage.ProbabilityPercent = meta.Prob;
                modified = true;
            }

            if (!stage.SlaTargetDays.HasValue || (meta.Sla > 0 && stage.SlaTargetDays.Value <= 0))
            {
                stage.SlaTargetDays = meta.Sla;
                modified = true;
            }

            if (string.IsNullOrWhiteSpace(stage.StatusCategory))
            {
                stage.StatusCategory = meta.Cat;
                modified = true;
            }

            if (string.IsNullOrWhiteSpace(stage.RequiredExitFieldsJson) && meta.ReqJson != null)
            {
                stage.RequiredExitFieldsJson = meta.ReqJson;
                modified = true;
            }
        }

        return modified;
    }

    /// <summary>
    /// Retrieves a commercial pipeline by ID with its stages.
    /// </summary>
    public async Task<CrmPipeline?> GetByIdWithStagesAsync(Guid id, CancellationToken ct = default)
    {
        await EnsurePipelineColumnsIfNeededAsync(ct);
        return await _context.Pipelines
            .Include(p => p.Stages)
            .Include(p => p.Transitions)
                .ThenInclude(t => t.Rules)
            .Where(new NotDeletedSpec<CrmPipeline>())
            .FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    /// <summary>
    /// Retrieves a commercial pipeline by logical key with its stages, transitions, and rules.
    /// </summary>
    public async Task<CrmPipeline?> GetByKeyWithStagesAsync(string key, CancellationToken ct = default)
    {
        await EnsurePipelineColumnsIfNeededAsync(ct);
        return await _context.Pipelines
            .Include(p => p.Stages)
            .Include(p => p.Transitions)
                .ThenInclude(t => t.Rules)
            .Where(new NotDeletedSpec<CrmPipeline>())
            .FirstOrDefaultAsync(p => p.Key == key, ct);
    }

    /// <summary>
    /// Retrieves the active default pipeline for the specified entity type ("deal" or "lead").
    /// </summary>
    public async Task<CrmPipeline?> GetActivePipelineAsync(string entityType, CancellationToken ct = default)
    {
        await EnsurePipelineColumnsIfNeededAsync(ct);
        var normalizedType = string.Equals(entityType, "lead", StringComparison.OrdinalIgnoreCase) ? "lead" : "deal";
        var active = await _context.Pipelines
            .Include(p => p.Stages)
            .Include(p => p.Transitions)
                .ThenInclude(t => t.Rules)
            .Where(new NotDeletedSpec<CrmPipeline>())
            .FirstOrDefaultAsync(p => p.EntityType == normalizedType && p.IsDefault, ct);

        if (active != null)
        {
            return active;
        }

        if (normalizedType == "deal")
        {
            return await EnsureDefaultPipelineAsync(ct);
        }

        var all = await GetAllPipelinesAsync(ct);
        return all.FirstOrDefault(p => p.EntityType == "lead" && p.IsDefault)
               ?? all.FirstOrDefault(p => p.EntityType == "lead");
    }

    /// <summary>
    /// Retrieves all Deal and Lead pipelines for the ambient tenant, seeding the 8 canonical workflows if missing.
    /// </summary>
    public async Task<IReadOnlyList<CrmPipeline>> GetAllPipelinesAsync(CancellationToken ct = default)
    {
        await EnsurePipelineColumnsIfNeededAsync(ct);
        await EnsureDefaultPipelineAsync(ct);

        var existingList = await _context.Pipelines
            .Include(p => p.Stages)
            .Include(p => p.Transitions)
                .ThenInclude(t => t.Rules)
            .Where(new NotDeletedSpec<CrmPipeline>())
            .ToListAsync(ct);

        var existingKeys = existingList.Select(p => p.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var seededNew = false;
        var resolvedTenantId = existingList.FirstOrDefault(p => p.TenantId.HasValue && p.TenantId.Value != Guid.Empty)?.TenantId
                               ?? await _context.Pipelines.IgnoreQueryFilters().Where(p => p.TenantId != null).Select(p => p.TenantId).FirstOrDefaultAsync(ct)
                               ?? DevSeedConstants.AhlyTenantId;

        var defaultPipeline = existingList.FirstOrDefault(p => string.Equals(p.Key, "default", StringComparison.OrdinalIgnoreCase));
        if (defaultPipeline != null)
        {
            if (string.IsNullOrWhiteSpace(defaultPipeline.TransitionsJson))
            {
                defaultPipeline.TransitionsJson = BuildDefaultDealPipelineTransitionsJson();
                seededNew = true;
            }
            if (EnsureCanonicalDefaultStageMetadata(defaultPipeline))
            {
                seededNew = true;
            }
        }

        foreach (var seed in BuildSeedWorkflowCatalog(resolvedTenantId))
        {
            if (!existingKeys.Contains(seed.Key))
            {
                _context.Pipelines.Add(seed);
                existingList.Add(seed);
                seededNew = true;
            }
        }

        if (seededNew)
        {
            await _context.SaveChangesAsync(ct);
        }

        return existingList
            .OrderBy(p => p.EntityType)
            .ThenByDescending(p => p.IsDefault)
            .ThenBy(p => p.Key)
            .ToList();
    }

    /// <summary>
    /// Atomically migrates all Deal or Lead records currently in oldStageKey to replacementStage.
    /// </summary>
    public async Task<int> ReplaceStageInRecordsAsync(
        string entityType,
        string oldStageKey,
        CrmPipelineStage replacementStage,
        CancellationToken ct = default)
    {
        var normalizedType = string.Equals(entityType, "lead", StringComparison.OrdinalIgnoreCase) ? "lead" : "deal";
        var trimmedOld = oldStageKey.Trim();
        var utcNow = DateTime.UtcNow;

        if (normalizedType == "lead")
        {
            var leads = await _context.Leads
                .Where(new NotDeletedSpec<CrmLead>())
                .Where(l => l.StageKey == trimmedOld)
                .ToListAsync(ct);

            foreach (var lead in leads)
            {
                lead.MoveWorkflowStage(
                    replacementStage.StageKey,
                    replacementStage.StatusCategory ?? "in_progress",
                    replacementStage.LabelEn,
                    replacementStage.LabelAr ?? replacementStage.LabelEn,
                    replacementStage.PipelineId,
                    replacementStage.Id);
            }


            return leads.Count;
        }
        else
        {
            var deals = await _context.Opportunities
                .Where(new NotDeletedSpec<CrmOpportunity>())
                .Where(o => o.StageKey == trimmedOld)
                .ToListAsync(ct);

            foreach (var deal in deals)
            {
                deal.MoveStage(
                    replacementStage.Id,
                    replacementStage.StageKey,
                    replacementStage.LabelEn,
                    replacementStage.LabelAr,
                    1);
            }

            return deals.Count;
        }
    }

    /// <summary>
    /// Ensures the tenant's default commercial pipeline exists, creating and persisting it if absent.
    /// </summary>
    public async Task<CrmPipeline> EnsureDefaultPipelineAsync(CancellationToken ct = default)
    {
        var existing = await GetDefaultPipelineAsync(ct);
        if (existing != null)
        {
            return existing;
        }

        var resolvedTenantId = await _context.Pipelines.IgnoreQueryFilters().Where(p => p.TenantId != null).Select(p => p.TenantId).FirstOrDefaultAsync(ct)
                               ?? DevSeedConstants.AhlyTenantId;
        var pipelineId = Guid.NewGuid();
        var pipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = resolvedTenantId,
            Key = "default",
            NameEn = "Standard Commercial Pipeline",
            NameAr = "مسار الصفقات القياسي",
            EntityType = "deal",
            IsDefault = true,
            TransitionsJson = BuildDefaultDealPipelineTransitionsJson()
        };

        var stages = new List<CrmPipelineStage>
        {
            new() { Id = Guid.NewGuid(), TenantId = resolvedTenantId, PipelineId = pipelineId, StageKey = "default.discovery", SortOrder = 1, LabelEn = "Discovery", LabelAr = "الاستكشاف", ProbabilityPercent = 10, StatusCategory = "todo", SlaTargetDays = 7 },
            new() { Id = Guid.NewGuid(), TenantId = resolvedTenantId, PipelineId = pipelineId, StageKey = "default.qualification", SortOrder = 2, LabelEn = "Qualification", LabelAr = "التأهيل", ProbabilityPercent = 25, StatusCategory = "in_progress", SlaTargetDays = 10 },
            new() { Id = Guid.NewGuid(), TenantId = resolvedTenantId, PipelineId = pipelineId, StageKey = "default.solution_fit", SortOrder = 3, LabelEn = "Solution Fit", LabelAr = "ملاءمة الحل", ProbabilityPercent = 50, StatusCategory = "in_progress", SlaTargetDays = 14, RequiredExitFieldsJson = "[\"solutionFitConfirmed\"]" },
            new() { Id = Guid.NewGuid(), TenantId = resolvedTenantId, PipelineId = pipelineId, StageKey = "default.proposal", SortOrder = 4, LabelEn = "Proposal", LabelAr = "تقديم العرض", ProbabilityPercent = 75, StatusCategory = "in_progress", SlaTargetDays = 14, RequiredExitFieldsJson = "[\"partyId\",\"estimatedAmount\"]" },
            new() { Id = Guid.NewGuid(), TenantId = resolvedTenantId, PipelineId = pipelineId, StageKey = "default.negotiation", SortOrder = 5, LabelEn = "Negotiation", LabelAr = "التفاوض", ProbabilityPercent = 90, StatusCategory = "in_progress", SlaTargetDays = 21, RequiredExitFieldsJson = "[\"partyId\",\"targetCloseDate\"]" }
        };

        pipeline.Stages = stages;
        _context.Pipelines.Add(pipeline);
        await _context.SaveChangesAsync(ct);

        return pipeline;
    }

    public static string BuildDefaultDealPipelineTransitionsJson()
    {
        var items = new object[]
        {
            new { id = "tr-deal-disc-qual", nameEn = "Qualify Deal", nameAr = "تأهيل الصفقة", fromStageKey = "default.discovery", fromStageKeys = new[] { "default.discovery" }, toStageKey = "default.qualification", direction = "forward", domainEventKey = "DealQualifiedEvent", rules = new { allowRollback = true, requiredPermission = (string?)null, blockIfLinkedDealProgressed = false, promptForComment = false, promptFields = Array.Empty<string>(), requireVerifiedParty = false, requireEstimatedAmountPositive = false, requireTargetCloseDate = false, requiredFieldKeys = Array.Empty<string>(), triggerDealConversion = false, autoCreateWorkTask = false } },
            new { id = "tr-deal-qual-disc", nameEn = "Return to Discovery", nameAr = "إرجاع للاستكشاف", fromStageKey = "default.qualification", fromStageKeys = new[] { "default.qualification" }, toStageKey = "default.discovery", direction = "backward", domainEventKey = "DealReturnedEvent", rules = new { allowRollback = true, requiredPermission = (string?)null, blockIfLinkedDealProgressed = false, promptForComment = true, promptFields = Array.Empty<string>(), requireVerifiedParty = false, requireEstimatedAmountPositive = false, requireTargetCloseDate = false, requiredFieldKeys = Array.Empty<string>(), triggerDealConversion = false, autoCreateWorkTask = false } },
            new { id = "tr-deal-qual-sol", nameEn = "Confirm Solution Fit", nameAr = "تأكيد ملاءمة الحل", fromStageKey = "default.qualification", fromStageKeys = new[] { "default.qualification" }, toStageKey = "default.solution_fit", direction = "forward", domainEventKey = "SolutionFitConfirmedEvent", rules = new { allowRollback = true, requiredPermission = (string?)null, blockIfLinkedDealProgressed = false, promptForComment = false, promptFields = Array.Empty<string>(), requireVerifiedParty = false, requireEstimatedAmountPositive = false, requireTargetCloseDate = false, requiredFieldKeys = new[] { "solutionFitConfirmed" }, triggerDealConversion = false, autoCreateWorkTask = false } },
            new { id = "tr-deal-sol-prop", nameEn = "Submit Proposal", nameAr = "تقديم عرض السعر", fromStageKey = "default.solution_fit", fromStageKeys = new[] { "default.solution_fit" }, toStageKey = "default.proposal", direction = "forward", domainEventKey = "ProposalSubmittedEvent", rules = new { allowRollback = true, requiredPermission = (string?)null, blockIfLinkedDealProgressed = false, promptForComment = false, promptFields = Array.Empty<string>(), requireVerifiedParty = true, requireEstimatedAmountPositive = true, requireTargetCloseDate = false, requiredFieldKeys = new[] { "partyId", "estimatedAmount" }, triggerDealConversion = false, autoCreateWorkTask = true } },
            new { id = "tr-deal-prop-neg", nameEn = "Enter Negotiation", nameAr = "بدء التفاوض", fromStageKey = "default.proposal", fromStageKeys = new[] { "default.proposal" }, toStageKey = "default.negotiation", direction = "forward", domainEventKey = "NegotiationStartedEvent", rules = new { allowRollback = true, requiredPermission = (string?)null, blockIfLinkedDealProgressed = false, promptForComment = false, promptFields = Array.Empty<string>(), requireVerifiedParty = true, requireEstimatedAmountPositive = true, requireTargetCloseDate = true, requiredFieldKeys = new[] { "partyId", "targetCloseDate" }, triggerDealConversion = false, autoCreateWorkTask = false } },
            new { id = "tr-deal-neg-prop", nameEn = "Revise Proposal", nameAr = "مراجعة العرض", fromStageKey = "default.negotiation", fromStageKeys = new[] { "default.negotiation" }, toStageKey = "default.proposal", direction = "backward", domainEventKey = "ProposalRevisedEvent", rules = new { allowRollback = true, requiredPermission = (string?)null, blockIfLinkedDealProgressed = false, promptForComment = true, promptFields = Array.Empty<string>(), requireVerifiedParty = true, requireEstimatedAmountPositive = true, requireTargetCloseDate = false, requiredFieldKeys = new[] { "partyId" }, triggerDealConversion = false, autoCreateWorkTask = false } }
        };
        return System.Text.Json.JsonSerializer.Serialize(items);
    }

    /// <summary>
    /// Builds the canonical Deal and Lead workflow catalog for a tenant.
    /// </summary>
    public static IReadOnlyList<CrmPipeline> BuildSeedWorkflowCatalog(Guid? tenantId = null)
    {
        CrmPipeline CreateSeed(
            string key,
            string entityType,
            bool isDefault,
            string nameEn,
            string nameAr,
            (string stageKey, int order, string labelEn, string labelAr, int prob, string cat, bool triggerConv, string? reqJson)[] stages,
            (string fromKey, string toKey, string dir, string nameEn, string nameAr)[] transitions)
        {
            var pId = Guid.NewGuid();
            var p = new CrmPipeline
            {
                Id = pId,
                Key = key,
                EntityType = entityType,
                IsDefault = isDefault,
                NameEn = nameEn,
                NameAr = nameAr,
                Version = 1
            };
            if (tenantId.HasValue && tenantId.Value != Guid.Empty)
            {
                p.TenantId = tenantId.Value;
            }
            foreach (var s in stages)
            {
                var stg = new CrmPipelineStage
                {
                    Id = Guid.NewGuid(),
                    PipelineId = pId,
                    StageKey = s.stageKey,
                    SortOrder = s.order,
                    LabelEn = s.labelEn,
                    LabelAr = s.labelAr,
                    ProbabilityPercent = s.prob,
                    StatusCategory = s.cat,
                    TriggerDealConversion = s.triggerConv,
                    RequiredExitFieldsJson = s.reqJson
                };
                if (tenantId.HasValue && tenantId.Value != Guid.Empty)
                {
                    stg.TenantId = tenantId.Value;
                }
                p.Stages.Add(stg);
            }
            var trJsonItems = new List<object>();
            foreach (var tr in transitions)
            {
                var trId = Guid.NewGuid();
                var relTr = new CrmPipelineTransition
                {
                    Id = trId,
                    PipelineId = pId,
                    NameEn = tr.nameEn,
                    NameAr = tr.nameAr,
                    FromStageKeysJson = System.Text.Json.JsonSerializer.Serialize(new[] { tr.fromKey }),
                    ToStageKey = tr.toKey,
                    Direction = tr.dir,
                    DomainEventKey = "GenericEvent"
                };
                if (tenantId.HasValue && tenantId.Value != Guid.Empty)
                {
                    relTr.TenantId = tenantId.Value;
                }
                p.Transitions.Add(relTr);
                trJsonItems.Add(new
                {
                    id = $"tr-{key}-{tr.fromKey}-{tr.toKey}",
                    nameEn = tr.nameEn,
                    nameAr = tr.nameAr,
                    fromStageKey = tr.fromKey,
                    fromStageKeys = new[] { tr.fromKey },
                    toStageKey = tr.toKey,
                    direction = tr.dir,
                    rules = new
                    {
                        allowRollback = true,
                        requiredPermission = (string?)null,
                        blockIfLinkedDealProgressed = false,
                        promptForComment = tr.dir == "backward",
                        promptFields = Array.Empty<string>(),
                        requireVerifiedParty = false,
                        requireEstimatedAmountPositive = false,
                        requireTargetCloseDate = false,
                        requiredFieldKeys = Array.Empty<string>(),
                        triggerDealConversion = false,
                        autoCreateWorkTask = false
                    }
                });
            }
            p.TransitionsJson = System.Text.Json.JsonSerializer.Serialize(trJsonItems);
            return p;
        }

        return new List<CrmPipeline>
        {
            CreateSeed(
                "deal.fast_track", "deal", false,
                "2-Stage Fast-Track Deal Flow", "مسار الصفقات السريع (مرحلتان)",
                new (string, int, string, string, int, string, bool, string?)[]
                {
                    ("default.discovery", 1, "Pitch & Qualification", "العرض والتأهيل", 35, "todo", false, "[\"estimatedAmount\"]"),
                    ("default.proposal", 2, "Contract Closing", "إغلاق العقد", 85, "in_progress", false, "[\"partyId\",\"targetCloseDate\"]")
                },
                new[]
                {
                    ("default.discovery", "default.proposal", "forward", "Advance to Closing", "الانتقال للإغلاق"),
                    ("default.proposal", "default.discovery", "backward", "Return to Pitch", "إرجاع للعرض")
                }),

            CreateSeed(
                "deal.sports_sponsorship", "deal", false,
                "Sports Brand Sponsorship & Naming Rights", "مسار الرعايات الرياضية وحقوق التسمية",
                new[]
                {
                    ("default.discovery", 1, "Rights Inventory Match", "مطابقة أصول الرعاية", 15, "todo", false, (string?)null),
                    ("default.qualification", 2, "Brand Deck & Valuation", "تقديم ملف الرعاية والتقييم", 45, "in_progress", false, "[\"estimatedAmount\"]"),
                    ("default.proposal", 3, "Category Exclusivity & Legal", "الحصرية والمراجعة القانونية", 75, "in_progress", false, "[\"partyId\",\"estimatedAmount\"]"),
                    ("default.negotiation", 4, "Board Sign-Off & Activation", "اعتماد مجلس الإدارة والتفعيل", 95, "in_progress", false, "[\"partyId\",\"targetCloseDate\"]")
                },
                new[]
                {
                    ("default.discovery", "default.qualification", "forward", "Present Sponsorship Deck", "تقديم عرض الرعاية"),
                    ("default.qualification", "default.proposal", "forward", "Submit Term Sheet", "تقديم مسودة الشروط"),
                    ("default.proposal", "default.negotiation", "forward", "Send to Board Approval", "إرسال لاعتماد المجلس"),
                    ("default.negotiation", "default.proposal", "backward", "Revise Exclusivity Terms", "تعديل شروط الحصرية")
                }),
            CreateSeed(
                "deal.academy_enrollment", "deal", false,
                "Academy Seasonal Enrollment & Athlete Intake", "مسار تسجيل الأكاديمية وتجارب الأداء",
                new[]
                {
                    ("default.discovery", 1, "Athlete Inquiry & Age Group", "استفسار اللاعب والفئة العمرية", 20, "todo", false, (string?)null),
                    ("default.qualification", 2, "Pitch Trial & Coach Evaluation", "تجربة الأداء وتقييم المدرب", 50, "in_progress", false, (string?)null),
                    ("default.solution_fit", 3, "Medical Clearance & Roster Fit", "الفحص الطبي وتوافر القائمة", 75, "in_progress", false, "[\"solutionFitConfirmed\"]"),
                    ("default.proposal", 4, "Tuition Package & Guardian Sign-Off", "باقة الرسوم وموافقة ولي الأمر", 92, "in_progress", false, "[\"partyId\",\"estimatedAmount\"]")
                },
                new[]
                {
                    ("default.discovery", "default.qualification", "forward", "Schedule Pitch Trial", "جدولة تجربة الأداء"),
                    ("default.qualification", "default.solution_fit", "forward", "Pass Coach Evaluation", "اجتياز تقييم المدرب"),
                    ("default.solution_fit", "default.proposal", "forward", "Issue Tuition Offer", "إصدار عرض الرسوم"),
                    ("default.proposal", "default.solution_fit", "backward", "Request Scholarship Review", "طلب مراجعة المنحة")
                }),
            CreateSeed(
                "deal.venue_block_booking", "deal", false,
                "Corporate Venue & Stadium Block Booking", "مسار حجوزات الملاعب والفعاليات الكبرى",
                new[]
                {
                    ("default.discovery", 1, "Topology & Slot Check", "فحص توافر الملاعب", 25, "todo", false, (string?)null),
                    ("default.proposal", 2, "Deposit & Catering Quote", "عرض السعر والتأمين", 65, "in_progress", false, "[\"partyId\",\"estimatedAmount\"]"),
                    ("default.negotiation", 3, "Contract & Pitch Lock", "تأكيد العقد وحجز الملعب", 90, "in_progress", false, "[\"partyId\",\"targetCloseDate\"]")
                },
                new[]
                {
                    ("default.discovery", "default.proposal", "forward", "Issue Venue Quote", "إصدار عرض حجز المنشأة"),
                    ("default.proposal", "default.negotiation", "forward", "Confirm Deposit & Lock Pitch", "تأكيد الدفعة وحجز الملعب"),
                    ("default.negotiation", "default.proposal", "backward", "Adjust Booking Dates", "تعديل مواعيد الحجز")
                }),
            CreateSeed(
                "lead.default", "lead", true,
                "Standard Leads Qualification Workflow", "مسار تأهيل العملاء المحتملين القياسي",
                new[]
                {
                    ("lead.new", 1, "New Intake", "جديد", 10, "todo", false, (string?)null),
                    ("lead.working", 2, "Working (In Progress)", "قيد المتابعة", 30, "in_progress", false, (string?)null),
                    ("lead.qualified", 3, "Qualified", "مؤهل", 60, "in_progress", false, "[\"qualificationNotes\"]"),
                    ("lead.converted", 4, "Converted to Deal", "تم التحويل", 100, "done", true, (string?)null),
                    ("lead.disqualified", 5, "Disqualified", "مستبعد", 0, "done", false, "[\"disqualificationReasonCode\"]")
                },
                new[]
                {
                    ("lead.new", "lead.working", "forward", "Start Working", "بدء المتابعة"),
                    ("lead.working", "lead.new", "backward", "Return to New", "إرجاع لجديد"),
                    ("lead.working", "lead.qualified", "forward", "Qualify Lead", "تأهيل العميل"),
                    ("lead.qualified", "lead.working", "backward", "Return to Working", "إرجاع للمتابعة"),
                    ("lead.qualified", "lead.converted", "forward", "Convert to Deal", "تحويل لصفقة"),
                    ("lead.converted", "lead.qualified", "backward", "Revert to Qualified", "إرجاع إلى مؤهل"),
                    ("*", "lead.disqualified", "global", "Disqualify Lead", "استبعاد العميل"),
                    ("lead.disqualified", "lead.working", "backward", "Reopen to Working", "إعادة فتح للمتابعة")
                }),
            CreateSeed(
                "lead.two_stage", "lead", false,
                "2-Stage Express Leads (New → Converted)", "مسار العملاء السريع (جديد ← تم التحويل)",
                new[]
                {
                    ("lead.new", 1, "New", "جديد", 25, "todo", false, (string?)null),
                    ("lead.converted", 2, "Converted", "تم التحويل", 100, "done", true, (string?)null)
                },
                new[]
                {
                    ("lead.new", "lead.converted", "forward", "Convert to Deal", "تحويل لصفقة"),
                    ("lead.converted", "lead.new", "backward", "Revert to New", "إرجاع لجديد")
                }),
            CreateSeed(
                "lead.three_stage_deal", "lead", false,
                "3-Stage Custom Lead Pipeline (New → Converted → Deal)", "مسار 3 مراحل (جديد ← محول مبدئياً ← صفقة)",
                new[]
                {
                    ("lead.new", 1, "New", "جديد", 20, "todo", false, (string?)null),
                    ("lead.converted", 2, "Converted", "محول مبدئياً", 65, "in_progress", false, (string?)null),
                    ("lead.deal", 3, "Deal", "صفقة", 100, "done", true, (string?)null)
                },
                new[]
                {
                    ("lead.new", "lead.converted", "forward", "Mark Converted (Pre-Deal)", "تحويل مبدئي"),
                    ("lead.converted", "lead.new", "backward", "Return to New", "إرجاع لجديد"),
                    ("lead.converted", "lead.deal", "forward", "Convert to Deal", "ترقية لصفقة")
                }),
            CreateSeed(
                "lead.standalone_manual", "lead", false,
                "Standalone Manual Leads (Decoupled from Deals)", "مسار العملاء المستقل (بدون ربط تلقائي بالصفقات)",
                new[]
                {
                    ("lead.new", 1, "New", "جديد", 20, "todo", false, (string?)null),
                    ("lead.working", 2, "Working", "قيد المتابعة", 50, "in_progress", false, (string?)null),
                    ("lead.converted", 3, "Converted (Standalone)", "مكتمل (مستقل)", 100, "done", false, (string?)null)
                },
                new[]
                {
                    ("lead.new", "lead.working", "forward", "Start Working", "بدء المتابعة"),
                    ("lead.working", "lead.new", "backward", "Return to New", "إرجاع لجديد"),
                    ("lead.working", "lead.converted", "forward", "Complete Lead Manually", "إكمال العميل يدوياً")
                })
        };
    }

    private async Task EnsurePipelineColumnsIfNeededAsync(CancellationToken ct)
    {
        if (_schemaEnsured)
        {
            return;
        }

        await CRMModuleSeeder.EnsureSettingsTablesAsync(_context, null, ct);
        _schemaEnsured = true;
    }
}

