// FILE-EXCEPTION: file length
using Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using static Core.Application.Emails.ScripeEmailTheme;
using Tone = Core.Application.Emails.EmailTone;

namespace Communication.Infrastructure.Persistence.Seeding;

/// <summary>
/// Provides SCRIPE-branded HTML email templates for database seeding.
/// 10 templates × 2 languages (EN + AR) = 20 records.
/// Idempotent upsert — runs on every boot. For each (Key, Language) pair it diff-syncs
/// Body/Subject/Description/PlaceholderSchema/DesignVariables against the existing global
/// (TenantId == null) row, updating only the fields that changed and inserting rows that
/// don't exist yet. Tenant-cloned overrides are never touched.
///
/// Visual design comes from <see cref="Core.Application.Emails.ScripeEmailTheme"/> —
/// the shared brand design system (Signal Lime on a Void/Ink canvas, flat matte panels,
/// SCRIPE logo header). All placeholders ({{Name}}, {{ResetUrl}}, …) are unchanged from
/// the previous template generation for full backward compatibility.
/// </summary>
public static class MessageTemplateSeeder
{
    /// <summary>
    /// Syncs the global (TenantId == null) message templates to the current definitions
    /// in <see cref="GetAll"/>. Idempotent upsert, not seed-once: safe to call on every boot.
    /// </summary>
    public static async Task SyncAsync(
        CommunicationDbContext context,
        ILogger logger,
        CancellationToken ct,
        string? logoUrl = null
    )
    {
        logger.LogInformation("Syncing/Seeding message templates...");
        var templates = GetAll(logoUrl);
        var existingTemplates = await context
            .Set<MessageTemplate>()
            .Where(t => t.TenantId == null) // only touch global templates
            .ToListAsync(ct);

        var existingMap = existingTemplates
            .GroupBy(t => (t.Key, t.Language))
            .ToDictionary(g => g.Key, g => g.First());

        int created = 0;
        int updated = 0;

        foreach (var t in templates)
        {
            if (existingMap.TryGetValue((t.Key, t.Language), out var existing))
            {
                bool changed = false;
                if (existing.Body != t.Body)
                {
                    existing.Body = t.Body;
                    changed = true;
                }
                if (existing.Subject != t.Subject)
                {
                    existing.Subject = t.Subject;
                    changed = true;
                }
                if (existing.Description != t.Description)
                {
                    existing.Description = t.Description;
                    changed = true;
                }
                if (existing.PlaceholderSchema != t.PlaceholderSchema)
                {
                    existing.PlaceholderSchema = t.PlaceholderSchema;
                    changed = true;
                }
                if (existing.DesignVariables != t.DesignVariables)
                {
                    existing.DesignVariables = t.DesignVariables;
                    changed = true;
                }

                if (changed)
                {
                    existing.Version++;
                    existing.ModifiedAt = DateTime.UtcNow;
                    context.Set<MessageTemplate>().Update(existing);
                    updated++;
                }
            }
            else
            {
                await context.Set<MessageTemplate>().AddAsync(t, ct);
                created++;
            }
        }

        if (created > 0 || updated > 0)
        {
            await context.SaveChangesAsync(ct);
        }

        logger.LogInformation(
            "Message templates seeding complete ({Created} created, {Updated} updated)",
            created,
            updated
        );
    }

    private const string DesignVarsEn =
        @"{""primaryColor"":""#C6FF00"",""primaryForeground"":""#0D0D0E"",""secondaryColor"":""#3F4347"",""backgroundColor"":""#050506"",""textColor"":""#F7F8F5"",""fontFamily"":""'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif"",""headerFontSize"":""25"",""bodyFontSize"":""15"",""borderRadius"":""16"",""logoUrl"":"""",""footerText"":""© {{CurrentYear}} SCRIPE. All rights reserved.""}";

    private const string DesignVarsAr =
        @"{""primaryColor"":""#C6FF00"",""primaryForeground"":""#0D0D0E"",""secondaryColor"":""#3F4347"",""backgroundColor"":""#050506"",""textColor"":""#F7F8F5"",""fontFamily"":""'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif"",""headerFontSize"":""25"",""bodyFontSize"":""15"",""borderRadius"":""16"",""logoUrl"":"""",""footerText"":""© {{CurrentYear}} سكرايب. جميع الحقوق محفوظة.""}";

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

