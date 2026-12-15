using System.Globalization;

namespace NOOSE_Website.Models;

/// <summary>Inline style that fills a progress bar by scaling, culture-proof.</summary>
public static class ProgressStyle
{
    public static string ScaleX(double percent)
    {
        var share = double.IsNaN(percent) ? 0 : Math.Clamp(percent / 100, 0, 1);
        return string.Create(CultureInfo.InvariantCulture, $"transform:scaleX({share});transform-origin:left");
    }
}
