using Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Provides professional HTML email templates for database seeding.
/// 10 templates × 2 languages (EN + AR) = 20 records.
/// Seed-once strategy: only seeds if the MessageTemplates table is empty.
/// </summary>
public static class MessageTemplateSeeder
{
    public static async Task SeedIfEmptyAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        if (await context.Set<MessageTemplate>().AnyAsync(ct))
            return;

        logger.LogInformation("Seeding message templates...");
        var templates = GetAll();
        await context.Set<MessageTemplate>().AddRangeAsync(templates, ct);
        await context.SaveChangesAsync(ct);
        logger.LogInformation("Message templates seeded ({Count} records)", templates.Count);
    }

    private const string DesignVarsEn =
        @"{""primaryColor"":""#3b82f6"",""secondaryColor"":""#64748b"",""backgroundColor"":""#f8fafc"",""textColor"":""#1e293b"",""fontFamily"":""'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif"",""headerFontSize"":""24"",""bodyFontSize"":""14"",""borderRadius"":""8"",""logoUrl"":"""",""footerText"":""© {{CurrentYear}} SCRIPE. All rights reserved.""}";

    private const string DesignVarsAr =
        @"{""primaryColor"":""#3b82f6"",""secondaryColor"":""#64748b"",""backgroundColor"":""#f8fafc"",""textColor"":""#1e293b"",""fontFamily"":""'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif"",""headerFontSize"":""24"",""bodyFontSize"":""14"",""borderRadius"":""8"",""logoUrl"":"""",""footerText"":""© {{CurrentYear}} نيكسورا. جميع الحقوق محفوظة.""}";

    // ── Shared CSS (inlined for Outlook compat) ──
    private const string Css =
        @"body{margin:0;padding:0;background:#f8fafc;font-family:'Segoe UI',Roboto,'Helvetica Neue',Arial,sans-serif}a{color:#3b82f6;text-decoration:none}.btn{display:inline-block;padding:12px 32px;background:#3b82f6;color:#ffffff !important;border-radius:8px;font-weight:600;font-size:14px;text-decoration:none}.container{max-width:600px;margin:0 auto;background:#ffffff;border-radius:8px;overflow:hidden;box-shadow:0 1px 3px rgba(0,0,0,0.1)}.header{background:linear-gradient(135deg,#3b82f6,#1d4ed8);padding:32px;text-align:center;color:#ffffff}.header h1{margin:0;font-size:24px;font-weight:700}.body-content{padding:32px;color:#1e293b;font-size:14px;line-height:1.7}.footer{padding:24px 32px;background:#f1f5f9;text-align:center;font-size:12px;color:#94a3b8}.card{background:#f8fafc;border:1px solid #e2e8f0;border-radius:8px;padding:20px;margin:16px 0}.otp{font-size:36px;font-weight:700;letter-spacing:8px;color:#3b82f6;text-align:center;padding:24px;background:#eff6ff;border-radius:8px;margin:16px 0}";

    private static string Wrap(string inner, string dir = "ltr")
    {
        var lang = dir == "rtl" ? "ar" : "en";
        return $@"<!DOCTYPE html><html lang=""{lang}"" dir=""{dir}""><head><meta charset=""utf-8""><meta name=""viewport"" content=""width=device-width,initial-scale=1.0""><style>{Css}</style></head><body style=""margin:0;padding:24px 0;background:#f8fafc""><table width=""100%"" cellpadding=""0"" cellspacing=""0""><tr><td align=""center""><div class=""container"">{inner}<div class=""footer"">{{{{FooterText}}}}</div></div></td></tr></table></body></html>";
    }

    private static MessageTemplate T(
        DateTime now,
        string key,
        string lang,
        string subj,
        string body,
        string desc,
        string schema,
        string design
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            Key = key,
            Channel = MessageChannel.Email,
            Subject = subj,
            Body = body,
            Language = lang,
            IsActive = true,
            Description = desc,
            PlaceholderSchema = schema,
            DesignVariables = design,
            CreatedAt = now,
        };

    public static List<MessageTemplate> GetAll()
    {
        var n = DateTime.UtcNow;

        // Pre-build all HTML bodies
        var welcomeEn = Wrap(
            @"<div class=""header""><h1>Welcome to the Team! 🎉</h1></div><div class=""body-content""><p>Hello <strong>{{Name}}</strong>,</p><p>Your account has been created successfully.</p><div class=""card""><p><strong>Username:</strong> {{Username}}</p><p><strong>Organization:</strong> {{CompanyName}}</p></div><p style=""text-align:center;padding:16px 0""><a class=""btn"" href=""{{LoginUrl}}"">Go to Dashboard →</a></p></div>"
        );
        var welcomeAr = Wrap(
            @"<div class=""header""><h1>مرحبًا بك في الفريق! 🎉</h1></div><div class=""body-content""><p>مرحبًا <strong>{{Name}}</strong>،</p><p>تم إنشاء حسابك بنجاح.</p><div class=""card""><p><strong>اسم المستخدم:</strong> {{Username}}</p><p><strong>المؤسسة:</strong> {{CompanyName}}</p></div><p style=""text-align:center;padding:16px 0""><a class=""btn"" href=""{{LoginUrl}}"">الذهاب إلى لوحة التحكم ←</a></p></div>",
            "rtl"
        );

        var resetEn = Wrap(
            @"<div class=""header""><h1>🔒 Password Reset</h1></div><div class=""body-content""><p>Hello <strong>{{Name}}</strong>,</p><p>We received a request to reset your password.</p><p style=""text-align:center;padding:16px 0""><a class=""btn"" href=""{{ResetUrl}}"">Reset Password</a></p><div class=""card""><p style=""margin:0;font-size:13px;color:#64748b"">This link expires in <strong>{{ExpiryHours}} hour(s)</strong>.</p></div><p style=""color:#64748b;font-size:13px"">If you didn't request this, you can safely ignore this email.</p></div>"
        );
        var resetAr = Wrap(
            @"<div class=""header""><h1>🔒 إعادة تعيين كلمة المرور</h1></div><div class=""body-content""><p>مرحبًا <strong>{{Name}}</strong>،</p><p>تلقينا طلبًا لإعادة تعيين كلمة المرور.</p><p style=""text-align:center;padding:16px 0""><a class=""btn"" href=""{{ResetUrl}}"">إعادة تعيين كلمة المرور</a></p><div class=""card""><p style=""margin:0;font-size:13px;color:#64748b"">ينتهي هذا الرابط خلال <strong>{{ExpiryHours}} ساعة</strong>.</p></div></div>",
            "rtl"
        );

        var verifyEn = Wrap(
            @"<div class=""header""><h1>✉️ Verify Your Email</h1></div><div class=""body-content""><p>Hello <strong>{{Name}}</strong>,</p><p>Please verify your email address:</p><p style=""text-align:center;padding:16px 0""><a class=""btn"" href=""{{VerificationUrl}}"">Verify Email Address</a></p></div>"
        );
        var verifyAr = Wrap(
            @"<div class=""header""><h1>✉️ تأكيد بريدك الإلكتروني</h1></div><div class=""body-content""><p>مرحبًا <strong>{{Name}}</strong>،</p><p>يرجى تأكيد عنوان بريدك الإلكتروني:</p><p style=""text-align:center;padding:16px 0""><a class=""btn"" href=""{{VerificationUrl}}"">تأكيد البريد الإلكتروني</a></p></div>",
            "rtl"
        );

        var invoiceEn = Wrap(
            @"<div class=""header""><h1>📄 Invoice #{{InvoiceNumber}}</h1></div><div class=""body-content""><p>Hello <strong>{{Name}}</strong>,</p><div class=""card""><table width=""100%"" style=""font-size:14px""><tr><td style=""padding:8px 0;color:#64748b"">Invoice No.</td><td style=""padding:8px 0;text-align:right;font-weight:600"">{{InvoiceNumber}}</td></tr><tr><td style=""padding:8px 0;color:#64748b"">Amount</td><td style=""padding:8px 0;text-align:right;font-weight:600;color:#3b82f6"">{{Amount}}</td></tr><tr><td style=""padding:8px 0;color:#64748b"">Due Date</td><td style=""padding:8px 0;text-align:right;font-weight:600"">{{DueDate}}</td></tr></table></div><p style=""text-align:center;padding:16px 0""><a class=""btn"" href=""{{DownloadUrl}}"">Download PDF</a></p></div>"
        );
        var invoiceAr = Wrap(
            @"<div class=""header""><h1>📄 فاتورة #{{InvoiceNumber}}</h1></div><div class=""body-content""><p>مرحبًا <strong>{{Name}}</strong>،</p><div class=""card""><table width=""100%"" style=""font-size:14px""><tr><td style=""padding:8px 0;color:#64748b"">رقم الفاتورة</td><td style=""padding:8px 0;text-align:left;font-weight:600"">{{InvoiceNumber}}</td></tr><tr><td style=""padding:8px 0;color:#64748b"">المبلغ</td><td style=""padding:8px 0;text-align:left;font-weight:600;color:#3b82f6"">{{Amount}}</td></tr><tr><td style=""padding:8px 0;color:#64748b"">تاريخ الاستحقاق</td><td style=""padding:8px 0;text-align:left;font-weight:600"">{{DueDate}}</td></tr></table></div><p style=""text-align:center;padding:16px 0""><a class=""btn"" href=""{{DownloadUrl}}"">تحميل PDF</a></p></div>",
            "rtl"
        );

        var accountEn = Wrap(
            @"<div class=""header""><h1>⚙️ Account Updated</h1></div><div class=""body-content""><p>Hello <strong>{{Name}}</strong>,</p><p>The following change was made to your account:</p><div class=""card""><p style=""margin:0""><strong>Change:</strong> {{ChangeDescription}}</p><p style=""margin:8px 0 0;color:#64748b;font-size:13px"">Date: {{ChangedAt}}</p></div><p style=""color:#ef4444;font-size:13px"">If you did not make this change, please contact support immediately.</p></div>"
        );
        var accountAr = Wrap(
            @"<div class=""header""><h1>⚙️ تم تحديث الحساب</h1></div><div class=""body-content""><p>مرحبًا <strong>{{Name}}</strong>،</p><p>تم إجراء التغيير التالي على حسابك:</p><div class=""card""><p style=""margin:0""><strong>التغيير:</strong> {{ChangeDescription}}</p><p style=""margin:8px 0 0;color:#64748b;font-size:13px"">التاريخ: {{ChangedAt}}</p></div><p style=""color:#ef4444;font-size:13px"">إذا لم تقم بهذا التغيير، يرجى التواصل مع الدعم فورًا.</p></div>",
            "rtl"
        );

        var sysEn = Wrap(
            @"<div class=""header""><h1>🔔 {{Title}}</h1></div><div class=""body-content""><p>Hello <strong>{{Name}}</strong>,</p><div class=""card""><p style=""margin:0"">{{Message}}</p></div><p style=""text-align:center;padding:16px 0""><a class=""btn"" href=""{{ActionUrl}}"">{{ActionLabel}}</a></p></div>"
        );
        var sysAr = Wrap(
            @"<div class=""header""><h1>🔔 {{Title}}</h1></div><div class=""body-content""><p>مرحبًا <strong>{{Name}}</strong>،</p><div class=""card""><p style=""margin:0"">{{Message}}</p></div><p style=""text-align:center;padding:16px 0""><a class=""btn"" href=""{{ActionUrl}}"">{{ActionLabel}}</a></p></div>",
            "rtl"
        );

        var inviteEn = Wrap(
            @"<div class=""header""><h1>🤝 You're Invited!</h1></div><div class=""body-content""><p>Hello <strong>{{Name}}</strong>,</p><p><strong>{{InviterName}}</strong> has invited you to join <strong>{{CompanyName}}</strong>.</p><p style=""text-align:center;padding:16px 0""><a class=""btn"" href=""{{InviteUrl}}"">Accept Invitation</a></p><div class=""card""><p style=""margin:0;font-size:13px;color:#64748b"">This invitation expires in <strong>{{ExpiryDays}} days</strong>.</p></div></div>"
        );
        var inviteAr = Wrap(
            @"<div class=""header""><h1>🤝 لقد تمت دعوتك!</h1></div><div class=""body-content""><p>مرحبًا <strong>{{Name}}</strong>،</p><p>قام <strong>{{InviterName}}</strong> بدعوتك للانضمام إلى <strong>{{CompanyName}}</strong>.</p><p style=""text-align:center;padding:16px 0""><a class=""btn"" href=""{{InviteUrl}}"">قبول الدعوة</a></p><div class=""card""><p style=""margin:0;font-size:13px;color:#64748b"">تنتهي هذه الدعوة خلال <strong>{{ExpiryDays}} أيام</strong>.</p></div></div>",
            "rtl"
        );

        var subEn = Wrap(
            @"<div class=""header""><h1>📋 Subscription Renewal</h1></div><div class=""body-content""><p>Hello <strong>{{Name}}</strong>,</p><p>Your subscription is expiring soon:</p><div class=""card""><table width=""100%"" style=""font-size:14px""><tr><td style=""padding:8px 0;color:#64748b"">Plan</td><td style=""padding:8px 0;text-align:right;font-weight:600"">{{PlanName}}</td></tr><tr><td style=""padding:8px 0;color:#64748b"">Renewal Date</td><td style=""padding:8px 0;text-align:right;font-weight:600"">{{RenewalDate}}</td></tr><tr><td style=""padding:8px 0;color:#64748b"">Amount</td><td style=""padding:8px 0;text-align:right;font-weight:600;color:#3b82f6"">{{Amount}}</td></tr></table></div><p style=""text-align:center;padding:16px 0""><a class=""btn"" href=""{{RenewUrl}}"">Manage Subscription</a></p></div>"
        );
        var subAr = Wrap(
            @"<div class=""header""><h1>📋 تجديد الاشتراك</h1></div><div class=""body-content""><p>مرحبًا <strong>{{Name}}</strong>،</p><p>اشتراكك على وشك الانتهاء:</p><div class=""card""><table width=""100%"" style=""font-size:14px""><tr><td style=""padding:8px 0;color:#64748b"">الخطة</td><td style=""padding:8px 0;text-align:left;font-weight:600"">{{PlanName}}</td></tr><tr><td style=""padding:8px 0;color:#64748b"">تاريخ التجديد</td><td style=""padding:8px 0;text-align:left;font-weight:600"">{{RenewalDate}}</td></tr><tr><td style=""padding:8px 0;color:#64748b"">المبلغ</td><td style=""padding:8px 0;text-align:left;font-weight:600;color:#3b82f6"">{{Amount}}</td></tr></table></div><p style=""text-align:center;padding:16px 0""><a class=""btn"" href=""{{RenewUrl}}"">إدارة الاشتراك</a></p></div>",
            "rtl"
        );

        var otpEn = Wrap(
            @"<div class=""header""><h1>🔐 Verification Code</h1></div><div class=""body-content""><p>Hello <strong>{{Name}}</strong>,</p><p>Use the code below to complete your sign-in:</p><div class=""otp"">{{OtpCode}}</div><div class=""card""><p style=""margin:0;font-size:13px;color:#64748b"">This code expires in <strong>{{ExpiryMinutes}} minutes</strong>.</p></div><p style=""color:#64748b;font-size:13px"">If you didn't request this code, please secure your account immediately.</p></div>"
        );
        var otpAr = Wrap(
            @"<div class=""header""><h1>🔐 رمز التحقق</h1></div><div class=""body-content""><p>مرحبًا <strong>{{Name}}</strong>،</p><p>استخدم الرمز أدناه لإكمال تسجيل دخولك:</p><div class=""otp"">{{OtpCode}}</div><div class=""card""><p style=""margin:0;font-size:13px;color:#64748b"">ينتهي هذا الرمز خلال <strong>{{ExpiryMinutes}} دقائق</strong>.</p></div></div>",
            "rtl"
        );

        var reportEn = Wrap(
            @"<div class=""header""><h1>📊 Monthly Report — {{MonthName}} {{Year}}</h1></div><div class=""body-content""><p>Hello <strong>{{Name}}</strong>,</p><p>Here's your activity summary:</p><table width=""100%"" cellpadding=""0"" cellspacing=""8"" style=""margin:16px 0""><tr><td style=""background:#eff6ff;border-radius:8px;padding:20px;text-align:center;width:33%""><div style=""font-size:28px;font-weight:700;color:#3b82f6"">{{TotalUsers}}</div><div style=""font-size:12px;color:#64748b;margin-top:4px"">Total Users</div></td><td style=""background:#f0fdf4;border-radius:8px;padding:20px;text-align:center;width:33%""><div style=""font-size:28px;font-weight:700;color:#22c55e"">+{{NewUsers}}</div><div style=""font-size:12px;color:#64748b;margin-top:4px"">New Users</div></td><td style=""background:#fef3c7;border-radius:8px;padding:20px;text-align:center;width:33%""><div style=""font-size:28px;font-weight:700;color:#f59e0b"">{{TotalEmails}}</div><div style=""font-size:12px;color:#64748b;margin-top:4px"">Emails Sent</div></td></tr></table><p style=""text-align:center;padding:16px 0""><a class=""btn"" href=""{{DashboardUrl}}"">View Full Dashboard</a></p></div>"
        );
        var reportAr = Wrap(
            @"<div class=""header""><h1>📊 التقرير الشهري — {{MonthName}} {{Year}}</h1></div><div class=""body-content""><p>مرحبًا <strong>{{Name}}</strong>،</p><p>إليك ملخص نشاطك:</p><table width=""100%"" cellpadding=""0"" cellspacing=""8"" style=""margin:16px 0""><tr><td style=""background:#eff6ff;border-radius:8px;padding:20px;text-align:center;width:33%""><div style=""font-size:28px;font-weight:700;color:#3b82f6"">{{TotalUsers}}</div><div style=""font-size:12px;color:#64748b;margin-top:4px"">إجمالي المستخدمين</div></td><td style=""background:#f0fdf4;border-radius:8px;padding:20px;text-align:center;width:33%""><div style=""font-size:28px;font-weight:700;color:#22c55e"">+{{NewUsers}}</div><div style=""font-size:12px;color:#64748b;margin-top:4px"">مستخدمون جدد</div></td><td style=""background:#fef3c7;border-radius:8px;padding:20px;text-align:center;width:33%""><div style=""font-size:28px;font-weight:700;color:#f59e0b"">{{TotalEmails}}</div><div style=""font-size:12px;color:#64748b;margin-top:4px"">رسائل مرسلة</div></td></tr></table><p style=""text-align:center;padding:16px 0""><a class=""btn"" href=""{{DashboardUrl}}"">عرض لوحة التحكم</a></p></div>",
            "rtl"
        );

        // ── Placeholder schemas ──
        const string schWelcome =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed Hassan""},{""key"":""Username"",""type"":""text"",""required"":true,""sample"":""ahmed.admin""},{""key"":""CompanyName"",""type"":""text"",""required"":true,""sample"":""SCRIPE""},{""key"":""LoginUrl"",""type"":""text"",""required"":false,""sample"":""https://admin.scripe.org/login""}]";
        const string schReset =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""ResetUrl"",""type"":""text"",""required"":true,""sample"":""https://admin.scripe.org/reset?token=abc""},{""key"":""ExpiryHours"",""type"":""number"",""required"":false,""sample"":""1""}]";
        const string schVerify =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""VerificationUrl"",""type"":""text"",""required"":true,""sample"":""https://admin.scripe.org/verify?token=xyz""}]";
        const string schInvoice =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""InvoiceNumber"",""type"":""text"",""required"":true,""sample"":""INV-2026-001""},{""key"":""Amount"",""type"":""text"",""required"":true,""sample"":""$299.00""},{""key"":""DueDate"",""type"":""date"",""required"":true,""sample"":""2026-03-01""},{""key"":""DownloadUrl"",""type"":""text"",""required"":false,""sample"":""https://admin.scripe.org/invoices/INV-2026-001.pdf""}]";
        const string schAccount =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""ChangeDescription"",""type"":""text"",""required"":true,""sample"":""Your email address was changed""},{""key"":""ChangedAt"",""type"":""text"",""required"":true,""sample"":""Feb 16, 2026 at 3:45 PM""}]";
        const string schSystem =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""Title"",""type"":""text"",""required"":true,""sample"":""Scheduled Maintenance""},{""key"":""Message"",""type"":""text"",""required"":true,""sample"":""The system will be under maintenance on Saturday.""},{""key"":""ActionUrl"",""type"":""text"",""required"":false,""sample"":""https://admin.scripe.org/status""},{""key"":""ActionLabel"",""type"":""text"",""required"":false,""sample"":""View Status""}]";
        const string schInvite =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""InviterName"",""type"":""text"",""required"":true,""sample"":""Sara Ali""},{""key"":""CompanyName"",""type"":""text"",""required"":true,""sample"":""SCRIPE""},{""key"":""InviteUrl"",""type"":""text"",""required"":true,""sample"":""https://admin.scripe.org/invite?token=abc""},{""key"":""ExpiryDays"",""type"":""number"",""required"":false,""sample"":""7""}]";
        const string schSub =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""PlanName"",""type"":""text"",""required"":true,""sample"":""Professional""},{""key"":""RenewalDate"",""type"":""date"",""required"":true,""sample"":""2026-03-15""},{""key"":""Amount"",""type"":""text"",""required"":true,""sample"":""$49.99/mo""},{""key"":""RenewUrl"",""type"":""text"",""required"":false,""sample"":""https://admin.scripe.org/billing""}]";
        const string schOtp =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""OtpCode"",""type"":""text"",""required"":true,""sample"":""847291""},{""key"":""ExpiryMinutes"",""type"":""number"",""required"":true,""sample"":""10""}]";
        const string schReport =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""MonthName"",""type"":""text"",""required"":true,""sample"":""February""},{""key"":""Year"",""type"":""text"",""required"":true,""sample"":""2026""},{""key"":""TotalUsers"",""type"":""number"",""required"":false,""sample"":""1284""},{""key"":""NewUsers"",""type"":""number"",""required"":false,""sample"":""47""},{""key"":""TotalEmails"",""type"":""number"",""required"":false,""sample"":""312""},{""key"":""DashboardUrl"",""type"":""text"",""required"":false,""sample"":""https://admin.scripe.org/dashboard""}]";

        return new List<MessageTemplate>
        {
            T(
                n,
                "welcome-email",
                "en",
                "Welcome to {{CompanyName}}!",
                welcomeEn,
                "Sent when a new admin account is created.",
                schWelcome,
                DesignVarsEn
            ),
            T(
                n,
                "welcome-email",
                "ar",
                "مرحبًا بك في {{CompanyName}}!",
                welcomeAr,
                "يُرسل عند إنشاء حساب مشرف جديد.",
                schWelcome,
                DesignVarsAr
            ),
            T(
                n,
                "password-reset",
                "en",
                "Password Reset Request",
                resetEn,
                "Sent when a password reset is requested.",
                schReset,
                DesignVarsEn
            ),
            T(
                n,
                "password-reset",
                "ar",
                "طلب إعادة تعيين كلمة المرور",
                resetAr,
                "يُرسل عند طلب إعادة تعيين كلمة المرور.",
                schReset,
                DesignVarsAr
            ),
            T(
                n,
                "email-verification",
                "en",
                "Verify Your Email Address",
                verifyEn,
                "Sent to verify a new email address.",
                schVerify,
                DesignVarsEn
            ),
            T(
                n,
                "email-verification",
                "ar",
                "تأكيد عنوان بريدك الإلكتروني",
                verifyAr,
                "يُرسل لتأكيد عنوان البريد الإلكتروني.",
                schVerify,
                DesignVarsAr
            ),
            T(
                n,
                "invoice-notification",
                "en",
                "Invoice #{{InvoiceNumber}} from {{CompanyName}}",
                invoiceEn,
                "Payment receipt / invoice notification.",
                schInvoice,
                DesignVarsEn
            ),
            T(
                n,
                "invoice-notification",
                "ar",
                "فاتورة #{{InvoiceNumber}} من {{CompanyName}}",
                invoiceAr,
                "إشعار فاتورة / إيصال دفع.",
                schInvoice,
                DesignVarsAr
            ),
            T(
                n,
                "account-update",
                "en",
                "Your Account Has Been Updated",
                accountEn,
                "Sent when account settings are changed.",
                schAccount,
                DesignVarsEn
            ),
            T(
                n,
                "account-update",
                "ar",
                "تم تحديث حسابك",
                accountAr,
                "يُرسل عند تغيير إعدادات الحساب.",
                schAccount,
                DesignVarsAr
            ),
            T(
                n,
                "system-notification",
                "en",
                "{{Title}}",
                sysEn,
                "General system alerts.",
                schSystem,
                DesignVarsEn
            ),
            T(
                n,
                "system-notification",
                "ar",
                "{{Title}}",
                sysAr,
                "إشعارات النظام العامة.",
                schSystem,
                DesignVarsAr
            ),
            T(
                n,
                "invitation-email",
                "en",
                "You've Been Invited to {{CompanyName}}",
                inviteEn,
                "Sent when a user is invited.",
                schInvite,
                DesignVarsEn
            ),
            T(
                n,
                "invitation-email",
                "ar",
                "لقد تمت دعوتك إلى {{CompanyName}}",
                inviteAr,
                "يُرسل عند دعوة مستخدم.",
                schInvite,
                DesignVarsAr
            ),
            T(
                n,
                "subscription-renewal",
                "en",
                "Your Subscription is Expiring Soon",
                subEn,
                "Sent before subscription renewal.",
                schSub,
                DesignVarsEn
            ),
            T(
                n,
                "subscription-renewal",
                "ar",
                "اشتراكك على وشك الانتهاء",
                subAr,
                "يُرسل قبل تاريخ تجديد الاشتراك.",
                schSub,
                DesignVarsAr
            ),
            T(
                n,
                "two-factor-code",
                "en",
                "Your Verification Code",
                otpEn,
                "2FA / OTP verification code.",
                schOtp,
                DesignVarsEn
            ),
            T(
                n,
                "two-factor-code",
                "ar",
                "رمز التحقق الخاص بك",
                otpAr,
                "رمز التحقق الثنائي.",
                schOtp,
                DesignVarsAr
            ),
            T(
                n,
                "monthly-report",
                "en",
                "Your Monthly Activity Report — {{MonthName}} {{Year}}",
                reportEn,
                "Monthly activity summary.",
                schReport,
                DesignVarsEn
            ),
            T(
                n,
                "monthly-report",
                "ar",
                "تقرير نشاطك الشهري — {{MonthName}} {{Year}}",
                reportAr,
                "ملخص النشاط الشهري.",
                schReport,
                DesignVarsAr
            ),
        };
    }
}