    public static List<MessageTemplate> GetAll(string? logoUrl = null)
    {
        var n = DateTime.UtcNow;

        // Shared shells — no sender ever supplies a {{FooterText}} value (verified repo-wide),
        // so footerNote is left unset and Page() falls back to its own localized automated-
        // message copy instead of shipping a guaranteed-empty paragraph.
        string En(string title, string tagline, string inner, string preheader) =>
            Page(title, tagline, inner, logoUrl, rtl: false, preheader: preheader);

        string Ar(string title, string tagline, string inner, string preheader) =>
            Page(title, tagline, inner, logoUrl, rtl: true, preheader: preheader);

        // ── 1. Welcome ──
        var welcomeEn = En(
            "Welcome aboard! 🎉",
            "Your workspace is ready to go",
            P("Hello " + Strong("{{Name}}") + ",")
                + P(
                    "Great news — your account has been created successfully and your workspace is ready. Here are your sign-in details:"
                )
                + Card(
                    Rows(Row("Username", "{{Username}}"), Row("Organization", "{{CompanyName}}")),
                    "Account Details"
                )
                + Button("{{LoginUrl}}", "Open Your Dashboard →")
                + Muted(
                    "Need a hand getting started? Just reply to this email — we're happy to help."
                ),
            "Your account is ready — sign in to get started."
        );
        var welcomeAr = Ar(
            "مرحبًا بك! 🎉",
            "مساحة عملك جاهزة للانطلاق",
            P("مرحبًا " + Strong("{{Name}}") + "،", rtl: true)
                + P(
                    "أخبار رائعة — تم إنشاء حسابك بنجاح ومساحة عملك جاهزة. إليك بيانات تسجيل الدخول:",
                    rtl: true
                )
                + Card(
                    Rows(
                        Row("اسم المستخدم", "{{Username}}", rtl: true),
                        Row("المؤسسة", "{{CompanyName}}", rtl: true)
                    ),
                    "بيانات الحساب",
                    rtl: true
                )
                + Button("{{LoginUrl}}", "فتح لوحة التحكم ←", rtl: true)
                + Muted(
                    "هل تحتاج إلى مساعدة للبدء؟ ما عليك سوى الرد على هذه الرسالة — يسعدنا مساعدتك.",
                    rtl: true
                ),
            "حسابك جاهز — سجّل دخولك للبدء."
        );

        // ── 2. Password reset ──
        var resetEn = En(
            "Reset your password",
            "A secure link to get you back in",
            P("Hello " + Strong("{{Name}}") + ",")
                + P(
                    "We received a request to reset the password for your account. Click the button below to choose a new password:"
                )
                + Button("{{ResetUrl}}", "Reset Password")
                + Callout(
                    "⏳ For your security, this link expires in <strong>{{ExpiryMinutes}} minute(s)</strong> and can only be used once.",
                    Tone.Brand
                )
                + Muted(
                    "Didn't request this? You can safely ignore this email — your password will not change."
                ),
            "Reset your password — this link expires soon."
        );
        var resetAr = Ar(
            "إعادة تعيين كلمة المرور",
            "رابط آمن لاستعادة الوصول إلى حسابك",
            P("مرحبًا " + Strong("{{Name}}") + "،", rtl: true)
                + P(
                    "تلقينا طلبًا لإعادة تعيين كلمة المرور الخاصة بحسابك. اضغط على الزر أدناه لاختيار كلمة مرور جديدة:",
                    rtl: true
                )
                + Button("{{ResetUrl}}", "إعادة تعيين كلمة المرور", rtl: true)
                + Callout(
                    "⏳ لحمايتك، تنتهي صلاحية هذا الرابط خلال <strong>{{ExpiryMinutes}} دقيقة</strong> ويمكن استخدامه مرة واحدة فقط.",
                    Tone.Brand,
                    rtl: true
                )
                + Muted(
                    "لم تطلب ذلك؟ يمكنك تجاهل هذه الرسالة بأمان — لن يتم تغيير كلمة المرور الخاصة بك.",
                    rtl: true
                ),
            "إعادة تعيين كلمة المرور — تنتهي صلاحية الرابط قريبًا."
        );

        // ── 3. Email verification ──
        var verifyEn = En(
            "Verify your email",
            "One quick step to secure your account",
            P("Hello " + Strong("{{Name}}") + ",")
                + P("Please confirm that this is your email address by clicking the button below:")
                + Button("{{VerificationUrl}}", "Verify Email Address")
                + Muted("If you didn't create an account, you can safely ignore this email."),
            "Confirm your email address to activate your account."
        );
        var verifyAr = Ar(
            "تأكيد بريدك الإلكتروني",
            "خطوة سريعة واحدة لتأمين حسابك",
            P("مرحبًا " + Strong("{{Name}}") + "،", rtl: true)
                + P("يرجى تأكيد أن هذا هو عنوان بريدك الإلكتروني بالضغط على الزر أدناه:", rtl: true)
                + Button("{{VerificationUrl}}", "تأكيد البريد الإلكتروني", rtl: true)
                + Muted("إذا لم تقم بإنشاء حساب، يمكنك تجاهل هذه الرسالة بأمان.", rtl: true),
            "أكّد عنوان بريدك الإلكتروني لتفعيل حسابك."
        );

        // ── 4. Invoice notification ──
        var invoiceEn = En(
            "Invoice {{InvoiceNumber}}",
            "Your payment receipt is ready",
            P("Hello " + Strong("{{Name}}") + ",")
                + P("Thank you for your payment. Here's a summary of your invoice:")
                + Card(
                    Rows(
                        Row("Invoice No.", "{{InvoiceNumber}}"),
                        Row("Due Date", "{{DueDate}}"),
                        Row("Amount", "{{Amount}}", highlight: true)
                    ),
                    "Invoice Summary"
                )
                + Button("{{DownloadUrl}}", "Download PDF Invoice")
                + Muted(
                    "Keep this email for your records. Questions about billing? Reply and we'll sort it out."
                ),
            "Your invoice {{InvoiceNumber}} is ready to download."
        );
        var invoiceAr = Ar(
            "فاتورة {{InvoiceNumber}}",
            "إيصال الدفع الخاص بك جاهز",
            P("مرحبًا " + Strong("{{Name}}") + "،", rtl: true)
                + P("شكرًا لك على الدفع. إليك ملخص الفاتورة:", rtl: true)
                + Card(
                    Rows(
                        Row("رقم الفاتورة", "{{InvoiceNumber}}", rtl: true),
                        Row("تاريخ الاستحقاق", "{{DueDate}}", rtl: true),
                        Row("المبلغ", "{{Amount}}", highlight: true, rtl: true)
                    ),
                    "ملخص الفاتورة",
                    rtl: true
                )
                + Button("{{DownloadUrl}}", "تحميل الفاتورة PDF", rtl: true)
                + Muted(
                    "احتفظ بهذه الرسالة لسجلاتك. لديك سؤال حول الفوترة؟ رُد على الرسالة وسنساعدك.",
                    rtl: true
                ),
            "فاتورتك {{InvoiceNumber}} جاهزة للتحميل."
        );

        // ── 5. Account update ──
        var accountEn = En(
            "Your account was updated",
            "A recent change was made to your account",
            P("Hello " + Strong("{{Name}}") + ",")
                + P(
                    "We're letting you know that the following change was just made to your account:"
                )
                + Card(
                    Rows(Row("Change", "{{ChangeDescription}}"), Row("Date", "{{ChangedAt}}")),
                    "Change Details"
                )
                + Callout(
                    "🛡️ If you did not make this change, please contact support immediately and secure your account.",
                    Tone.Danger
                ),
            "A change was made to your account — review the details."
        );
        var accountAr = Ar(
            "تم تحديث حسابك",
            "تم إجراء تغيير حديث على حسابك",
            P("مرحبًا " + Strong("{{Name}}") + "،", rtl: true)
                + P("نود إعلامك بأن التغيير التالي قد تم على حسابك للتو:", rtl: true)
                + Card(
                    Rows(
                        Row("التغيير", "{{ChangeDescription}}", rtl: true),
                        Row("التاريخ", "{{ChangedAt}}", rtl: true)
                    ),
                    "تفاصيل التغيير",
                    rtl: true
                )
                + Callout(
                    "🛡️ إذا لم تقم بهذا التغيير، يرجى التواصل مع الدعم فورًا وتأمين حسابك.",
                    Tone.Danger,
                    rtl: true
                ),
            "تم إجراء تغيير على حسابك — راجع التفاصيل."
        );

        // ── 6. System notification ──
        var sysEn = En(
            "{{Title}}",
            "A notification from your platform",
            P("Hello " + Strong("{{Name}}") + ",")
                + Card(P("{{Message}}"))
                + Button("{{ActionUrl}}", "{{ActionLabel}}"),
            "{{Title}}"
        );
        var sysAr = Ar(
            "{{Title}}",
            "إشعار من منصتك",
            P("مرحبًا " + Strong("{{Name}}") + "،", rtl: true)
                + Card(P("{{Message}}", rtl: true), rtl: true)
                + Button("{{ActionUrl}}", "{{ActionLabel}}", rtl: true),
            "{{Title}}"
        );

        // ── 7. Invitation ──
        var inviteEn = En(
            "You're invited! 🤝",
            "Join your team on {{CompanyName}}",
            P("Hello " + Strong("{{Name}}") + ",")
                + P(
                    Strong("{{InviterName}}")
                        + " has invited you to join "
                        + Em("{{CompanyName}}")
                        + ". Accept the invitation to set up your account and start collaborating:"
                )
                + Button("{{InviteUrl}}", "Accept Invitation")
                + Callout(
                    "⏳ This invitation expires in <strong>{{ExpiryDays}} day(s)</strong>. After that, you'll need to request a new one.",
                    Tone.Brand
                )
                + Muted("Not expecting this invite? You can safely ignore this email."),
            "{{InviterName}} invited you to join {{CompanyName}}."
        );
        var inviteAr = Ar(
            "لقد تمت دعوتك! 🤝",
            "انضم إلى فريقك في {{CompanyName}}",
            P("مرحبًا " + Strong("{{Name}}") + "،", rtl: true)
                + P(
                    "قام "
                        + Strong("{{InviterName}}")
                        + " بدعوتك للانضمام إلى "
                        + Em("{{CompanyName}}")
                        + ". اقبل الدعوة لإعداد حسابك وبدء التعاون:",
                    rtl: true
                )
                + Button("{{InviteUrl}}", "قبول الدعوة", rtl: true)
                + Callout(
                    "⏳ تنتهي هذه الدعوة خلال <strong>{{ExpiryDays}} يوم/يومين/أيام</strong>. بعد ذلك ستحتاج إلى طلب دعوة جديدة.",
                    Tone.Brand,
                    rtl: true
                )
                + Muted("لم تتوقع هذه الدعوة؟ يمكنك تجاهل هذه الرسالة بأمان.", rtl: true),
            "دعاك {{InviterName}} للانضمام إلى {{CompanyName}}."
        );

        // ── 8. Subscription renewal ──
        var subEn = En(
            "Your subscription renews soon",
            "A quick heads-up about your plan",
            P("Hello " + Strong("{{Name}}") + ",")
                + P("Your subscription is approaching its renewal date. Here's a quick summary:")
                + Card(
                    Rows(
                        Row("Plan", "{{PlanName}}"),
                        Row("Renewal Date", "{{RenewalDate}}"),
                        Row("Amount", "{{Amount}}", highlight: true)
                    ),
                    "Subscription Summary"
                )
                + Button("{{RenewUrl}}", "Manage Subscription")
                + Muted(
                    "No action is needed if you'd like to keep your current plan — it will renew automatically."
                ),
            "Your {{PlanName}} plan renews on {{RenewalDate}}."
        );
        var subAr = Ar(
            "اشتراكك سيتجدد قريبًا",
            "تنبيه سريع بخصوص خطتك",
            P("مرحبًا " + Strong("{{Name}}") + "،", rtl: true)
                + P("يقترب اشتراكك من تاريخ التجديد. إليك ملخص سريع:", rtl: true)
                + Card(
                    Rows(
                        Row("الخطة", "{{PlanName}}", rtl: true),
                        Row("تاريخ التجديد", "{{RenewalDate}}", rtl: true),
                        Row("المبلغ", "{{Amount}}", highlight: true, rtl: true)
                    ),
                    "ملخص الاشتراك",
                    rtl: true
                )
                + Button("{{RenewUrl}}", "إدارة الاشتراك", rtl: true)
                + Muted(
                    "لا حاجة لأي إجراء إذا كنت ترغب في الاحتفاظ بخطتك الحالية — سيتم التجديد تلقائيًا.",
                    rtl: true
                ),
            "خطتك {{PlanName}} ستتجدد في {{RenewalDate}}."
        );

        // ── 9. Two-factor / OTP code ──
        var otpEn = En(
            "Your verification code",
            "One-time security code for your sign-in",
            P("Hello " + Strong("{{Name}}") + ",")
                + P("Use the code below to complete your sign-in:")
                + CodeBox("{{OtpCode}}")
                + Callout(
                    "⏳ This code expires in <strong>{{ExpiryMinutes}} minutes</strong> and can only be used once. Never share it with anyone.",
                    Tone.Brand
                )
                + Muted(
                    "Didn't request this code? Someone may be trying to access your account — secure it immediately."
                ),
            "Your one-time verification code is inside."
        );
        var otpAr = Ar(
            "رمز التحقق الخاص بك",
            "رمز أمان لمرة واحدة لتسجيل دخولك",
            P("مرحبًا " + Strong("{{Name}}") + "،", rtl: true)
                + P("استخدم الرمز أدناه لإكمال تسجيل دخولك:", rtl: true)
                + CodeBox("{{OtpCode}}", rtl: true)
                + Callout(
                    "⏳ تنتهي صلاحية هذا الرمز خلال <strong>{{ExpiryMinutes}} دقيقة/دقيقتين/دقائق</strong> ويمكن استخدامه مرة واحدة فقط. لا تشاركه مع أي شخص.",
                    Tone.Brand,
                    rtl: true
                )
                + Muted(
                    "لم تطلب هذا الرمز؟ قد يحاول شخص ما الوصول إلى حسابك — قم بتأمينه فورًا.",
                    rtl: true
                ),
            "رمز التحقق لمرة واحدة بالداخل."
        );

        // ── 10. Monthly report ──
        var reportEn = En(
            "Your {{MonthName}} {{Year}} report 📊",
            "Here's how your platform performed",
            P("Hello " + Strong("{{Name}}") + ",")
                + P(
                    "Your monthly activity summary for "
                        + Strong("{{MonthName}} {{Year}}")
                        + " is ready:"
                )
                + Metrics(
                    ("{{TotalUsers}}", "Total Users", Tone.Brand),
                    ("+{{NewUsers}}", "New Users", Tone.Success),
                    ("{{TotalEmails}}", "Emails Sent", Tone.Info)
                )
                + Button("{{DashboardUrl}}", "View Full Dashboard →")
                + Muted(
                    "Want deeper insights? Open the analytics dashboard for trends, breakdowns and exports."
                ),
            "Your {{MonthName}} {{Year}} activity report is ready."
        );
        var reportAr = Ar(
            "تقرير {{MonthName}} {{Year}} 📊",
            "إليك أداء منصتك هذا الشهر",
            P("مرحبًا " + Strong("{{Name}}") + "،", rtl: true)
                + P(
                    "ملخص نشاطك الشهري لـ " + Strong("{{MonthName}} {{Year}}") + " جاهز:",
                    rtl: true
                )
                + Metrics(
                    rtl: true,
                    ("{{TotalUsers}}", "إجمالي المستخدمين", Tone.Brand),
                    ("+{{NewUsers}}", "مستخدمون جدد", Tone.Success),
                    ("{{TotalEmails}}", "رسائل مرسلة", Tone.Info)
                )
                + Button("{{DashboardUrl}}", "عرض لوحة التحكم ←", rtl: true)
                + Muted(
                    "هل تريد رؤى أعمق؟ افتح لوحة التحليلات للاطلاع على الاتجاهات والتفاصيل والتصدير.",
                    rtl: true
                ),
            "تقرير نشاطك لشهر {{MonthName}} {{Year}} جاهز."
        );

        // ── Placeholder schemas (keys/types unchanged — backward compatible).
        // Where the English sample is locale-specific (month names, currency, English
        // sentences), a sibling *Ar schema carries an Arabic-appropriate sample instead.
        // Values that are locale-neutral either way (proper names, URLs, codes, ISO dates)
        // are shared verbatim between languages. ──
        const string schWelcome =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed Hassan""},{""key"":""Username"",""type"":""text"",""required"":true,""sample"":""ahmed.admin""},{""key"":""CompanyName"",""type"":""text"",""required"":true,""sample"":""SCRIPE""},{""key"":""LoginUrl"",""type"":""text"",""required"":false,""sample"":""https://admin.scripe.org/login""}]";
        const string schReset =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""ResetUrl"",""type"":""text"",""required"":true,""sample"":""https://admin.scripe.org/reset-password#token=abc""},{""key"":""ExpiryMinutes"",""type"":""number"",""required"":false,""sample"":""15""}]";
        const string schVerify =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""VerificationUrl"",""type"":""text"",""required"":true,""sample"":""https://admin.scripe.org/verify?token=xyz""}]";
        const string schInvoice =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""CompanyName"",""type"":""text"",""required"":true,""sample"":""SCRIPE""},{""key"":""InvoiceNumber"",""type"":""text"",""required"":true,""sample"":""INV-2026-001""},{""key"":""Amount"",""type"":""text"",""required"":true,""sample"":""$299.00""},{""key"":""DueDate"",""type"":""date"",""required"":true,""sample"":""2026-03-01""},{""key"":""DownloadUrl"",""type"":""text"",""required"":false,""sample"":""https://admin.scripe.org/invoices/INV-2026-001.pdf""}]";
        const string schInvoiceAr =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""CompanyName"",""type"":""text"",""required"":true,""sample"":""سكرايب""},{""key"":""InvoiceNumber"",""type"":""text"",""required"":true,""sample"":""INV-2026-001""},{""key"":""Amount"",""type"":""text"",""required"":true,""sample"":""299.00 ج.م""},{""key"":""DueDate"",""type"":""date"",""required"":true,""sample"":""2026-03-01""},{""key"":""DownloadUrl"",""type"":""text"",""required"":false,""sample"":""https://admin.scripe.org/invoices/INV-2026-001.pdf""}]";
        const string schAccount =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""ChangeDescription"",""type"":""text"",""required"":true,""sample"":""Your email address was changed""},{""key"":""ChangedAt"",""type"":""text"",""required"":true,""sample"":""Feb 16, 2026 at 3:45 PM""}]";
        const string schAccountAr =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""ChangeDescription"",""type"":""text"",""required"":true,""sample"":""تم تغيير عنوان بريدك الإلكتروني""},{""key"":""ChangedAt"",""type"":""text"",""required"":true,""sample"":""16 فبراير 2026، الساعة 3:45 مساءً""}]";
        const string schSystem =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""Title"",""type"":""text"",""required"":true,""sample"":""Scheduled Maintenance""},{""key"":""Message"",""type"":""text"",""required"":true,""sample"":""The system will be under maintenance on Saturday.""},{""key"":""ActionUrl"",""type"":""text"",""required"":false,""sample"":""https://admin.scripe.org/status""},{""key"":""ActionLabel"",""type"":""text"",""required"":false,""sample"":""View Status""}]";
        const string schSystemAr =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""Title"",""type"":""text"",""required"":true,""sample"":""صيانة مجدولة""},{""key"":""Message"",""type"":""text"",""required"":true,""sample"":""سيكون النظام تحت الصيانة يوم السبت.""},{""key"":""ActionUrl"",""type"":""text"",""required"":false,""sample"":""https://admin.scripe.org/status""},{""key"":""ActionLabel"",""type"":""text"",""required"":false,""sample"":""عرض الحالة""}]";
        const string schInvite =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""InviterName"",""type"":""text"",""required"":true,""sample"":""Sara Ali""},{""key"":""CompanyName"",""type"":""text"",""required"":true,""sample"":""SCRIPE""},{""key"":""InviteUrl"",""type"":""text"",""required"":true,""sample"":""https://admin.scripe.org/invite?token=abc""},{""key"":""ExpiryDays"",""type"":""number"",""required"":false,""sample"":""7""}]";
        const string schSub =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""PlanName"",""type"":""text"",""required"":true,""sample"":""Professional""},{""key"":""RenewalDate"",""type"":""date"",""required"":true,""sample"":""2026-03-15""},{""key"":""Amount"",""type"":""text"",""required"":true,""sample"":""$49.99/mo""},{""key"":""RenewUrl"",""type"":""text"",""required"":false,""sample"":""https://admin.scripe.org/billing""}]";
        const string schSubAr =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""PlanName"",""type"":""text"",""required"":true,""sample"":""احترافي""},{""key"":""RenewalDate"",""type"":""date"",""required"":true,""sample"":""2026-03-15""},{""key"":""Amount"",""type"":""text"",""required"":true,""sample"":""49.99 ج.م/شهريًا""},{""key"":""RenewUrl"",""type"":""text"",""required"":false,""sample"":""https://admin.scripe.org/billing""}]";
        const string schOtp =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""OtpCode"",""type"":""text"",""required"":true,""sample"":""847291""},{""key"":""ExpiryMinutes"",""type"":""number"",""required"":true,""sample"":""10""}]";
        const string schReport =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""MonthName"",""type"":""text"",""required"":true,""sample"":""February""},{""key"":""Year"",""type"":""text"",""required"":true,""sample"":""2026""},{""key"":""TotalUsers"",""type"":""number"",""required"":false,""sample"":""1284""},{""key"":""NewUsers"",""type"":""number"",""required"":false,""sample"":""47""},{""key"":""TotalEmails"",""type"":""number"",""required"":false,""sample"":""312""},{""key"":""DashboardUrl"",""type"":""text"",""required"":false,""sample"":""https://admin.scripe.org/dashboard""}]";
        const string schReportAr =
            @"[{""key"":""Name"",""type"":""text"",""required"":true,""sample"":""Ahmed""},{""key"":""MonthName"",""type"":""text"",""required"":true,""sample"":""فبراير""},{""key"":""Year"",""type"":""text"",""required"":true,""sample"":""2026""},{""key"":""TotalUsers"",""type"":""number"",""required"":false,""sample"":""1284""},{""key"":""NewUsers"",""type"":""number"",""required"":false,""sample"":""47""},{""key"":""TotalEmails"",""type"":""number"",""required"":false,""sample"":""312""},{""key"":""DashboardUrl"",""type"":""text"",""required"":false,""sample"":""https://admin.scripe.org/dashboard""}]";

        return new List<MessageTemplate>
        {
            T(
                n,
                "welcome-email",
                "en",
                "Welcome to {{CompanyName}}! 🎉",
                welcomeEn,
                "Sent when a new admin account is created.",
                schWelcome,
                DesignVarsEn
            ),
            T(
                n,
                "welcome-email",
                "ar",
                "مرحبًا بك في {{CompanyName}}! 🎉",
                welcomeAr,
                "يُرسل عند إنشاء حساب مشرف جديد.",
                schWelcome,
                DesignVarsAr
            ),
            T(
                n,
                "password-reset",
                "en",
                "Reset your password",
                resetEn,
                "Sent when a password reset is requested.",
                schReset,
                DesignVarsEn
            ),
            T(
                n,
                "password-reset",
                "ar",
                "إعادة تعيين كلمة المرور",
                resetAr,
                "يُرسل عند طلب إعادة تعيين كلمة المرور.",
                schReset,
                DesignVarsAr
            ),
            T(
                n,
                "email-verification",
                "en",
                "Verify your email address",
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
                "Invoice {{InvoiceNumber}} from {{CompanyName}}",
                invoiceEn,
                "Payment receipt / invoice notification.",
                schInvoice,
                DesignVarsEn
            ),
            T(
                n,
                "invoice-notification",
                "ar",
                "فاتورة {{InvoiceNumber}} من {{CompanyName}}",
                invoiceAr,
                "إشعار فاتورة / إيصال دفع.",
                schInvoiceAr,
                DesignVarsAr
            ),
            T(
                n,
                "account-update",
                "en",
                "Your account has been updated",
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
                schAccountAr,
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
                schSystemAr,
                DesignVarsAr
            ),
            T(
                n,
                "invitation-email",
                "en",
                "You've been invited to {{CompanyName}}",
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
                "Your subscription renews soon",
                subEn,
                "Sent before subscription renewal.",
                schSub,
                DesignVarsEn
            ),
            T(
                n,
                "subscription-renewal",
                "ar",
                "اشتراكك سيتجدد قريبًا",
                subAr,
                "يُرسل قبل تاريخ تجديد الاشتراك.",
                schSubAr,
                DesignVarsAr
            ),
            T(
                n,
                "two-factor-code",
                "en",
                "Your verification code",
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
                "Your monthly activity report — {{MonthName}} {{Year}}",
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
                schReportAr,
                DesignVarsAr
            ),
        };
    }
}
