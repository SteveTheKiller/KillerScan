namespace KillerFamily.Controls;

/// <summary>
/// The installed font that stands in for Consolas and Courier New on Linux. An app maps both names to it when it builds its
/// fonts in <c>Main</c>. A stand-in that isn't installed leaves code in the app's own proportional font, where S and 5 look
/// nearly the same and columns don't line up, so this never names one that isn't there if another one is.
/// </summary>
public static class CodeFont
{
    private static readonly string[] Known =
        ["Liberation Mono", "DejaVu Sans Mono", "Noto Sans Mono", "Noto Mono", "Ubuntu Sans Mono", "Ubuntu Mono", "Adwaita Mono"];

    /// <summary>The first of the common fixed-width fonts that is among <paramref name="installed"/>, or Liberation Mono.</summary>
    public static string Pick(IEnumerable<string> installed)
    {
        var there = new HashSet<string>(installed, StringComparer.OrdinalIgnoreCase);
        return Known.FirstOrDefault(there.Contains) ?? Known[0];
    }
}
