using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Localization;
using Core.Domain.ReferenceData;
using CRM.Application.Abstractions;
using CRM.Application.DTOs.Leads;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Handler for <see cref="SubmitContactSalesLeadCommand"/> in CRM.
/// Creates a CRM lead scoped to SCRIPE HQ context, enforces workspace and internal brand collision guards,
/// checks daily rate limits and active duplicates, records an initial sales timeline activity,
/// and triggers prospect confirmation and sales team alert emails.
/// </summary>
public sealed partial class SubmitContactSalesLeadCommandHandler
    : IRequestHandler<SubmitContactSalesLeadCommand, Result<SubmitContactSalesLeadResult>>
{
    private const int DailyLeadCap = 1_000;
    private const int MaxMessageLength = 2_000;

    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmSalesActivityRepository _activityRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEmailSender _emailSender;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly IConfiguration _configuration;
    private readonly ILocalizer _localizer;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly ILogger<SubmitContactSalesLeadCommandHandler> _logger;
    private readonly ICrmSettingsRepository? _settingsRepository;

    /// <summary>
    /// Initializes a new instance of the <see cref="SubmitContactSalesLeadCommandHandler"/> class.
    /// </summary>
    public SubmitContactSalesLeadCommandHandler(
        ICrmLeadRepository leadRepository,
        ICrmSalesActivityRepository activityRepository,
        ICRMUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        IEmailSender emailSender,
        ITenantUrlResolver urlResolver,
        IConfiguration configuration,
        ILocalizer localizer,
        ITenantInfoResolver tenantInfoResolver,
        ILogger<SubmitContactSalesLeadCommandHandler> logger,
        ICrmSettingsRepository? settingsRepository = null
    )
    {
        _leadRepository = leadRepository;
        _activityRepository = activityRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _emailSender = emailSender;
        _urlResolver = urlResolver;
        _configuration = configuration;
        _localizer = localizer;
        _tenantInfoResolver = tenantInfoResolver;
        _logger = logger;
        _settingsRepository = settingsRepository;
    }

    /// <summary>
    /// Processes the public contact-sales lead submission, guards against workspace or internal brand collisions,
    /// and dispatches confirmation and alert emails.
    /// </summary>
    /// <param name="request">The incoming contact-sales lead submission command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A <see cref="Result{T}"/> containing the encrypted lead identifier or a conflict/problem error.</returns>
    public async Task<Result<SubmitContactSalesLeadResult>> Handle(
        SubmitContactSalesLeadCommand request,
        CancellationToken ct
    )
    {
        var email = EmailHeaderSanitizer.SanitizeAddress(request.Email).ToLowerInvariant();
        var company = request.CompanyName.Trim();
        var cleanCompany = EmailHeaderSanitizer.Sanitize(company);
        var cleanContact = EmailHeaderSanitizer.Sanitize(request.ContactName);

        var collisionError = await ContactSalesBrandCollisionGuard.CheckCollisionAsync(
            company,
            _tenantInfoResolver,
            _localizer,
            _logger,
            ct
        );
        if (collisionError is not null)
        {
            return collisionError;
        }

        var hqTenantId = await ResolveHqTenantIdAsync(ct);
        var tenantSettings =
            hqTenantId.HasValue
            && hqTenantId.Value != Guid.Empty
            && _settingsRepository != null
                ? await _settingsRepository.GetOrCreateTenantSettingsAsync(hqTenantId.Value, ct)
                : null;
        var isAdvisoryDuplicateMode = string.Equals(
            tenantSettings?.DuplicateDetectionMode,
            "advisory",
            StringComparison.OrdinalIgnoreCase
        );

        var activeLead = await _leadRepository.FindActiveLeadByCompanyOrEmailAsync(
            company,
            email,
            ct
        );
        if (activeLead != null)
        {
            if (string.Equals(activeLead.Email, email, StringComparison.OrdinalIgnoreCase))
            {
                if (activeLead.CreatedAt >= DateTime.UtcNow.AddDays(-7))
                {
                    _logger.LogInformation(
                        "Contact-sales deduplication matched active lead {LeadId} within 7 days",
                        activeLead.Id
                    );
                    return new SubmitContactSalesLeadResult(
                        LeadId: _idEncryption.Encrypt(activeLead.Id),
                        IsDuplicate: true
                    );
                }

                if (isAdvisoryDuplicateMode)
                {
                    _logger.LogWarning(
                        "Contact-sales advisory duplicate mode allowed new lead alongside existing lead {LeadId}",
                        activeLead.Id
                    );
                }
                else
                {
                    _logger.LogInformation(
                        "Contact-sales active lead check matched duplicate lead {LeadId}",
                        activeLead.Id
                    );
                    return Error.Conflict("duplicate_lead", _localizer["error.duplicateLead"]);
                }
            }
        }

        var countToday = await _leadRepository.CountTodayAsync(ct);
        if (countToday >= DailyLeadCap)
        {
            _logger.LogWarning(
                "Contact-sales daily cap exceeded ({Count}/{Cap}); rejecting new lead submission",
                countToday,
                DailyLeadCap
            );

            return Error.Problem(
                "daily_cap_exceeded",
                "The system has reached its maximum lead intake for today. Please try again tomorrow."
            );
        }

        if (!hqTenantId.HasValue || hqTenantId.Value == Guid.Empty)
        {
            return Error.Problem(
                "hq_tenant_unavailable",
                "Unable to route contact-sales inquiry because the SCRIPE HQ workspace is not configured."
            );
        }

        var sb = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(request.Message))
        {
            sb.AppendLine(request.Message.Trim());
        }
        if (!string.IsNullOrWhiteSpace(request.EditionKey))
        {
            sb.AppendLine($"[Interested Edition: {request.EditionKey.Trim()}]");
        }
        if (!string.IsNullOrWhiteSpace(request.BusinessType))
        {
            sb.AppendLine($"[Business Type: {request.BusinessType.Trim()}]");
        }
        if (!string.IsNullOrWhiteSpace(request.TeamSize))
        {
            sb.AppendLine($"[Team Size: {request.TeamSize.Trim()}]");
        }
        if (!string.IsNullOrWhiteSpace(request.PrimaryPriority))
        {
            sb.AppendLine($"[Primary Priority: {request.PrimaryPriority.Trim()}]");
        }
        var combinedNotes = sb.ToString().Trim();

        var displayEditionName = string.IsNullOrWhiteSpace(request.EditionKey)
            ? "SCRIPE Enterprise"
            : request.EditionKey.Trim();

        var defaultSource = !string.IsNullOrWhiteSpace(tenantSettings?.DefaultLeadSource)
            ? tenantSettings.DefaultLeadSource.Trim()
            : "Website";

        var lead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = hqTenantId.Value,
            OwnerTeamId = tenantSettings?.DefaultInboundTeamId,
            CompanyName = company,
            ContactName = request.ContactName.Trim(),
            Title = $"Contact Sales Inquiry — {cleanCompany}",
            Email = email,
            Phone = request.Phone?.Trim(),
            Notes = combinedNotes.Length > 4000 ? combinedNotes[..4000] : combinedNotes,
            Status = LeadStatus.New,
            Source = defaultSource,
            SourceCode = defaultSource,
            SourceReference = request.EditionKey?.Trim(),
            Currency = "USD",
        };

        await _leadRepository.AddAsync(lead, ct);

        var activity = new CrmSalesActivity
        {
            Id = Guid.NewGuid(),
            TenantId = hqTenantId.Value,
            LeadId = lead.Id,
            ActivityKind = SalesActivityKind.Note,
            Summary =
                $"Contact Sales lead submitted from website by {cleanContact} ({cleanCompany})",
            BodyText = combinedNotes,
            ActorDisplaySnapshot = "Website Prospect",
            OccurredAtUtc = DateTime.UtcNow,
        };

        await _activityRepository.AddAsync(activity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Contact-sales CRM lead submitted. LeadId={LeadId}, EmailHash={EmailHash}",
            lead.Id,
            email.GetHashCode()
        );

        await SendLeadEmailsAsync(lead, displayEditionName, request, ct);

        return new SubmitContactSalesLeadResult(
            LeadId: _idEncryption.Encrypt(lead.Id),
            IsDuplicate: false
        );
    }

    private async Task<Guid?> ResolveHqTenantIdAsync(CancellationToken ct)
    {
        var configuredHq = _configuration["CRM:HqTenantId"];
        if (!string.IsNullOrWhiteSpace(configuredHq))
        {
            if (Guid.TryParse(configuredHq.Trim(), out var parsedHq) && parsedHq != Guid.Empty)
            {
                return parsedHq;
            }

            _logger.LogWarning(
                "Invalid CRM:HqTenantId configuration value '{ConfiguredValue}'; resolving SCRIPE HQ tenant dynamically by code.",
                configuredHq
            );
        }

        var scripeTenant = await _tenantInfoResolver.GetByCodeAsync(
            InternalTenantConstants.ScripeTenantCode,
            ct
        );
        if (scripeTenant is not null && scripeTenant.Id != Guid.Empty)
        {
            return scripeTenant.Id;
        }

        _logger.LogError(
            "Contact-sales HQ tenant could not be resolved because neither CRM:HqTenantId nor tenant code '{Code}' is available.",
            InternalTenantConstants.ScripeTenantCode
        );
        return null;
    }
}
