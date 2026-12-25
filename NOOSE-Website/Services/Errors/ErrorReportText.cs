using System.Globalization;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Errors;

namespace NOOSE_Website.Services.Errors;

/// <summary>The plain text of one error, for passing it on.</summary>
public static class ErrorReportText
{
    private const int MaxDays = 30;

    /// <summary>Times are Berlin time; days come newest first.</summary>
    public static string For(ErrorDetail detail)
    {
        var row = detail.Row;
        var days = detail.Days.Count == 0
            ? "–"
            : string.Join(", ", detail.Days.Take(MaxDays)
                .Select(d => $"{d.Day.ToString("dd.MM.", CultureInfo.InvariantCulture)}: {d.Count}"));
        return string.Join("\n",
            $"Fehler {row.Number} ({ErrorStatusDisplay.Name(row.Status)})",
            $"Typ: {row.Type}",
            $"Ort: {row.Place}",
            $"Seite: {row.Page ?? "unbekannt"}",
            $"Zuerst: {MeetingTime.Text(detail.FirstSeenUtc)} ({detail.FirstBuild}), zuletzt: {MeetingTime.Text(row.LastSeenUtc)} ({detail.LastBuild})",
            $"Anzahl je Tag: {days}",
            "",
            detail.Text,
            "",
            detail.Trace);
    }
}
