using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Models.Scenes;

/// <summary>Pictures of the leadership pages: a glass that runs out, a bin with its sheets, balls that pile up, an evening without work. Figures only.</summary>
public static class LeadScenes
{
    /// <summary>Sheets one bin draws.</summary>
    public const int SheetLimit = 24;

    /// <summary>The time an answer is waited for, full when it is overdue.</summary>
    public static Scene Glass(TimeSpan waited)
        => Draw("sanduhr", ("anteil", (int)Math.Round(100 * Math.Clamp(waited / TicketRules.ReactionOverdue, 0d, 1d))));

    /// <summary>A bin with one sheet per record; the one pointed at flies out.</summary>
    public static Scene Bin(int sheets, int current = -1)
        => Draw("blattkorb", ("blaetter", Math.Clamp(sheets, 0, SheetLimit)), ("current", current >= 0 && current < SheetLimit ? current : -1));

    /// <summary>One ball per open reminder, piled up by how long it is late.</summary>
    /// <param name="spans">Name and number, the longest wait last.</param>
    /// <param name="current">The span of the row pointed at.</param>
    public static Scene Backlog(IReadOnlyList<(string Name, int Count)> spans, int current = -1)
        => Draw("rueckstand", ("baender", spans.Select(s => new object[] { s.Name, s.Count }).ToArray()), ("current", current));

    /// <summary>Sun, sea and a palm: nothing left to decide.</summary>
    public static Scene Rest { get; } = Draw("feierabend");

    private static Scene Draw(string picture, params (string Key, object? Value)[] values)
    {
        var data = new Dictionary<string, object?>(StringComparer.Ordinal) { ["bild"] = picture };
        foreach (var (key, value) in values)
        {
            data[key] = value;
        }
        return new Scene("statistik", data);
    }
}
