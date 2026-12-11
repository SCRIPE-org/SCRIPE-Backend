namespace Core.Application.Documents;

/// <summary>
/// Canonical SCRIPE Relay / Nexus color palette synchronized with <c>SCRIPE-Frontend/src/app/globals.css</c>
/// and color-vision-deficiency (CVD) safe chart series colors.
/// </summary>
public static class NexusDocumentPalette
{
    public const string VoidHex = "#0B0D10";
    public const string PrimaryDarkHex = "#15181C";
    public const string ElevatedDarkHex = "#1F242B";
    public const string SignalLimeHex = "#C6FF00";
    public const string LightAccentTextHex = "#4C6200";
    public const string LightGroundHex = "#F7F8F5";
    public const string SurfaceWhiteHex = "#FFFFFF";
    public const string SurfaceSubtleHex = "#EEF0EB";
    public const string HairlineHex = "#CFD4CD";
    public const string TextPrimaryHex = "#0D0D0E";
    public const string TextMutedHex = "#4B504C";
    public const string TextFaintHex = "#5E635E";
    public const string SuccessHex = "#126E43";
    public const string WarningHex = "#765700";
    public const string InfoHex = "#0B5D85";
    public const string DestructiveHex = "#B4232A";
    public const string DestructiveSoftFillHex = "#FEE2E2";

    /// <summary>
    /// Color-vision-deficiency (CVD) safe 5-color series palette for charts.
    /// </summary>
    public static IReadOnlyList<string> CvdChartPalette { get; } =
    ["#2A78D6", "#1BAF7A", "#EB6834", "#4A3AA7", "#E34948"];
}
