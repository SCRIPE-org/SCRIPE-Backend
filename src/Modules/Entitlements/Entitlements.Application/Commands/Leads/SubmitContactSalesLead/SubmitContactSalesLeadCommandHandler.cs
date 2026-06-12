using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Commands.Leads.SubmitContactSalesLead;

/// <summary>
/// Handler for SubmitContactSalesLeadCommand.
///
/// Implements:
///   1. Deduplication — same email+company within 7 days → returns existing lead ID.
///   2. Daily cap     — 1 000 leads per UTC day → fail with "daily_cap_exceeded".
///   3. Persistence   — creates PlatformLead and saves via UoW.
/// </summary>


public sealed class SubmitContactSalesLeadCommandHandler
    : IRequestHandler<SubmitContactSalesLeadCommand, Result<SubmitContactSalesLeadResult>>
{
    private const int DailyLeadCap = 1_000;

    private readonly IPlatformLeadRepository _leadRepository;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILogger<SubmitContactSalesLeadCommandHandler> _logger;

    public SubmitContactSalesLeadCommandHandler(
        IPlatformLeadRepository leadRepository,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ILogger<SubmitContactSalesLeadCommandHandler> logger)
    {
        _leadRepository = leadRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _logger = logger;
    }

    public async Task<Result<SubmitContactSalesLeadResult>> Handle(
        SubmitContactSalesLeadCommand request,
        CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var company = request.CompanyName.Trim();

        // ── 1. Deduplication check (7-day window) ──
        var duplicate = await _leadRepository.FindDuplicateAsync(email, company, 168, ct);
        if (duplicate != null)
        {
            _logger.LogInformation(
                "Contact-sales lead duplicate: email hash={EmailHash}, company={Company} — returning existing lead {LeadId}",
                email.GetHashCode(), company, duplicate.Id);

            return new SubmitContactSalesLeadResult(
                LeadId: _idEncryption.Encrypt(duplicate.Id),
                IsDuplicate: true);
        }

        // ── 2. Daily cap check ──
        var countToday = await _leadRepository.CountTodayAsync(ct);
        if (countToday >= DailyLeadCap)
        {
            _logger.LogWarning(
                "Contact-sales daily cap exceeded ({Count}/{Cap}) — rejecting new lead submission",
                countToday, DailyLeadCap);

            return Error.Problem("daily_cap_exceeded",
                "The system has reached its maximum lead intake for today. Please try again tomorrow.");
        }

        // ── 3. Create new lead ──
        var lead = new PlatformLead
        {
            Id = Guid.NewGuid(),
            CompanyName = company,
            ContactName = request.ContactName.Trim(),
            Email = email,
            Phone = request.Phone?.Trim(),
            EditionKey = request.EditionKey?.Trim().ToLowerInvariant(),
            Message = request.Message?.Trim(),
            Status = LeadStatus.New,
            Source = LeadSource.Website,
            RequestedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            // Discovery intelligence — CRM data only, never affects pricing/access
            BusinessType    = request.BusinessType?.Trim().ToLowerInvariant(),
            TeamSize        = request.TeamSize?.Trim(),
            PrimaryPriority = request.PrimaryPriority?.Trim().ToLowerInvariant(),
        };

        await _leadRepository.AddAsync(lead, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Contact-sales lead submitted. LeadId={LeadId}, Email hash={EmailHash}, Company={Company}",
            lead.Id, email.GetHashCode(), company);

        return new SubmitContactSalesLeadResult(
            LeadId: _idEncryption.Encrypt(lead.Id),
            IsDuplicate: false);
    }
}
