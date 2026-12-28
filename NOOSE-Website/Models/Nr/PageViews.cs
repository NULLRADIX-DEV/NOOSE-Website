using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace NOOSE_Website.Models.Nr;

/// <summary>One column of the table; <paramref name="SortKey"/> makes its heading sort.</summary>
/// <param name="Right">Figures stand on the right.</param>
/// <param name="Bright">Cells stand out from the others.</param>
public sealed record TableColumn<TRow>(string Name, Func<TRow, RenderFragment> Cell, string? SortKey = null, bool Right = false,
    bool Bright = false);

/// <summary>One column of the board with the cards it holds now.</summary>
public sealed record BoardColumn<TCard>(string Key, string Name, IReadOnlyList<TCard> Cards);

/// <summary>What a card shows; <paramref name="Id"/> is unique on the board, <paramref name="Href"/> local.</summary>
/// <param name="Movable">False where the viewer may not move this card.</param>
/// <param name="Alarm">A word that stands out.</param>
public sealed record BoardCardView(string Id, string Title, IReadOnlyList<string> Lines, string? Href = null, bool Movable = true,
    string? Alarm = null);

/// <summary>A card someone wants in another column.</summary>
public sealed record BoardMove<TCard>(TCard Card, string From, string To);

/// <summary>Words in place of the plain number behind a column head.</summary>
/// <param name="Alarm">More than the column has room for.</param>
public sealed record BoardCount(string Text, bool Alarm = false);

/// <summary>How much an entry of the calendar stands out.</summary>
public enum CalendarTone
{
    Plain,
    Strong,
    Quiet,
}

/// <summary>One entry of the month; day and time are already those of the viewer.</summary>
public sealed record CalendarItemView(string Id, DateOnly Day, string Title, TimeOnly? Time = null)
{
    /// <summary>Local address of the record; without one a click only raises the event.</summary>
    public string? Href { get; init; }

    public CalendarTone Tone { get; init; }

    /// <summary>Called off or done.</summary>
    public bool Over { get; init; }

    /// <summary>The kind in a word.</summary>
    public string? Word { get; init; }

    /// <summary>From when to when, in words.</summary>
    public string? Span { get; init; }

    /// <summary>Timed ones by the clock, then those without a time, the quiet ones last.</summary>
    public static IEnumerable<CalendarItemView> Ordered(IEnumerable<CalendarItemView> items)
        => items.OrderBy(i => i.Tone == CalendarTone.Quiet ? 2 : i.Time is null ? 1 : 0).ThenBy(i => i.Time);
}

/// <summary>The days a month grid shows.</summary>
public static class MonthDays
{
    /// <summary>Whole weeks from Monday that hold the month.</summary>
    public static IReadOnlyList<DateOnly> Of(DateOnly month)
    {
        var first = new DateOnly(month.Year, month.Month, 1);
        var last = first.AddMonths(1).AddDays(-1);
        var start = first.AddDays(-FromMonday(first));
        var end = last.AddDays(6 - FromMonday(last));
        return Enumerable.Range(0, end.DayNumber - start.DayNumber + 1).Select(start.AddDays).ToList();
    }

    /// <summary>The seven days from Monday that hold a day.</summary>
    public static IReadOnlyList<DateOnly> WeekOf(DateOnly day)
        => Enumerable.Range(0, 7).Select(day.AddDays(-FromMonday(day)).AddDays).ToList();

    private static int FromMonday(DateOnly day) => ((int)day.DayOfWeek + 6) % 7;
}

/// <summary>One booking; a negative amount went out.</summary>
/// <param name="Scene">Picture while the booking is pointed at.</param>
public sealed record MoneyRow(string Title, decimal Amount, string? Note = null, Scenes.Scene? Scene = null, string? Href = null)
{
    /// <summary>The amount in own words, a sign for what came in.</summary>
    public string? Shown { get; init; }

    public PreviewView? Preview { get; init; }

    /// <summary>A second record the booking belongs to, beside the row.</summary>
    public (string Label, string Href)? Also { get; init; }
}

/// <summary>The bookings of one day under its name.</summary>
public sealed record MoneyDay(string Label, IReadOnlyList<MoneyRow> Rows);

/// <summary>Money in words of the sheet.</summary>
public static class MoneyText
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>"150.000 $" or "-640 $" with a real minus sign.</summary>
    public static string Of(decimal amount)
        => $"{(amount < 0 ? "\u2212" : "")}{Math.Abs(amount).ToString("#,##0.##", German)}\u00a0$";
}

/// <summary>One line of a conversation.</summary>
/// <param name="Question">Set in the large display type.</param>
/// <param name="Who">Author and time above the text.</param>
/// <param name="Pending">Still being written; it is read out once it is done.</param>
public sealed record ChatLine(string Id, bool Question, string Text, string? Who = null, bool Pending = false);

/// <summary>Which lines of a conversation are news to a screen reader.</summary>
public sealed class ConversationNews
{
    private readonly HashSet<string> _known = new(StringComparer.Ordinal);
    private bool _primed;

    /// <summary>Lines that arrived below the known ones; older ones and the first load are none.</summary>
    public IReadOnlyList<ChatLine> Take(IReadOnlyList<ChatLine> lines)
    {
        var last = -1;
        for (var i = 0; i < lines.Count; i++)
        {
            if (_known.Contains(lines[i].Id))
            {
                last = i;
            }
        }
        // nothing left of what was known: another conversation
        var fresh = _primed && (last >= 0 || _known.Count == 0)
            ? lines.Skip(last + 1).Where(l => !l.Pending).ToList()
            : [];
        _primed = true;
        foreach (var line in lines.Where(l => !l.Pending))
        {
            _known.Add(line.Id);
        }
        return fresh;
    }
}
