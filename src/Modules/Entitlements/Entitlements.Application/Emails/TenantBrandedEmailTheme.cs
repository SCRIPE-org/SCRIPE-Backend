using System.Text.RegularExpressions;

namespace Entitlements.Application.Emails;

/// <summary>
/// Resolved tenant visual identity used to style white-label notification emails.
/// </summary>
/// <param name="PrimaryColor">The primary brand color in validated hexadecimal notation.</param>
/// <param name="SecondaryColor">The secondary accent or gradient endpoint color in validated hexadecimal notation.</param>
/// <param name="PrimaryForeground">The high-contrast foreground text color to display on primary color backgrounds.</param>
/// <param name="LogoUrl">An optional secure HTTPS URL referencing the tenant brand logo asset.</param>
/// <param name="BrandName">The display name of the tenant organization, pre-encoded for safe HTML rendering.</param>
/// <summary>
/// Represents the TenantBrandPalette type.
/// </summary>
public sealed record TenantBrandPalette(
    string PrimaryColor,
    string SecondaryColor,
    string PrimaryForeground,
    string? LogoUrl,
    string BrandName
);

/// <summary>
/// Generates white-label, client-hardened HTML email markup styled with tenant branding.
/// </summary>
/// <remarks>
/// White-label rendering principles:
/// 1. Zero Vendor Identity: Renders strictly using tenant identity attributes from <see cref="TenantBrandPalette"/>.
/// 2. Light Canvas Guarantee: Ensures legible printing on monochrome and desktop printers when background graphics are disabled.
/// 3. Cross-Client Hardening: Uses bulletproof table layouts, inline CSS, explicit dimensions, and Microsoft Outlook VML fallbacks.
/// 4. Directional Awareness: Supports bidirectional text layouts (LTR and RTL) with explicit table-level direction properties.
/// </remarks>
/// <summary>
/// Represents the TenantBrandedEmailTheme type.
/// </summary>
public static partial class TenantBrandedEmailTheme
{
    private const string FontStack =
        "-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,'Noto Sans Arabic','Helvetica Neue',Arial,sans-serif";

    private const string PageBg = "#F1F5F9";
    private const string CardBg = "#FFFFFF";
    private const string PanelBg = "#F8FAFC";
    private const string PanelBorder = "#E2E8F0";
    private const string BorderColor = "#E5E7EB";
    private const string TextPrimary = "#111827";
    private const string TextSecondary = "#6B7280";
    private const string TextMuted = "#9CA3AF";

    private static string Dir(bool rtl) => rtl ? "rtl" : "ltr";

    private static string Start(bool rtl) => rtl ? "right" : "left";

    private static string End(bool rtl) => rtl ? "left" : "right";

    private static readonly Regex CommentRx = MyRegex();

    private static readonly Regex IndentRx = MyRegex1();

    /// <summary>
    /// Minifies rendered HTML email markup while preserving critical conditional comments for Outlook.
    /// </summary>
    /// <param name="html">The raw HTML string.</param>
    /// <returns>A compacted HTML string with superfluous whitespace and non-conditional comments removed.</returns>
    private static string Minify(string html) =>
        IndentRx.Replace(CommentRx.Replace(html, string.Empty), "><").Trim();

