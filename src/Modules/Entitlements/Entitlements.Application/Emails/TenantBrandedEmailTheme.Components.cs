namespace Entitlements.Application.Emails;

/// <summary>
/// Represents the TenantBrandedEmailTheme type.
/// </summary>
public static partial class TenantBrandedEmailTheme
{
    /// <summary>
    /// Renders a standard body paragraph with font styling and text alignment appropriate for the specified reading direction.
    /// </summary>
    /// <param name="html">The inner HTML or text content of the paragraph.</param>
    /// <param name="rtl">True to render with right-to-left text alignment; false for left-to-right.</param>
    /// <returns>An HTML string representing the styled paragraph tag.</returns>
    public static string P(string html, bool rtl = false) =>
        $"""<p dir="{Dir(rtl)}" style="margin:0 0 24px;font-family:{FontStack};font-size:15px;line-height:1.7;color:{TextSecondary};text-align:{Start(rtl)};">{html}</p>""";

    /// <summary>
    /// Renders emphasized inline text formatted in the primary text color.
    /// </summary>
    /// <param name="text">The text to emphasize.</param>
    /// <returns>An HTML string representing a styled strong tag.</returns>
    public static string Strong(string text) =>
        $"""<strong style="font-weight:700;color:{TextPrimary};">{text}</strong>""";

    /// <summary>
    /// Renders emphasized inline text carrying a tenant-specific accent color.
    /// </summary>
    /// <param name="text">The text to emphasize.</param>
    /// <param name="accentTextColor">The hex or CSS color value to apply to the text.</param>
    /// <returns>An HTML string representing a styled strong tag.</returns>
    public static string Em(string text, string accentTextColor) =>
        $"""<strong style="font-weight:700;color:{accentTextColor};">{text}</strong>""";

    /// <summary>
    /// Renders a call-to-action button supporting both standard modern email clients and Microsoft Outlook VML fallbacks.
    /// </summary>
    /// <param name="url">The destination hyperlink URL for the button.</param>
    /// <param name="label">The button label text.</param>
    /// <param name="brand">The tenant brand palette providing primary and foreground colors.</param>
    /// <param name="rtl">True to align button container for right-to-left readers; false otherwise.</param>
    /// <returns>An HTML string containing the cross-client button markup.</returns>
    public static string Button(
        string url,
        string label,
        TenantBrandPalette brand,
        bool rtl = false
    )
    {
        var w = Math.Max(200, label.Length * 10 + 84);
        const int arc = 25;

        return $"""
            <table role="presentation" dir="{Dir(
                rtl
            )}" cellpadding="0" cellspacing="0" border="0" align="center" style="margin:28px auto 4px;border-collapse:collapse;mso-table-lspace:0pt;mso-table-rspace:0pt;">
              <tr><td align="center">
                <!--[if mso]>
                <v:roundrect xmlns:v="urn:schemas-microsoft-com:vml"
                             xmlns:w="urn:schemas-microsoft-com:office:word"
                             href="{url}" arcsize="{arc}%"
                             style="height:48px;v-text-anchor:middle;width:{w}px;"
                             fillcolor="{brand.PrimaryColor}" strokecolor="{brand.PrimaryColor}">
                  <w:anchorlock/>
                  <center style="color:{brand.PrimaryForeground};font-family:Arial,sans-serif;font-size:15px;font-weight:bold;">{label}</center>
                </v:roundrect>
                <![endif]-->
                <!--[if !mso]><!-- -->
                <a href="{url}" style="background:linear-gradient(135deg,{brand.PrimaryColor},{brand.SecondaryColor});background-color:{brand.PrimaryColor};border-radius:10px;color:{brand.PrimaryForeground};display:inline-block;font-family:{FontStack};font-size:15px;font-weight:700;line-height:48px;text-align:center;text-decoration:none;width:{w}px;-webkit-text-size-adjust:none;mso-hide:all;">{label}</a>
                <!--<![endif]-->
              </td></tr>
            </table>
            """;
    }

    /// <summary>
    /// Renders a bordered content card container with an optional section heading.
    /// </summary>
    /// <param name="innerHtml">The inner HTML content to place inside the card.</param>
    /// <param name="heading">An optional section heading displayed at the top of the card.</param>
    /// <param name="headingColor">An optional color override for the heading text.</param>
    /// <param name="rtl">True to align headings for right-to-left readers; false otherwise.</param>
    /// <returns>An HTML string representing the table card component.</returns>
    public static string Card(
        string innerHtml,
        string? heading = null,
        string? headingColor = null,
        bool rtl = false
    )
    {
        var headingHtml = string.IsNullOrWhiteSpace(heading)
            ? ""
            : $"""<div style="font-family:{FontStack};font-size:12px;font-weight:700;text-transform:uppercase;letter-spacing:1px;color:{headingColor ?? TextSecondary};padding:0 0 14px;text-align:{Start(rtl)};">{heading}</div>""";

        return $"""
            <table role="presentation" dir="{Dir(
                rtl
            )}" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:0 0 24px;">
              <tr>
                <td class="tbe-card" bgcolor="{PanelBg}" style="background-color:{PanelBg};border:1px solid {PanelBorder};border-radius:12px;padding:24px;">
                  {headingHtml}{innerHtml}
                </td>
              </tr>
            </table>
            """;
    }

