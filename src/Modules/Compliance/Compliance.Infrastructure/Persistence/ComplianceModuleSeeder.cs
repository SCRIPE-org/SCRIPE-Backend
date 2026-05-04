using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.Persistence;

/// <summary>
/// Compliance module startup seeder — applies pending migrations and seeds permissions on startup.
/// Registered as IHostedService so it runs before the app starts accepting requests.
/// </summary>
public class ComplianceStartupSeeder(
    IServiceProvider serviceProvider,
    ILogger<ComplianceStartupSeeder> logger
) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ComplianceDbContext>();

        logger.LogInformation("Applying pending Compliance migrations...");
        await context.Database.MigrateAsync(ct);

        logger.LogInformation("Compliance startup seeding complete ✅");
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}

/// <summary>
/// Seeds all Compliance module permissions into the platform's permission registry.
/// Called by PermissionSeeder in the Identity module via IModulePermissionProvider.
/// </summary>
public static class CompliancePermissionSeeder
{
    /// <summary>All permissions keys owned by the Compliance module, in {category}.{action} format.</summary>
    public static readonly IReadOnlyList<(string Key, string DisplayNameEn, string DisplayNameAr)> Permissions =
    [
        ("compliance_dashboard.view",         "View Compliance Dashboard",        "عرض لوحة الامتثال"),
        ("compliance_dashboard.export",       "Export Dashboard Summary",         "تصدير ملخص لوحة الامتثال"),

        ("compliance_regulations.view",       "View Regulation Profiles",         "عرض ملفات اللوائح"),

        ("compliance_consent.view",           "View Consent Records",             "عرض سجلات الموافقة"),
        ("compliance_consent.manage",         "Record / Withdraw Consent",        "تسجيل / سحب الموافقة"),
        ("compliance_consent.view_analytics", "View Consent Analytics",           "عرض تحليلات الموافقة"),

        ("compliance_dsr.view",               "View Data Subject Requests",       "عرض طلبات موضوع البيانات"),
        ("compliance_dsr.create",             "Submit DSR on Behalf of Subject",  "تقديم طلب نيابةً عن الموضوع"),
        ("compliance_dsr.review",             "Approve / Reject DSR",             "الموافقة / رفض الطلب"),
        ("compliance_dsr.execute",            "Confirm Erasure (Nuclear Gate)",   "تأكيد الحذف (البوابة النووية)"),
        ("compliance_dsr.cancel",             "Cancel Pending DSR",               "إلغاء الطلب المعلق"),

        ("compliance_retention.view",         "View Retention Policies",          "عرض سياسات الاحتفاظ"),
        ("compliance_retention.manage",       "Update Retention Policy",          "تحديث سياسة الاحتفاظ"),

        ("compliance_data_inventory.view",    "View Data Inventory",              "عرض مخزون البيانات"),

        ("compliance_reports.view",           "View Compliance Reports",          "عرض تقارير الامتثال"),
        ("compliance_reports.generate",       "Generate Compliance Report",       "إنشاء تقرير امتثال"),
    ];
}
