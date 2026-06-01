using Core.Application.Abstractions;
using Core.Infrastructure.BackgroundJobs;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.BackgroundJobs;

/// <summary>
/// Daily background job (6 AM UTC) — generates and emails analytics reports
/// to admins based on their report preferences (cadence: Daily, Weekly, Monthly).
/// Rate limited to 50 emails/minute.
///
/// Provider-agnostic: implements IAutoRegisteredJob so it works with Native, Hangfire, and Quartz.
/// Schedule overridable via appsettings.json > BackgroundJobs:Jobs:entitlements-analytics-report
/// </summary>
public sealed class AnalyticsReportJob : IAutoRegisteredJob
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<AnalyticsReportJob> _logger;

    public AnalyticsReportJob(
        IServiceProvider serviceProvider,
        ILogger<AnalyticsReportJob> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public string JobId => "entitlements-analytics-report";
    public string CronExpression => "0 6 * * *"; // 6:00 AM UTC daily

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("[AnalyticsReportJob] Starting scheduled analytics report generation");

        using var scope = _serviceProvider.CreateScope();
        var prefRepo = scope.ServiceProvider.GetRequiredService<IAnalyticsReportPreferenceRepository>();
        var snapshotRepo = scope.ServiceProvider.GetRequiredService<IAnalyticsSnapshotRepository>();
        var exportService = scope.ServiceProvider.GetRequiredService<IAnalyticsExportService>();
        var emailSender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IEntitlementsUnitOfWork>();

        // Get all preferences with cadence != None
        var allPrefs = await prefRepo.GetAllActiveAsync(ct);

        var now = DateTime.UtcNow;
        var eligiblePrefs = allPrefs.Where(p => IsCadenceEligible(p.Cadence, now)).ToList();

        _logger.LogInformation(
            "[AnalyticsReportJob] Found {Total} active preferences, {Eligible} eligible for today",
            allPrefs.Count, eligiblePrefs.Count);

        var sentCount = 0;
        var failedCount = 0;

        foreach (var pref in eligiblePrefs)
        {
            if (ct.IsCancellationRequested) break;

            try
            {
                // Build report data (last 30 days for daily, 7 days for weekly, full month for monthly)
                var (from, to) = GetPeriod(pref.Cadence, now);
                var snapshots = await snapshotRepo.GetPlatformAggregatesAsync(from, to, ct);
                var latest = snapshots.OrderByDescending(s => s.Month).FirstOrDefault();

                var exportData = new AnalyticsExportData
                {
                    GeneratedAt = now,
                    GeneratedBy = "Automated Report",
                    Currency = pref.Currency,
                    PeriodFrom = from,
                    PeriodTo = to,
                    CurrentMrr = latest?.MrrEnd ?? 0,
                    CurrentArr = (latest?.MrrEnd ?? 0) * 12,
                    Arpu = latest?.Arpu ?? 0,
                    ActiveSubscriptions = latest?.ActiveSubscriptions ?? 0,
                    TrialSubscriptions = latest?.TrialSubscriptions ?? 0,
                    MrrMovements = pref.IncludeTenantBreakdown
                        ? snapshots.OrderBy(s => s.Month)
                            .Select(s => new MrrMovementPoint(
                                s.Month, s.MrrStart, s.MrrEnd, s.MrrNew, s.MrrExpansion,
                                s.MrrContraction, s.MrrChurn, s.MrrReactivation,
                                s.MrrEnd - s.MrrStart))
                            .ToList()
                        : [],
                };

                // Generate PDF
                var pdfBytes = await exportService.GeneratePdfAsync(exportData, ct);

                // Send email
                var cadenceLabel = pref.Cadence.ToString();
                var email = string.IsNullOrWhiteSpace(pref.Email) ? "admin@scripe.com" : pref.Email;
                var subject = $"SCRIPE {cadenceLabel} Analytics Report — {now:dd MMM yyyy}";
                var body = $"""
                    <h2>SCRIPE {cadenceLabel} Analytics Report</h2>
                    <p>Your scheduled analytics report for {from:dd MMM yyyy} — {to:dd MMM yyyy} is attached.</p>
                    <table style="border-collapse:collapse;margin:16px 0;">
                      <tr><td style="padding:4px 12px;font-weight:bold;">Current MRR</td><td style="padding:4px 12px;">{pref.Currency} {exportData.CurrentMrr:N2}</td></tr>
                      <tr><td style="padding:4px 12px;font-weight:bold;">Active Subscriptions</td><td style="padding:4px 12px;">{exportData.ActiveSubscriptions:N0}</td></tr>
                      <tr><td style="padding:4px 12px;font-weight:bold;">ARPU</td><td style="padding:4px 12px;">{pref.Currency} {exportData.Arpu:N2}</td></tr>
                    </table>
                    <p style="color:#64748b;font-size:12px;">This is an automated report. To change your preferences, visit the Analytics → Reports tab.</p>
                    """;

                var attachment = new EmailAttachment(
                    $"scripe-analytics-{now:yyyyMMdd}.pdf",
                    pdfBytes,
                    "application/pdf");

                await emailSender.SendEmailAsync(
                    email, subject, body,
                    cc: null, bcc: null,
                    attachments: [attachment],
                    cancellationToken: ct);

                // Update LastSentAt
                pref.LastSentAt = now;
                await prefRepo.UpdateAsync(pref, ct);

                sentCount++;
                _logger.LogInformation(
                    "[AnalyticsReportJob] Sent {Cadence} report to {Email} (AdminId: {AdminId})",
                    cadenceLabel, email, pref.AdminId);

                // Rate limit: 50/min → 1.2s between emails
                if (sentCount % 50 == 0)
                {
                    _logger.LogInformation("[AnalyticsReportJob] Rate limit pause (50 emails sent)");
                    await Task.Delay(TimeSpan.FromMinutes(1), ct);
                }
            }
            catch (Exception ex)
            {
                failedCount++;
                _logger.LogError(ex,
                    "[AnalyticsReportJob] Failed to send report to AdminId {AdminId}", pref.AdminId);
            }
        }

        await unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "[AnalyticsReportJob] Completed. Sent: {Sent}, Failed: {Failed}",
            sentCount, failedCount);
    }

    private static bool IsCadenceEligible(ReportCadence cadence, DateTime now) =>
        cadence switch
        {
            ReportCadence.Daily => true,
            ReportCadence.Weekly => now.DayOfWeek == DayOfWeek.Monday,
            ReportCadence.Monthly => now.Day == 1,
            _ => false,
        };

    private static (DateTime From, DateTime To) GetPeriod(ReportCadence cadence, DateTime now) =>
        cadence switch
        {
            ReportCadence.Daily => (now.AddDays(-1).Date, now.Date),
            ReportCadence.Weekly => (now.AddDays(-7).Date, now.Date),
            ReportCadence.Monthly => (now.AddMonths(-1).Date, now.Date),
            _ => (now.AddDays(-30).Date, now.Date),
        };
}
