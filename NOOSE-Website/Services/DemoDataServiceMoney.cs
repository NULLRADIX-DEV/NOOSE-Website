using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Absences;
using NOOSE_Website.Data.Entities.Evidence;
using NOOSE_Website.Data.Entities.Financing;
using NOOSE_Website.Data.Entities.Food;
using NOOSE_Website.Data.Entities.Kasse;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Food;

namespace NOOSE_Website.Services;

/// <summary>Demo data for cash, requests and absences: every state a request can be in, and days that hold more than one booking.</summary>
public partial class DemoDataService
{
    private async Task<int> SeedMoneyAsync(AppDbContext db, List<Restamp> restamps, CancellationToken ct)
        => await SeedRecentBookingsAsync(db, ct) + await SeedColleagueFinancingAsync(db, restamps, ct)
            + await SeedColleagueFoodAsync(db, restamps, ct) + await SeedMonthOfAbsencesAsync(db, ct);

    private async Task<int> SeedRecentBookingsAsync(AppDbContext db, CancellationToken ct)
    {
        (KassenKonto Account, KassenBuchungArt Kind, decimal Amount, string Reason, string Agent, double HoursAgo)[] bookings =
        [
            (KassenKonto.Gruengeld, KassenBuchungArt.Auszahlung, 84_000m, "Miete für die Außenstelle in Paleto Bay", Greif, 24 * 26),
            (KassenKonto.Gruengeld, KassenBuchungArt.Einzahlung, 120_000m, "Erstattung für die Amtshilfe beim LSPD", Falke, 24 * 19),
            (KassenKonto.Gruengeld, KassenBuchungArt.Auszahlung, 36_500m, "Ersatzteile für zwei Dienstfahrzeuge", Kranich, 24 * 13),
            (KassenKonto.Gruengeld, KassenBuchungArt.Auszahlung, 22_000m, "Schießbahn für den Lehrgang", Greif, 24 * 6),
            (KassenKonto.Gruengeld, KassenBuchungArt.Einzahlung, 64_000m, "Erlös aus der Versteigerung ausgemusterter Fahrzeuge", Falke, 26),
            (KassenKonto.Gruengeld, KassenBuchungArt.Auszahlung, 4_800m, "Medizinische Verbrauchsmittel", Luchs, 25),
            (KassenKonto.Schwarzgeld, KassenBuchungArt.Auszahlung, 25_000m, "Scheinkauf am Vespucci Canal", Greif, 24 * 11),
            (KassenKonto.Schwarzgeld, KassenBuchungArt.Auszahlung, 134_000m, "Ankauf von Aufnahmen aus dem Hafen", Habicht, 24 * 5),
            (KassenKonto.Schwarzgeld, KassenBuchungArt.Einzahlung, 41_300m, "Fund bei einer Fahrzeugkontrolle", Habicht, 24 * 2),
        ];
        var existing = (await db.KassenBuchungen.IgnoreQueryFilters().Select(b => b.Reason).ToListAsync(ct))
            .OfType<string>().ToHashSet(StringComparer.Ordinal);
        var added = 0;
        foreach (var (account, kind, amount, reason, agent, hoursAgo) in bookings)
        {
            if (!existing.Add(reason))
            {
                continue;
            }
            db.KassenBuchungen.Add(new KassenBuchung
            {
                CaseNumber = await caseNumbers.NextAsync(db, KassePrefix, ct),
                Account = account,
                Kind = kind,
                Amount = amount,
                Reason = reason,
                BookedById = agent,
                Timestamp = DateTime.UtcNow.AddHours(-hoursAgo),
            });
            added++;
        }
        return added;
    }