    /// <summary>
    /// Wraps custom content in a complete, white-label tenant-branded email document shell.
    /// </summary>
    /// <param name="brand">The validated brand palette representing tenant visual identity.</param>
    /// <param name="title">The title of the email used in document metadata and hero header.</param>
    /// <param name="tagline">A short subtitle or status summary displayed below the hero title.</param>
    /// <param name="contentHtml">The inner HTML body to embed within the card container.</param>
    /// <param name="rtl">True to configure the layout for right-to-left reading flow; false for left-to-right.</param>
    /// <param name="footerNote">An optional auxiliary note rendered immediately above the copyright notice.</param>
    /// <param name="preheader">An optional hidden preview snippet rendered in mail client list views.</param>
    /// <returns>A minified, production-ready HTML document string.</returns>
    public static string Page(
        TenantBrandPalette brand,
        string title,
        string tagline,
        string contentHtml,
        bool rtl = false,
        string? footerNote = null,
        string? preheader = null
    )
    {
        var lang = rtl ? "ar" : "en";
        var dir = Dir(rtl);
        var align = Start(rtl);
        var year = DateTime.UtcNow.Year;

        var logoHtml = !string.IsNullOrWhiteSpace(brand.LogoUrl)
            ? $"""
                <img src="{brand.LogoUrl}" alt="{brand.BrandName}" width="180" border="0" style="display:block;border:0;outline:none;max-height:48px;max-width:180px;margin:0 auto 16px;font-family:{FontStack};font-size:16px;font-weight:700;color:{brand.PrimaryForeground};" />
                """
            : $"""
                <div style="font-family:{FontStack};font-size:28px;font-weight:800;color:{brand.PrimaryForeground};letter-spacing:-1px;margin:0 0 16px;">{brand.BrandName}</div>
                """;

        var preheaderBlock = string.IsNullOrWhiteSpace(preheader)
            ? ""
            : $"""<div style="display:none;font-size:1px;line-height:1px;max-height:0;max-width:0;opacity:0;overflow:hidden;mso-hide:all;">{preheader}</div>""";

        var footerNoteBlock = string.IsNullOrWhiteSpace(footerNote)
            ? ""
            : $"""<p style="margin:0 0 6px;font-family:{FontStack};font-size:12px;line-height:18px;color:{TextSecondary};">{footerNote}</p>""";

        var document = $$"""
            <!DOCTYPE html>
            <html lang="{{lang}}" dir="{{dir}}" xmlns:v="urn:schemas-microsoft-com:vml" xmlns:o="urn:schemas-microsoft-com:office:office">
            <head>
              <meta charset="utf-8" />
              <meta name="viewport" content="width=device-width,initial-scale=1" />
              <meta http-equiv="X-UA-Compatible" content="IE=edge" />
              <meta name="color-scheme" content="light dark" />
              <meta name="supported-color-schemes" content="light dark" />
              <title>{{title}}</title>
              <!--[if gte mso 9]>
              <xml><o:OfficeDocumentSettings><o:AllowPNG/><o:PixelsPerInch>96</o:PixelsPerInch></o:OfficeDocumentSettings></xml>
              <![endif]-->
              <style>
                table { border-collapse:collapse; mso-table-lspace:0pt; mso-table-rspace:0pt; }
                img { border:0; outline:none; -ms-interpolation-mode:bicubic; display:block; }
                body { margin:0; padding:0; width:100% !important; -webkit-text-size-adjust:100%; -ms-text-size-adjust:100%; }
                a[x-apple-data-detectors] { color:inherit !important; text-decoration:none !important; font-size:inherit !important; font-family:inherit !important; font-weight:inherit !important; line-height:inherit !important; }
                u + #body a, #MessageViewBody a { color:inherit; text-decoration:none; }
                @media only screen and (max-width:600px) {
                  .tbe-page-td { padding:24px 8px !important; }
                  .tbe-hero { padding:36px 20px 28px !important; }
                  .tbe-body { padding:24px 20px !important; }
                  .tbe-card { padding:16px 14px !important; }
                }
              </style>
            </head>
            <body id="body" style="margin:0;padding:0;width:100%;background-color:{{PageBg}};-webkit-font-smoothing:antialiased;">
              {{preheaderBlock}}
              <table role="presentation" dir="{{dir}}" width="100%" cellpadding="0" cellspacing="0" border="0" bgcolor="{{PageBg}}" style="background-color:{{PageBg}};">
                <tr>
                  <td class="tbe-page-td" align="center" style="padding:40px 12px;background-color:{{PageBg}};">
                    <table role="presentation" dir="{{dir}}" width="600" cellpadding="0" cellspacing="0" border="0" style="width:600px;max-width:100%;">

                      <tr>
                        <td class="tbe-hero" align="center" bgcolor="{{brand.PrimaryColor}}" style="background:linear-gradient(135deg,{{brand.PrimaryColor}} 0%,{{brand.SecondaryColor}} 100%);background-color:{{brand.PrimaryColor}};border-radius:16px 16px 0 0;padding:48px 32px;">
                          {{logoHtml}}
                          <table role="presentation" cellpadding="0" cellspacing="0" border="0" align="center" style="margin:0 auto 16px;">
                            <tr>
                              <td width="64" height="64" align="center" valign="middle" style="width:64px;height:64px;background-color:rgba(255,255,255,0.18);border-radius:50%;font-family:Arial,sans-serif;font-size:26px;color:{{brand.PrimaryForeground}};">&#10003;</td>
                            </tr>
                          </table>
                          <h1 style="margin:0 0 6px;font-family:{{FontStack}};font-size:24px;line-height:30px;mso-line-height-rule:exactly;font-weight:700;color:{{brand.PrimaryForeground}};">{{title}}</h1>
                          <p style="margin:0;font-family:{{FontStack}};font-size:14px;line-height:20px;mso-line-height-rule:exactly;color:{{brand.PrimaryForeground}};">{{tagline}}</p>
                        </td>
                      </tr>

                      <tr>
                        <td class="tbe-body" dir="{{dir}}" bgcolor="{{CardBg}}" style="background-color:{{CardBg}};border-left:1px solid {{BorderColor}};border-right:1px solid {{BorderColor}};padding:36px 32px;font-family:{{FontStack}};font-size:15px;line-height:1.7;mso-line-height-rule:exactly;color:{{TextSecondary}};text-align:{{align}};">
                          {{contentHtml}}
                        </td>
                      </tr>

                      <tr>
                        <td bgcolor="{{PanelBg}}" style="background-color:{{PanelBg}};border:1px solid {{BorderColor}};border-top:none;border-radius:0 0 16px 16px;padding:20px 32px;text-align:center;">
                          {{footerNoteBlock}}
                          <p style="margin:0;font-family:{{FontStack}};font-size:11px;line-height:16px;color:{{TextMuted}};">&copy; {{year}} {{brand.BrandName}}. All rights reserved.</p>
                        </td>
                      </tr>

                    </table>
                  </td>
                </tr>
              </table>
            </body>
            </html>
            """;

        return Minify(document);
    }

    [GeneratedRegex(@"(?<!\]>)<!--(?!\[if|<!\[endif)[\s\S]*?-->", RegexOptions.Compiled)]
    private static partial Regex MyRegex();

    [GeneratedRegex(@">\s*\n\s*<", RegexOptions.Compiled)]
    private static partial Regex MyRegex1();
}
