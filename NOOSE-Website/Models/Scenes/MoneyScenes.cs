using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Scenes;

/// <summary>One stack of coins: its name, the whole amount and the part of it that counts.</summary>
public sealed record CoinStack(string Name, decimal Amount, decimal Counted);

/// <summary>One gap in a month: who, from which day to which, both inclusive.</summary>
public sealed record GapRow(string Name, DateOnly From, DateOnly To);

/// <summary>What is left of a limit of food or drink; below zero too much was taken.</summary>
public sealed record LarderPart(string Name, int Left, int Limit, bool Drink);

/// <summary>Pictures of cash, requests and absences; only of figures the viewer reads beside them.</summary>
public static class MoneyScenes
{
    /// <summary>Stacks one drawing holds.</summary>
    public const int StackLimit = 6;

    /// <summary>Gaps one drawing holds.</summary>
    public const int GapLimit = 7;

    /// <summary>Highest point of the curve on its scale to 100.</summary>
    private const int CurveTop = 96;

    /// <summary>The place where coins would lie.</summary>
    public static Scene Nothing => Draw("stapel", ("stapel", new List<object[]> { new object[] { string.Empty, 0, 0, string.Empty } }), ("current", -1));

    /// <summary>A balance over its bookings, oldest first; the chosen point tells its amount.</summary>
    /// <param name="empty">When it would be empty; the curve runs on in fading dots.</param>
    public static Scene Balance(IReadOnlyList<decimal> balances, int current, string? empty = null)
    {
        if (balances.Count == 0)
        {
            return Nothing;
        }
        // one booking is a flat line
        var values = balances.Count == 1 ? [balances[0], balances[0]] : balances;
        var most = values.Max();
        var at = Math.Clamp(balances.Count == 1 ? 1 : current, 0, values.Count - 1);
        var labels = values.Select(v => new SceneLabel("o still", Money.Format(v))).ToList();
        if (empty is not null)
        {
            labels.Add(new SceneLabel("u grau", empty));
        }
        return new Scene("kurve", new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["leer"] = empty is not null,
            ["values"] = values.Select(v => most <= 0 ? 0 : (int)Math.Round(CurveTop * Math.Max(0m, v) / most)).ToArray(),
            ["current"] = at,
        }, labels);
    }

    /// <summary>One stack of coins per position.</summary>
    public static Scene Stacks(IReadOnlyList<CoinStack> stacks, int current = -1)
    {
        if (stacks.Count == 0)
        {
            return Nothing;
        }
        // the page of stacks that holds the chosen one
        var from = current < 0 ? 0 : current / StackLimit * StackLimit;
        return Draw("stapel", ("stapel", stacks.Skip(from).Take(StackLimit)
            .Select(s => new object[] { s.Name, s.Amount, s.Counted, Money.Format(s.Counted) }).ToList()), ("current", current < 0 ? -1 : current - from),
            ("von", from));
    }

    /// <summary>What a booking left behind; coins come down or leave.</summary>
    public static Scene Booked(decimal delta, decimal after)
    {
        var whole = delta < 0 ? after - delta : after;
        return Draw("stapel", ("stapel", new List<object[]> { new object[] { "danach in der Kasse", whole, delta < 0 ? after : Math.Min(delta, whole), Money.Format(after) } }),
            ("richtung", Math.Sign(delta)));
    }

    /// <summary>What a hand-out takes from the shelf, a stack per position.</summary>
    public static Scene Issued(IReadOnlyList<(string Name, int Now, int After)> stock)
        => stock.Count == 0 ? Nothing : Draw("stapel", ("stapel", stock.Take(StackLimit)
            .Select(s => new object[] { s.Name, s.Now, s.After, $"{s.Now}, danach {s.After}" }).ToList()), ("richtung", -1));

    /// <summary>An apple per limit of food and a glass per limit of drink, filled as far as something is left.</summary>
    public static Scene Larder(IReadOnlyList<LarderPart> parts, int current = -1)
        => parts.Count == 0 ? Nothing : Draw("speise",
            ("speisen", parts.Select(p => new object[] { p.Name, p.Left, p.Limit, p.Drink ? 1 : 0 }).ToList()), ("current", current));

    /// <summary>A month with a band per gap; <paramref name="today"/> is null in another month.</summary>
    public static Scene Gaps(DateOnly month, IReadOnlyList<GapRow> rows, DateOnly? today, int current = -1)
    {
        var first = new DateOnly(month.Year, month.Month, 1);
        var days = DateTime.DaysInMonth(first.Year, first.Month);
        int Day(DateOnly day) => Math.Clamp(day.DayNumber - first.DayNumber, 0, days - 1);
        return Draw("fehlband", ("tage", days), ("start", ((int)first.DayOfWeek + 6) % 7),
            ("heute", today is { } now && now.Year == first.Year && now.Month == first.Month ? now.Day - 1 : -1),
            ("reihen", rows.Take(GapLimit).Select(r => new object[] { r.Name, Day(r.From), Day(r.To) }).ToList()),
            ("current", current < GapLimit ? current : -1));
    }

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