    /// <summary>
    /// Wraps a collection of key-value detail rows in a presentation table structure.
    /// </summary>
    /// <param name="rows">The rendered row HTML snippets to concatenate inside the table body.</param>
    /// <returns>An HTML string representing the table rows container.</returns>
    public static string Rows(params string[] rows) =>
        $"""<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">{string.Concat(rows)}</table>""";

    /// <summary>
    /// Renders a key-value detail row formatted for invoices and receipts.
    /// </summary>
    /// <param name="label">The descriptive property label on the leading edge.</param>
    /// <param name="value">The formatted value displayed on the trailing edge.</param>
    /// <param name="rtl">True for right-to-left layout; false for left-to-right.</param>
    /// <param name="isLast">True if this is the final row in the group, omitting the bottom border rule.</param>
    /// <returns>An HTML string representing a single table row.</returns>
    public static string Row(string label, string value, bool rtl = false, bool isLast = false)
    {
        var rule = isLast ? "" : $"border-bottom:1px solid {PanelBorder};";
        return $"""
            <tr>
              <td align="{Start(
                rtl
            )}" style="padding:10px 0;font-family:{FontStack};font-size:13px;line-height:20px;color:{TextSecondary};{rule}">{label}</td>
              <td align="{End(
                rtl
            )}" style="padding:10px 0;font-family:{FontStack};font-size:14px;font-weight:600;line-height:20px;color:{TextPrimary};{rule}">{value}</td>
            </tr>
            """;
    }

    /// <summary>
    /// Renders a highlighted receipt summary banner indicating transaction amount, reference, and completion date.
    /// </summary>
    /// <param name="receiptLabel">The receipt identifier label.</param>
    /// <param name="amountText">The formatted monetary transaction amount.</param>
    /// <param name="badgeText">The textual badge representing payment state.</param>
    /// <param name="dateText">The formatted date and time string.</param>
    /// <param name="rtl">True for right-to-left layout; false otherwise.</param>
    /// <returns>An HTML string representing the summary block.</returns>
    public static string PaymentSummary(
        string receiptLabel,
        string amountText,
        string badgeText,
        string dateText,
        bool rtl = false
    ) =>
        $"""
            <table role="presentation" dir="{Dir(
                rtl
            )}" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:0 0 24px;">
              <tr>
                <td bgcolor="#F0FDF4" style="background-color:#F0FDF4;border:1px solid #BBF7D0;border-radius:12px;padding:20px 24px;">
                  <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
                    <tr>
                      <td align="{Start(
                rtl
            )}" style="font-family:{FontStack};font-size:13px;font-weight:600;color:#166534;">{receiptLabel}</td>
                      <td align="{End(
                rtl
            )}" style="font-family:{FontStack};font-size:22px;font-weight:700;color:#166534;">{amountText}</td>
                    </tr>
                    <tr>
                      <td align="{Start(rtl)}" style="padding:8px 0 0;">
                        <span style="display:inline-block;background-color:#DCFCE7;color:#166534;padding:4px 12px;border-radius:20px;font-family:{FontStack};font-size:11px;font-weight:700;text-transform:uppercase;letter-spacing:0.4px;">{badgeText}</span>
                      </td>
                      <td align="{End(
                rtl
            )}" style="padding:8px 0 0;font-family:{FontStack};font-size:12px;color:#166534;">{dateText}</td>
                    </tr>
                  </table>
                </td>
              </tr>
            </table>
            """;

    /// <summary>
    /// Renders an informational callout banner for peripheral transaction notes.
    /// </summary>
    /// <param name="html">The notice content HTML.</param>
    /// <param name="rtl">True for right-to-left layout; false otherwise.</param>
    /// <returns>An HTML string representing the callout banner.</returns>
    public static string Notice(string html, bool rtl = false) =>
        $"""
            <table role="presentation" dir="{Dir(
                rtl
            )}" width="100%" cellpadding="0" cellspacing="0" border="0">
              <tr>
                <td bgcolor="#EFF6FF" style="background-color:#EFF6FF;border:1px solid #BFDBFE;border-radius:8px;padding:12px 16px;text-align:center;">
                  <p style="margin:0;font-family:{FontStack};font-size:12px;line-height:18px;color:#1E40AF;">{html}</p>
                </td>
              </tr>
            </table>
            """;
}