    private async Task<int> SeedColleagueFinancingAsync(AppDbContext db, List<Restamp> restamps, CancellationToken ct)
    {
        var items = (await db.FinancingItems.ToListAsync(ct)).GroupBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var existing = (await db.FinancingRequests.IgnoreQueryFilters().Select(r => r.Justification).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);

        // granted null: not decided or turned down
        (string Agent, string Justification, FinancingStatus Status, (string Name, int Quantity, int? Granted)[] Lines, string? Note, bool Over, int DaysAgo)[] requests =
        [
            (Luchs, "Für die Nachtstreife am Hafen fehlen uns Funk und Sicht.", FinancingStatus.Requested,
                [("Nachtsichtgerät", 1, null), ("Funkgerät, verschlüsselt", 2, null), ("Schutzweste, verstärkt", 1, null)], null, false, 3),
            (Fuchs, "Meine Dienstwaffe ist nach dem Lehrgang nicht mehr zuverlässig.", FinancingStatus.Requested,
                [("Dienstwaffe Combat Pistol", 1, null)], null, false, 1),
            (Habicht, "Funkgeräte für das neue Zweierteam.", FinancingStatus.Approved,
                [("Funkgerät, verschlüsselt", 2, 1)], "Eins reicht vorerst, das zweite kommt nächsten Monat.", false, 4),
            (Greif, "Ziviles Fahrzeug für die laufende Observation.", FinancingStatus.Approved,
                [("Dienstfahrzeug, ziviler Aufbau", 1, 1)], null, true, 6),
            (Baer, "Zweite Weste als Reserve.", FinancingStatus.Rejected,
                [("Schutzweste, verstärkt", 1, null)], "Im Lager liegen noch drei, nimm eine davon.", false, 8),
            (Eule, "Nachtsichtgerät für den Lehrgang.", FinancingStatus.Withdrawn,
                [("Nachtsichtgerät", 1, null)], null, false, 12),
        ];

        var added = 0;
        foreach (var (agent, justification, status, lines, note, over, daysAgo) in requests)
        {
            if (!existing.Add(justification) || lines.Any(l => !items.ContainsKey(l.Name)))
            {
                continue;
            }
            var filedAt = DateTime.UtcNow.AddDays(-daysAgo);
            var decidedAt = filedAt.AddHours(20);
            var approved = status == FinancingStatus.Approved;
            var request = new FinancingRequest
            {
                CaseNumber = await caseNumbers.NextAsync(db, FinancingPrefix, ct),
                AgentId = agent,
                Status = status,
                Justification = justification,
            };
            foreach (var (line, sorting) in lines.Select((l, i) => (l, i)))
            {
                var item = items[line.Name];
                request.Lines.Add(new FinancingRequestLine
                {
                    RequestId = request.Id,
                    ItemId = item.Id,
                    ItemName = item.Name,
                    Category = item.Category,
                    UnitPrice = item.UnitPrice,
                    SubsidyPercent = item.SubsidyPercent,
                    Quantity = line.Quantity,
                    ApprovedQuantity = line.Granted,
                    Sorting = sorting,
                });
            }
            request.RequestedGross = request.Lines.Sum(FinancingMath.RequestedGross);
            request.RequestedSubsidy = request.Lines.Sum(FinancingMath.RequestedSubsidy);
            if (approved)
            {
                request.ApprovedSubsidy = request.Lines.Sum(FinancingMath.EffectiveSubsidy);
                (request.BudgetYear, request.BudgetMonth) = FinancingPeriod.Current();
                request.OverrunAmount = over ? 9_000m : null;
                request.OverrunReason = over ? "Ohne das Fahrzeug bricht die Observation ab." : null;
            }
            if (approved || status == FinancingStatus.Rejected)
            {
                (request.DeciderName, request.DecidedAt, request.DecisionNote) = ("Kranich", decidedAt, note);
            }
            db.FinancingRequests.Add(request);
            restamps.Add(new Restamp(typeof(FinancingRequest), request.Id, filedAt, agent));
            added += 1 + request.Lines.Count;
        }
        return added;
    }

