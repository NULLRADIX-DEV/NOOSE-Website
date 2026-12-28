using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Kasse;

/// <summary>What becomes of the money when everything goes on as before.</summary>
public enum CashFate
{
    /// <summary>Nothing left already.</summary>
    Empty,

    /// <summary>Too few days to say anything.</summary>
    Unknown,

    /// <summary>Nothing was spent.</summary>
    Idle,

    /// <summary>At least as much came in as went out.</summary>
    Covered,

    /// <summary>It runs out one day.</summary>
    RunsOut,
}

/// <summary>How long a balance lasts at the pace of the last days; corrections are neither income nor spending.</summary>
/// <param name="Days">Days the pace was taken from.</param>
/// <param name="DaysLeft">Whole days until it is empty; null unless it runs out.</param>
public sealed record CashOutlook(CashFate Fate, decimal Balance, int Days, decimal Spent, decimal Received, int? DaysLeft = null, DateOnly? EmptyOn = null)
{
    /// <summary>Days looked back at most.</summary>
    public const int Window = 30;

    /// <summary>Days a cash box needs before anything can be said.</summary>
    public const int LeastDays = 7;

    // beyond that a day says nothing
    private const int Horizon = 36_500;

    /// <param name="bookings">Live bookings of one cash box, times in UTC.</param>
    public static CashOutlook Of(IReadOnlyList<(DateTime Timestamp, KassenBuchungArt Kind, decimal Amount)> bookings, decimal balance, DateTime nowUtc)
    {
        var past = bookings.Where(b => b.Timestamp <= nowUtc).ToList();
        // the booking that opened it is no income
        var days = past.Count == 0 ? 0 : (int)Math.Min(Window, Math.Floor((nowUtc - past.Min(b => b.Timestamp)).TotalDays));
        var recent = past.Where(b => b.Timestamp > nowUtc.AddDays(-days)).ToList();
        return Judge(balance, days, Sum(KassenBuchungArt.Auszahlung), Sum(KassenBuchungArt.Einzahlung), nowUtc);

        decimal Sum(KassenBuchungArt kind) => recent.Where(b => b.Kind == kind).Sum(b => b.Amount);
    }

    /// <summary>Several cash boxes as if they were one.</summary>
    public static CashOutlook Together(IReadOnlyList<CashOutlook> parts, DateTime nowUtc)
        => Judge(parts.Sum(p => p.Balance), parts.Select(p => p.Days).DefaultIfEmpty(0).Max(), parts.Sum(p => p.Spent), parts.Sum(p => p.Received), nowUtc);

    private static CashOutlook Judge(decimal balance, int days, decimal spent, decimal received, DateTime nowUtc)
    {
        var fate = balance <= 0 ? CashFate.Empty
            : days < LeastDays ? CashFate.Unknown
            : spent <= 0 ? CashFate.Idle
            : received >= spent ? CashFate.Covered
            : CashFate.RunsOut;
        if (fate != CashFate.RunsOut)
        {
            return new(fate, balance, days, spent, received);
        }
        var left = (int)Math.Min(Horizon, Math.Floor(balance * days / (spent - received)));
        return new(fate, balance, days, spent, received, left, DateOnly.FromDateTime(MonthWords.Local(nowUtc)).AddDays(left));
    }
}
