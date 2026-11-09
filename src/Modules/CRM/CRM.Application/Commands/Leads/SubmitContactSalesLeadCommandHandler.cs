using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CRM.Application.Abstractions;
using CRM.Application.DTOs.Leads;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Handler for SubmitContactSalesLeadCommand in CRM.
/// Creates a CRM lead scoped to SCRIPE HQ context, checks daily rate limits and active duplicates,
/// records an initial sales timeline activity, and triggers prospect confirmation and sales team alert emails.
/// </summary>
public sealed partial class SubmitContactSalesLeadCommandHandler
    : IRequestHandler<SubmitContactSalesLeadCommand, Result<SubmitContactSalesLeadResult>>
{
    private const int DailyLeadCap = 1_000;
    private const int MaxMessageLength = 2_000;
    private static readonly Guid DefaultHqTenantId = new("944caec0-f3fd-454c-878a-da833a3c7c6c");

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
        ILogger<SubmitContactSalesLeadCommandHandler> logger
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
    }

    /// <summary>
    /// Processes the public contact-sales lead submission and dispatches confirmation emails.
    /// </summary>
    public async Task<Result<SubmitContactSalesLeadResult>> Handle(
        SubmitContactSalesLeadCommand request,
        CancellationToken ct
    )
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var company = request.CompanyName.Trim();

        var subdomainCode = NormalizeSubdomain(company);
        var tenantByCode = await _tenantInfoResolver.GetByCodeAsync(subdomainCode, ct);
        if (tenantByCode != null)
        {
            _logger.LogInformation(
                "Contact-sales tenant check matched workspace with code {TenantCode} for company {Company}",
                subdomainCode,
                company
            );
            return Error.Conflict("workspace_exists", _localizer["error.workspaceExists"]);
        }

        var tenantsByName = await _tenantInfoResolver.SearchAsync(company, maxResults: 10, ct);
        var tenantByName = tenantsByName.FirstOrDefault(t =>
            string.Equals(t.Name, company, StringComparison.OrdinalIgnoreCase)
        );
        if (tenantByName != null)
        {
            _logger.LogInformation(
                "Contact-sales tenant check matched workspace with name {TenantName} for company {Company}",
                tenantByName.Name,
                company
            );
            return Error.Conflict("workspace_exists", _localizer["error.workspaceExists"]);
        }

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
                        "Contact-sales deduplication matched active lead {LeadId} within 7 days for {Email} / {Company}",
                        activeLead.Id,
                        email,
                        company
                    );
                    return new SubmitContactSalesLeadResult(
                        LeadId: _idEncryption.Encrypt(activeLead.Id),
                        IsDuplicate: true
                    );
                }

                _logger.LogInformation(
                    "Contact-sales active lead check matched duplicate email {Email} and company {Company} for lead {LeadId}",
                    email,
                    company,
                    activeLead.Id
                );
                return Error.Conflict("duplicate_lead", _localizer["error.duplicateLead"]);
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

        var hqTenantId =
            Guid.TryParse(_configuration["CRM:HqTenantId"], out var parsedHq)
            && parsedHq != Guid.Empty
                ? parsedHq
                : DefaultHqTenantId;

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

        var lead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = hqTenantId,
            CompanyName = company,
            ContactName = request.ContactName.Trim(),
            Title = $"Contact Sales Inquiry — {company}",
            Email = email,
            Phone = request.Phone?.Trim(),
            Notes = combinedNotes.Length > 4000 ? combinedNotes[..4000] : combinedNotes,
            Status = LeadStatus.New,
            Source = "Website",
            SourceCode = "Website",
            SourceReference = request.EditionKey?.Trim(),
            Currency = "USD",
        };

        await _leadRepository.AddAsync(lead, ct);

        var activity = new CrmSalesActivity
        {
            Id = Guid.NewGuid(),
            TenantId = hqTenantId,
            LeadId = lead.Id,
            ActivityKind = SalesActivityKind.Note,
            Summary =
                $"Contact Sales lead submitted from website by {lead.ContactName} ({lead.CompanyName})",
            BodyText = combinedNotes,
            ActorDisplaySnapshot = "Website Prospect",
            OccurredAtUtc = DateTime.UtcNow,
        };

        await _activityRepository.AddAsync(activity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Contact-sales CRM lead submitted. LeadId={LeadId}, Email hash={EmailHash}, Company={Company}",
            lead.Id,
            email.GetHashCode(),
            company
        );

        await SendLeadEmailsAsync(lead, displayEditionName, request, ct);

        return new SubmitContactSalesLeadResult(
            LeadId: _idEncryption.Encrypt(lead.Id),
            IsDuplicate: false
        );
    }
}