    private async Task<int> SeedColleagueFoodAsync(AppDbContext db, List<Restamp> restamps, CancellationToken ct)
    {
        var positions = (await db.FoodItems.Include(i => i.EvidenceItem).ToListAsync(ct)).Where(i => i.EvidenceItem is not null)
            .GroupBy(i => i.EvidenceItem!.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var existing = (await db.FoodRequests.IgnoreQueryFilters().Select(r => r.Justification).ToListAsync(ct)).OfType<string>().ToHashSet(StringComparer.Ordinal);

        (string Agent, string Justification, FoodRequestStatus Status, (string Name, int Quantity, int? Granted)[] Lines, string? Note, int? OverDrink, int DaysAgo)[] requests =
        [
            (Wolf, "Doppelschicht am Wochenende.", FoodRequestStatus.Requested, [("Burger", 2, null), ("Kaffee", 2, null), ("Wasserflasche", 1, null)], null, null, 2),
            (Luchs, "Verpflegung für die Nachtstreife.", FoodRequestStatus.Approved, [("Sandwich, belegt", 2, 2), ("Wasserflasche", 4, 3)], "Drei Flaschen, der Rest geht an die Tagschicht.", null, 1),
            (Greif, "Große Lage am Containerhafen.", FoodRequestStatus.Issued, [("Sandwich, belegt", 3, 3), ("Kaffee", 2, 2)], null, 2, 4),
            (Fuchs, "Nachschlag nach dem Lehrgang.", FoodRequestStatus.Rejected, [("Burger", 1, null)], "Heute steht Essen im Besprechungsraum.", null, 5),
            (Eule, "Kaffee für die Frühschicht.", FoodRequestStatus.Withdrawn, [("Kaffee", 1, null)], null, null, 9),
        ];

        var added = 0;
        foreach (var (agent, justification, status, lines, note, overDrink, daysAgo) in requests)
        {
            if (!existing.Add(justification) || lines.Any(l => !positions.ContainsKey(l.Name)))
            {
                continue;
            }
            var filedAt = DateTime.UtcNow.AddDays(-daysAgo);
            var request = new FoodRequest
            {
                CaseNumber = await caseNumbers.NextAsync(db, FoodPrefix, ct),
                AgentId = agent,
                Status = status,
                Justification = justification,
            };
            foreach (var (line, sorting) in lines.Select((l, i) => (l, i)))
            {
                var position = positions[line.Name];
                request.Lines.Add(new FoodRequestLine
                {
                    RequestId = request.Id,
                    ItemId = position.Id,
                    EvidenceItemId = position.EvidenceItemId,
                    ItemName = line.Name,
                    Kind = position.Kind,
                    Quantity = line.Quantity,
                    ApprovedQuantity = line.Granted,
                    Sorting = sorting,
                });
            }
            int Sum(FoodKind kind, Func<FoodRequestLine, int> of) => request.Lines.Where(l => l.Kind == kind).Sum(of);
            (request.FoodRequested, request.DrinkRequested) = (Sum(FoodKind.Food, l => l.Quantity), Sum(FoodKind.Drink, l => l.Quantity));
            var approved = status is FoodRequestStatus.Approved or FoodRequestStatus.Issued;
            if (approved)
            {
                (request.FoodApproved, request.DrinkApproved) = (Sum(FoodKind.Food, FoodService.EffectiveQuantity), Sum(FoodKind.Drink, FoodService.EffectiveQuantity));
                request.LimitWeekStart = FoodWeek.StartOf(filedAt.ToLocalTime());
                request.OverrunDrink = overDrink;
                request.OverrunReason = overDrink is null ? null : "Die Schicht dauerte länger als geplant.";
            }
            if (approved || status == FoodRequestStatus.Rejected)
            {
                (request.DeciderName, request.DecidedAt, request.DecisionNote) = ("Kranich", filedAt.AddHours(3), note);
            }
            if (status == FoodRequestStatus.Issued)
            {
                added += await IssueAsync(db, request, filedAt.AddHours(5), ct);
            }
            db.FoodRequests.Add(request);
            restamps.Add(new Restamp(typeof(FoodRequest), request.Id, filedAt, agent));
            added += 1 + request.Lines.Count;
        }
        return added;
    }

    // linked like a real issue
    private async Task<int> IssueAsync(AppDbContext db, FoodRequest request, DateTime at, CancellationToken ct)
    {
        var withdrawal = new EvidenceEntry
        {
            CaseNumber = await caseNumbers.NextAsync(db, EvidencePrefix, ct),
            Type = EvidenceEntryType.Withdrawal,
            OwnerType = EvidenceService.NooseOwner,
            HandlerAgentId = Kranich,
            Timestamp = at,
            Notes = $"Verpflegung {request.CaseNumber}",
        };
        db.EvidenceEntries.Add(withdrawal);
        foreach (var line in request.Lines)
        {
            db.EvidenceEntryLines.Add(new EvidenceEntryLine { EntryId = withdrawal.Id, ItemId = line.EvidenceItemId!, Quantity = FoodService.EffectiveQuantity(line) });
        }
        (request.IssuedAt, request.IssuedByName, request.EvidenceEntryId) = (at, "Kranich", withdrawal.Id);
        return 1 + request.Lines.Count;
    }

    // enough gaps for a month that fills more than one page
    private static async Task<int> SeedMonthOfAbsencesAsync(AppDbContext db, CancellationToken ct)
    {
        (string Agent, int FromOffset, int Days, AbsenceCategory Category, string Reason)[] specs =
        [
            (Wolf, -1, 3, AbsenceCategory.Sick, "Grippe, melde mich, sobald es besser ist."),
            (Fuchs, 2, 4, AbsenceCategory.Vacation, "Familienbesuch in Liberty City."),
            (Dachs, 4, 2, AbsenceCategory.Vacation, "Umzug."),
            (Specht, 1, 1, AbsenceCategory.RpBreak, "Ein Tag Pause."),
        ];
        var existing = (await db.Absences.IgnoreQueryFilters().Select(a => a.AgentId).Distinct().ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);
        var added = 0;
        foreach (var (agent, fromOffset, days, category, reason) in specs)
        {
            if (existing.Contains(agent))
            {
                continue;
            }
            var from = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(fromOffset));
            db.Absences.Add(new Absence
            {
                AgentId = agent,
                FromDate = from,
                ToDate = from.AddDays(days - 1),
                Days = days,
                Category = category,
                Reason = reason,
            });
            added++;
        }
        return added;
    }
}
