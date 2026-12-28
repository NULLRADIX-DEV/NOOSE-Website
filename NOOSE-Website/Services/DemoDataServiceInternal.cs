using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Abductions;
using NOOSE_Website.Data.Entities.Absences;
using NOOSE_Website.Data.Entities.Decorations;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Regulation;
using NOOSE_Website.Data.Entities.Evidence;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Financing;
using NOOSE_Website.Data.Entities.Food;
using NOOSE_Website.Data.Entities.Gamification;
using NOOSE_Website.Data.Entities.Informants;
using NOOSE_Website.Data.Entities.Kasse;
using NOOSE_Website.Data.Entities.Meetings;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;
using FeedbackEntry = NOOSE_Website.Data.Entities.Feedback.Feedback;

namespace NOOSE_Website.Services;

/// <summary>Demo data for the internal areas the demo database never had: treasury, evidence, financing, food, abductions, drug routes, feedback, informants, meetings, absences and badges.</summary>
public partial class DemoDataService
{
    private const string EvidencePrefix = "ASS";
    private const string FinancingPrefix = "FIN";
    private const string FoodPrefix = "VER";
    private const string AbductionPrefix = "ENT";
    private const string InformantPrefix = "VP";
    private const string MeetingPrefix = "BS";

    /// <summary>Opening balances first: the ledger folds forward, so a payout may never precede its deposit.</summary>
    private async Task<int> SeedTreasuryAsync(AppDbContext db, CancellationToken ct)
    {
        var added = 0;
        (KassenKonto Account, KassenBuchungArt Kind, decimal Amount, string Reason, int DaysAgo)[] bookings =
        [
            (KassenKonto.Gruengeld, KassenBuchungArt.Einzahlung, 750_000m, "Haushaltszuweisung des Innenministeriums Q3", 120),
            (KassenKonto.Gruengeld, KassenBuchungArt.Auszahlung, 18_400m, "Beschaffung Schutzausrüstung", 96),
            (KassenKonto.Gruengeld, KassenBuchungArt.Auszahlung, 9_800m, "Instandsetzung Dienstfahrzeug", 74),
            (KassenKonto.Gruengeld, KassenBuchungArt.Einzahlung, 250_000m, "Nachtragshaushalt Sonderlage Hafen", 60),
            (KassenKonto.Schwarzgeld, KassenBuchungArt.Einzahlung, 320_000m, "Sicherstellung bei der Razzia Rancho-Lagerhaus", 88),
            (KassenKonto.Schwarzgeld, KassenBuchungArt.Auszahlung, 12_000m, "V-Personen-Honorar", 52),
            (KassenKonto.Schwarzgeld, KassenBuchungArt.Einzahlung, 95_000m, "Sicherstellung Containerhafen", 33),
        ];

        var existing = (await db.KassenBuchungen.IgnoreQueryFilters().Select(b => b.Reason).ToListAsync(ct))
            .Where(r => r is not null).Select(r => r!).ToHashSet(StringComparer.Ordinal);

        foreach (var (account, kind, amount, reason, daysAgo) in bookings)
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
                BookedById = DemoIdentity.AgentId,
                Timestamp = DateTime.UtcNow.AddDays(-daysAgo),
            });
            added++;
        }

        (string Name, KassenKonto Account, KassenBuchungArt Kind, decimal Amount, string Reason, int Sort)[] templates =
        [
            ("Nachschub Schutzwesten", KassenKonto.Gruengeld, KassenBuchungArt.Auszahlung, 12_000m, "Beschaffung Schutzausrüstung", 10),
            ("Amnestie-Spritzen", KassenKonto.Gruengeld, KassenBuchungArt.Auszahlung, 2_500m, "Nachschub Amnestie-Spritzen", 20),
            ("V-Personen-Honorar", KassenKonto.Schwarzgeld, KassenBuchungArt.Auszahlung, 3_000m, "Honorar für eine Vertrauensperson", 30),
        ];
        var knownTemplates = (await db.KassenVorlagen.IgnoreQueryFilters().Select(v => v.Name).ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, account, kind, amount, reason, sort) in templates)
        {
            if (!knownTemplates.Add(name))
            {
                continue;
            }
            db.KassenVorlagen.Add(new KassenBuchungVorlage
            {
                Name = name,
                Account = account,
                Kind = kind,
                Amount = amount,
                Reason = reason,
                IsActive = true,
                Sorting = sort,
            });
            added++;
        }
        return added;
    }

    /// <summary>Evidence catalogue plus a ledger of deposits and one withdrawal; stock is folded from the entries.</summary>
    private async Task<int> SeedEvidenceAsync(
        AppDbContext db, Dictionary<string, Person> people, CancellationToken ct)
    {
        (string Name, string Category, string Description, int Deposited, int Withdrawn)[] specs =
        [
            ("Combat Pistol", "Waffen", "Bei der Razzia im Rancho-Lagerhaus sichergestellt.", 14, 2),
            ("Pump Shotgun", "Waffen", "Aus einem Fahrzeugversteck an der Route 68.", 6, 0),
            ("Kevlarweste (FIB-Ausgabe)", "Schutzausrüstung", "Aus einer Lieferung entwendet und wieder aufgefunden.", 9, 3),
            ("Bargeld, gebündelt", "Wertsachen", "Sicherstellung Containerhafen, Bündel zu je 10.000 $.", 32, 0),
            ("Mobiltelefon, entsperrt", "Kommunikation", "Auswertung durch die Technik läuft.", 5, 1),
            ("Amnestie-Spritze", "Medizinisch", "Bestand der Behörde.", 25, 8),
            ("Funkgerät, modifiziert", "Kommunikation", "Abgehört auf einer Behördenfrequenz.", 3, 0),
        ];

        var items = (await db.EvidenceItems.IgnoreQueryFilters().ToListAsync(ct))
            .GroupBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var suggestions = (await db.ProfileSuggestions
                .Where(s => s.Type == SuggestionType.EvidenceCategory)
                .Select(s => s.Value).ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var added = 0;
        var fresh = new List<(EvidenceItem Item, int Deposited, int Withdrawn)>();
        foreach (var (name, category, description, deposited, withdrawn) in specs)
        {
            if (suggestions.Add(category))
            {
                db.ProfileSuggestions.Add(new ProfileSuggestion { Type = SuggestionType.EvidenceCategory, Value = category });
                added++;
            }
            if (items.TryGetValue(name, out var known))
            {
                // only one that still is the invented one
                if (!known.IsDeleted && known.Description == description && await DrawEvidenceAsync(known, ct))
                {
                    added++;
                }
                continue;
            }
            var item = new EvidenceItem { Name = name, Category = category, Description = description };
            await DrawEvidenceAsync(item, ct);
            db.EvidenceItems.Add(item);
            items[name] = item;
            fresh.Add((item, deposited, withdrawn));
            added++;
        }
        if (fresh.Count == 0)
        {
            return added;
        }

        var owner = people.Values.FirstOrDefault(p => !p.IsRestricted && !p.IsDeleted);

        var deposit = new EvidenceEntry
        {
            CaseNumber = await caseNumbers.NextAsync(db, EvidencePrefix, ct),
            Type = EvidenceEntryType.Deposit,
            OwnerType = "NOOSE",
            OwnerId = null,
            HandlerAgentId = DemoIdentity.AgentId,
            Timestamp = DateTime.UtcNow.AddDays(-60),
            Notes = "Sammel-Einlagerung nach den Sicherstellungen der vergangenen Wochen.",
        };
        db.EvidenceEntries.Add(deposit);
        added++;
        foreach (var (item, quantity, _) in fresh)
        {
            db.EvidenceEntryLines.Add(new EvidenceEntryLine { EntryId = deposit.Id, ItemId = item.Id, Quantity = quantity });
            added++;
        }

        // a second delivery, so the ledger has more than a start and an end
        var later = new EvidenceEntry
        {
            CaseNumber = await caseNumbers.NextAsync(db, EvidencePrefix, ct),
            Type = EvidenceEntryType.Deposit,
            OwnerType = owner is null ? "NOOSE" : nameof(Person),
            OwnerId = owner?.Id,
            HandlerAgentId = DemoIdentity.AgentId,
            Timestamp = DateTime.UtcNow.AddDays(-4),
            Notes = "Nachträglich im Fahrzeug gefunden.",
        };
        db.EvidenceEntries.Add(later);
        added++;
        foreach (var (item, _, _) in fresh.Take(2))
        {
            db.EvidenceEntryLines.Add(new EvidenceEntryLine { EntryId = later.Id, ItemId = item.Id, Quantity = 1 });
            added++;
        }

        var withdrawals = fresh.Where(f => f.Withdrawn > 0).ToList();
        if (withdrawals.Count > 0)
        {
            var withdrawal = new EvidenceEntry
            {
                CaseNumber = await caseNumbers.NextAsync(db, EvidencePrefix, ct),
                Type = EvidenceEntryType.Withdrawal,
                OwnerType = owner is null ? "NOOSE" : nameof(Person),
                OwnerId = owner?.Id,
                HandlerAgentId = DemoIdentity.AgentId,
                Timestamp = DateTime.UtcNow.AddDays(-18),
                Notes = "Herausgabe an die Ermittlungsführung für die Auswertung.",
            };
            db.EvidenceEntries.Add(withdrawal);
            added++;
            foreach (var (item, _, quantity) in withdrawals)
            {
                db.EvidenceEntryLines.Add(new EvidenceEntryLine { EntryId = withdrawal.Id, ItemId = item.Id, Quantity = quantity });
                added++;
            }
        }
        return added;
    }

    /// <summary>Equipment catalogue plus three requests, one of them paid out against a real treasury booking.</summary>
    private async Task<int> SeedFinancingAsync(AppDbContext db, CancellationToken ct)
    {
        (string Name, string Category, decimal Price, int Subsidy, Rank MinRank, int Max, int Sort)[] catalogue =
        [
            ("Dienstwaffe Combat Pistol", "Bewaffnung", 4_500m, 80, Rank.Trainee, 1, 10),
            ("Schutzweste, verstärkt", "Schutzausrüstung", 6_200m, 90, Rank.Trainee, 1, 20),
            ("Funkgerät, verschlüsselt", "Kommunikation", 2_800m, 100, Rank.Trainee, 2, 30),
            ("Dienstfahrzeug, ziviler Aufbau", "Fahrzeuge", 68_000m, 60, Rank.SeniorSpecialAgent, 1, 40),
            ("Nachtsichtgerät", "Technik", 9_400m, 70, Rank.SpecialAgent, 1, 50),
        ];

        var suggestions = (await db.ProfileSuggestions
                .Where(s => s.Type == SuggestionType.FinancingCategory)
                .Select(s => s.Value).ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var items = (await db.FinancingItems.IgnoreQueryFilters().ToListAsync(ct))
            .GroupBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var added = 0;
        foreach (var (name, category, price, subsidy, minRank, max, sort) in catalogue)
        {
            if (suggestions.Add(category))
            {
                db.ProfileSuggestions.Add(new ProfileSuggestion { Type = SuggestionType.FinancingCategory, Value = category });
                added++;
            }
            if (items.ContainsKey(name))
            {
                continue;
            }
            var item = new FinancingItem
            {
                Name = name,
                Category = category,
                Description = null,
                UnitPrice = price,
                SubsidyPercent = subsidy,
                MinimumRank = minRank,
                MaxQuantity = max,
                IsActive = true,
                Sorting = sort,
            };
            db.FinancingItems.Add(item);
            items[name] = item;
            added++;
        }

        var existingRequests = (await db.FinancingRequests.IgnoreQueryFilters()
                .Select(r => r.Justification).ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);

        (string Justification, FinancingStatus Status, string ItemName, int Quantity, int DaysAgo)[] requests =
        [
            ("Ersatzbeschaffung nach dem Einsatz in Paleto Bay. Die alte Weste wurde dabei beschädigt.",
                FinancingStatus.Paid, "Schutzweste, verstärkt", 1, 21),
            ("Für die verdeckte Observation im Hafenbereich wird ein Nachtsichtgerät benötigt.",
                FinancingStatus.Approved, "Nachtsichtgerät", 1, 9),
            ("Zweites Funkgerät für den Streifendienst, das vorhandene fällt regelmäßig aus.",
                FinancingStatus.Requested, "Funkgerät, verschlüsselt", 1, 2),
        ];

        foreach (var (justification, status, itemName, quantity, daysAgo) in requests)
        {
            if (!existingRequests.Add(justification) || !items.TryGetValue(itemName, out var item))
            {
                continue;
            }
            var gross = item.UnitPrice * quantity;
            var subsidy = Math.Round(gross * item.SubsidyPercent / 100m, 2);
            var decided = status is FinancingStatus.Approved or FinancingStatus.Paid;

            string? bookingId = null;
            if (status == FinancingStatus.Paid)
            {
                var payout = new KassenBuchung
                {
                    CaseNumber = await caseNumbers.NextAsync(db, KassePrefix, ct),
                    Account = KassenKonto.Gruengeld,
                    Kind = KassenBuchungArt.Auszahlung,
                    Amount = subsidy,
                    Reason = $"Finanzierung: {itemName}",
                    BookedById = DemoIdentity.AgentId,
                    Timestamp = DateTime.UtcNow.AddDays(-daysAgo + 3),
                };
                db.KassenBuchungen.Add(payout);
                bookingId = payout.Id;
                added++;
            }

            var request = new FinancingRequest
            {
                CaseNumber = await caseNumbers.NextAsync(db, FinancingPrefix, ct),
                AgentId = DemoIdentity.AgentId,
                Status = status,
                Justification = justification,
                RequestedGross = gross,
                RequestedSubsidy = subsidy,
                ApprovedSubsidy = decided ? subsidy : null,
                BudgetYear = decided ? DateTime.UtcNow.Year : null,
                BudgetMonth = decided ? DateTime.UtcNow.Month : null,
                DeciderName = decided ? DemoIdentity.Codename : null,
                DecidedAt = decided ? DateTime.UtcNow.AddDays(-daysAgo + 2) : null,
                DecisionNote = decided ? "In voller Höhe genehmigt." : null,
                PaidAt = status == FinancingStatus.Paid ? DateTime.UtcNow.AddDays(-daysAgo + 3) : null,
                PaidByName = status == FinancingStatus.Paid ? DemoIdentity.Codename : null,
                KassenBuchungId = bookingId,
            };
            db.FinancingRequests.Add(request);
            db.FinancingRequestLines.Add(new FinancingRequestLine
            {
                RequestId = request.Id,
                ItemId = item.Id,
                ItemName = item.Name,
                Category = item.Category,
                UnitPrice = item.UnitPrice,
                SubsidyPercent = item.SubsidyPercent,
                Quantity = quantity,
                ApprovedQuantity = decided ? quantity : null,
                Sorting = 0,
            });
            added += 2;
        }
        return added;
    }

    /// <summary>Food and drinks in the FIB stock, a small catalog and two requests, one issued against a real withdrawal.</summary>
    private async Task<int> SeedFoodAsync(AppDbContext db, CancellationToken ct)
    {
        const string category = "Verpflegung";
        (string Name, string Description, FoodKind Kind, int Deposited, int Max, int Sort)[] specs =
        [
            ("Sandwich, belegt", "Aus der Kantine, täglich frisch.", FoodKind.Food, 40, 3, 10),
            ("Burger", "Vom Lieferdienst am Mission Row.", FoodKind.Food, 25, 2, 20),
            ("Wasserflasche", "Stilles Wasser, 0,5 l.", FoodKind.Drink, 60, 4, 30),
            ("Kaffee", "Thermobecher für lange Schichten.", FoodKind.Drink, 30, 2, 40),
        ];

        var suggestions = (await db.ProfileSuggestions
                .Where(s => s.Type == SuggestionType.EvidenceCategory)
                .Select(s => s.Value).ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var evidenceItems = (await db.EvidenceItems.IgnoreQueryFilters().ToListAsync(ct))
            .GroupBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var catalog = (await db.FoodItems.IgnoreQueryFilters().ToListAsync(ct))
            .GroupBy(i => i.EvidenceItemId)
            .ToDictionary(g => g.Key, g => g.First());

        var added = 0;
        if (suggestions.Add(category))
        {
            db.ProfileSuggestions.Add(new ProfileSuggestion { Type = SuggestionType.EvidenceCategory, Value = category });
            added++;
        }

        var fresh = new List<(EvidenceItem Item, int Deposited)>();
        var positions = new Dictionary<string, FoodItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, description, kind, deposited, max, sort) in specs)
        {
            if (!evidenceItems.TryGetValue(name, out var evidenceItem))
            {
                evidenceItem = new EvidenceItem { Name = name, Category = category, Description = description };
                db.EvidenceItems.Add(evidenceItem);
                evidenceItems[name] = evidenceItem;
                fresh.Add((evidenceItem, deposited));
                added++;
            }
            if (!catalog.TryGetValue(evidenceItem.Id, out var position))
            {
                position = new FoodItem
                {
                    EvidenceItemId = evidenceItem.Id,
                    Kind = kind,
                    MaxQuantity = max,
                    IsActive = true,
                    Sorting = sort,
                };
                db.FoodItems.Add(position);
                catalog[evidenceItem.Id] = position;
                added++;
            }
            positions[name] = position;
        }

        if (fresh.Count > 0)
        {
            var deposit = new EvidenceEntry
            {
                CaseNumber = await caseNumbers.NextAsync(db, EvidencePrefix, ct),
                Type = EvidenceEntryType.Deposit,
                OwnerType = EvidenceService.NooseOwner,
                OwnerId = null,
                HandlerAgentId = DemoIdentity.AgentId,
                Timestamp = DateTime.UtcNow.AddDays(-30),
                Notes = "Einlagerung der Verpflegung für den Dienstbetrieb.",
            };
            db.EvidenceEntries.Add(deposit);
            added++;
            foreach (var (item, quantity) in fresh)
            {
                db.EvidenceEntryLines.Add(new EvidenceEntryLine { EntryId = deposit.Id, ItemId = item.Id, Quantity = quantity });
                added++;
            }
        }

        var existingRequests = (await db.FoodRequests.IgnoreQueryFilters()
                .Select(r => r.Justification).ToListAsync(ct))
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);

        (string Justification, FoodRequestStatus Status, (string Name, int Quantity)[] Lines, int DaysAgo)[] requests =
        [
            ("Lange Observation in Sandy Shores, Ablösung erst am Morgen.",
                FoodRequestStatus.Issued, [("Burger", 1), ("Kaffee", 2)], 3),
            ("Nachtschicht am Hafen.",
                FoodRequestStatus.Requested, [("Sandwich, belegt", 2), ("Wasserflasche", 2)], 0),
        ];

        foreach (var (justification, status, lines, daysAgo) in requests)
        {
            if (!existingRequests.Add(justification) || lines.Any(l => !positions.ContainsKey(l.Name)))
            {
                continue;
            }
            var issued = status == FoodRequestStatus.Issued;
            var caseNumber = await caseNumbers.NextAsync(db, FoodPrefix, ct);
            var filedAt = DateTime.UtcNow.AddDays(-daysAgo);
            var request = new FoodRequest
            {
                CaseNumber = caseNumber,
                AgentId = DemoIdentity.AgentId,
                Status = status,
                Justification = justification,
            };
            var sorting = 0;
            foreach (var (name, quantity) in lines)
            {
                var position = positions[name];
                request.Lines.Add(new FoodRequestLine
                {
                    RequestId = request.Id,
                    ItemId = position.Id,
                    EvidenceItemId = position.EvidenceItemId,
                    ItemName = name,
                    Kind = position.Kind,
                    Quantity = quantity,
                    ApprovedQuantity = issued ? quantity : null,
                    Sorting = sorting++,
                });
            }
            request.FoodRequested = request.Lines.Where(l => l.Kind == FoodKind.Food).Sum(l => l.Quantity);
            request.DrinkRequested = request.Lines.Where(l => l.Kind == FoodKind.Drink).Sum(l => l.Quantity);

            if (issued)
            {
                // linked like a real issue
                var withdrawal = new EvidenceEntry
                {
                    CaseNumber = await caseNumbers.NextAsync(db, EvidencePrefix, ct),
                    Type = EvidenceEntryType.Withdrawal,
                    OwnerType = EvidenceService.NooseOwner,
                    OwnerId = null,
                    HandlerAgentId = DemoIdentity.AgentId,
                    Timestamp = filedAt.AddHours(2),
                    Notes = $"Verpflegung {caseNumber} · {DemoIdentity.Codename}",
                };
                db.EvidenceEntries.Add(withdrawal);
                added++;
                foreach (var line in request.Lines)
                {
                    db.EvidenceEntryLines.Add(new EvidenceEntryLine
                    {
                        EntryId = withdrawal.Id,
                        ItemId = line.EvidenceItemId!,
                        Quantity = line.Quantity,
                    });
                    added++;
                }

                request.FoodApproved = request.FoodRequested;
                request.DrinkApproved = request.DrinkRequested;
                request.LimitWeekStart = FoodWeek.StartOf(filedAt.ToLocalTime());
                request.DeciderName = DemoIdentity.Codename;
                request.DecidedAt = filedAt.AddHours(1);
                request.DecisionNote = "Angenommen.";
                request.IssuedAt = filedAt.AddHours(2);
                request.IssuedByName = DemoIdentity.Codename;
                request.EvidenceEntryId = withdrawal.Id;
            }

            db.FoodRequests.Add(request);
            added += 1 + request.Lines.Count;
        }
        return added;
    }

    /// <summary>One abduction of the demo agent, with a leak and the records it compromised.</summary>
    private async Task<int> SeedAbductionAsync(
        AppDbContext db, Dictionary<string, Person> people, Dictionary<string, Faction> factions, CancellationToken ct)
    {
        if (await db.AgentAbductions.IgnoreQueryFilters().AnyAsync(ct))
        {
            return 0;
        }
        var faction = factions.Values.FirstOrDefault(f => !f.IsRestricted && !f.IsStateFaction);
        if (faction is null)
        {
            return 0;
        }

        var abduction = new AgentAbduction
        {
            CaseNumber = await caseNumbers.NextAsync(db, AbductionPrefix, ct),
            VictimAgentId = DemoIdentity.AgentId,
            PerpetratorType = nameof(Faction),
            PerpetratorId = faction.Id,
            Timestamp = DateTime.UtcNow.AddDays(-27),
            ReleasedAt = DateTime.UtcNow.AddDays(-27).AddHours(6),
            Location = "Lagerhalle, Elysian Island",
            TruthSerum = true,
            InformationLeaked = true,
            LeakCategories = LeakCategory.Safehouses | LeakCategory.Operations,
            LeakSeverity = LeakSeverity.High,
            Outcome = AbductionOutcome.Rescued,
            Notes = "Befreiung durch das HRT nach sechs Stunden. Der Agent wurde unter Wahrheitsserum befragt; "
                + "nach eigener Aussage wurden zwei Deckadressen und eine laufende Maßnahme preisgegeben.",
        };
        db.AgentAbductions.Add(abduction);
        var added = 1;

        var target = people.Values.FirstOrDefault(p => !p.IsRestricted && !p.IsDeleted);
        if (target is not null)
        {
            db.AbductionCompromises.Add(new AbductionCompromise
            {
                AbductionId = abduction.Id,
                TargetType = nameof(Person),
                TargetId = target.Id,
                Status = CompromiseStatus.Compromised,
                Note = "Deckadresse im Zusammenhang mit dieser Akte wurde preisgegeben.",
            });
            added++;
        }
        db.AbductionCompromises.Add(new AbductionCompromise
        {
            AbductionId = abduction.Id,
            TargetType = nameof(Faction),
            TargetId = faction.Id,
            Status = CompromiseStatus.Cleared,
            Note = "Zugangsdaten gewechselt, Einstufung zurückgenommen.",
            ClearedAt = DateTime.UtcNow.AddDays(-20),
            ClearedById = DemoIdentity.AgentId,
        });
        return added + 1;
    }

    /// <summary>A year of abducted colleagues, so the statistics show when they happened and how they ended.</summary>
    private async Task<int> SeedColleagueAbductionsAsync(AppDbContext db, Dictionary<string, Faction> factions, CancellationToken ct)
    {
        var suspects = factions.Values.Where(f => !f.IsRestricted && !f.IsStateFaction).OrderBy(f => f.Name, StringComparer.Ordinal).Take(3).ToList();
        if (suspects.Count == 0)
        {
            return 0;
        }
        (string Agent, int DaysAgo, AbductionOutcome Outcome, LeakSeverity Leak, string Location)[] cases =
        [
            (Fuchs, 1, AbductionOutcome.StillHeld, LeakSeverity.None, "Lagerhaus am Hafen von Paleto Bay"),
            (Habicht, 64, AbductionOutcome.Escaped, LeakSeverity.Low, "Rohbau in Davis"),
            (Greif, 96, AbductionOutcome.Released, LeakSeverity.None, "Werkstatt in La Mesa"),
            (Luchs, 101, AbductionOutcome.RansomPaid, LeakSeverity.Medium, "Keller in Vinewood"),
            (Baer, 158, AbductionOutcome.Rescued, LeakSeverity.None, "Farm in Grapeseed"),
            (Habicht, 219, AbductionOutcome.Rescued, LeakSeverity.High, "Silo bei Sandy Shores"),
            (Greif, 287, AbductionOutcome.Escaped, LeakSeverity.None, "Parkhaus in Pillbox Hill"),
        ];
        var existing = (await db.AgentAbductions.IgnoreQueryFilters().Select(a => a.Location).ToListAsync(ct)).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var added = 0;
        foreach (var (agent, daysAgo, outcome, leak, location) in cases)
        {
            if (!existing.Add(location))
            {
                continue;
            }
            var at = DateTime.UtcNow.AddDays(-daysAgo);
            db.AgentAbductions.Add(new AgentAbduction
            {
                CaseNumber = await caseNumbers.NextAsync(db, AbductionPrefix, ct),
                VictimAgentId = agent,
                PerpetratorType = nameof(Faction),
                PerpetratorId = suspects[added % suspects.Count].Id,
                Timestamp = at,
                ReleasedAt = outcome == AbductionOutcome.StillHeld ? null : at.AddHours(5 + added),
                Location = location,
                InformationLeaked = leak != LeakSeverity.None,
                LeakCategories = leak == LeakSeverity.None ? LeakCategory.None : LeakCategory.Operations,
                LeakSeverity = leak,
                Outcome = outcome,
            });
            added++;
        }
        return added;
    }

    private async Task<int> SeedDrugRoutesAsync(
        AppDbContext db, Dictionary<string, Person> people, Dictionary<string, Faction> factions, CancellationToken ct)
    {
        var existing = (await db.DrugRoutes.IgnoreQueryFilters().Select(r => r.Designation).ToListAsync(ct))
            .Select(DrugRouteRules.Key)
            .ToHashSet();
        var categories = await db.DrugRouteCategories.ToDictionaryAsync(c => c.Name, c => c.Id, ct);
        var added = 0;
        foreach (var spec in DemoDataSeed.DrugRoutes)
        {
            if (existing.Contains(DrugRouteRules.Key(spec.Designation)))
            {
                continue;
            }
            var route = new DrugRoute
            {
                CaseNumber = await caseNumbers.NextAsync(db, "DR", ct),
                Designation = spec.Designation,
                Substance = spec.Substance,
                CategoryId = spec.Category is { } category ? categories.GetValueOrDefault(category) : null,
                Description = spec.Description,
                Findings = spec.Findings,
                FactionId = factions.TryGetValue(spec.Faction, out var faction) ? faction.Id : null,
                Classification = Classification.SuspicionCase,
                CreatedById = DemoIdentity.AgentId,
            };
            var order = 0;
            foreach (var (kind, location, description) in spec.Stations)
            {
                route.Stations.Add(new DrugRouteStation { SortOrder = ++order, Kind = kind, Location = location, Description = description });
            }
            foreach (var (name, role) in spec.People)
            {
                if (people.TryGetValue(name, out var person))
                {
                    route.People.Add(new DrugRoutePerson { PersonId = person.Id, Role = role });
                }
            }
            db.DrugRoutes.Add(route);
            foreach (var (daysAgo, hour, station, count, note) in spec.Sightings)
            {
                db.DrugRouteSightings.Add(new DrugRouteSighting
                {
                    DrugRouteId = route.Id,
                    StationId = station is { } index ? route.Stations[index].Id : null,
                    SeenAt = DateTime.UtcNow.Date.AddDays(-daysAgo).AddHours(hour),
                    PersonCount = count,
                    Note = note,
                    CreatedById = DemoIdentity.AgentId,
                });
            }
            added += 1 + route.Stations.Count + route.People.Count + spec.Sightings.Length;
        }
        return added;
    }

    private static async Task<int> SeedFeedbackAsync(AppDbContext db, List<TimeStamp> stamps, CancellationToken ct)
    {
        (FeedbackKind Kind, string Route, string? Tab, string Text, FeedbackStatus Status, string? Response, int DaysAgo)[] specs =
        [
            (FeedbackKind.Improvement, "/fahndung", "observationen",
                "Bitte einen Filter nach Aktualität in der Observationsliste ergänzen — bei über 200 Einträgen "
                + "findet man die frischen nicht mehr.",
                FeedbackStatus.Accepted, "Guter Vorschlag, kommt mit dem nächsten Update.", 12),
            (FeedbackKind.Bug, "/graph", null,
                "Der Beziehungsgraph verliert beim Wechsel in den Vollbildmodus das gespeicherte Layout.",
                FeedbackStatus.InProgress, "Nachgestellt, Ursache liegt im Resize-Handler. Wird behoben.", 8),
            (FeedbackKind.FeatureRequest, "/hinweise", null,
                "Es wäre hilfreich, einen Hinweis direkt aus dem Posteingang heraus einer bestehenden Observation "
                + "zuordnen zu können, statt erst die Akte zu öffnen.",
                FeedbackStatus.New, null, 3),
            (FeedbackKind.Complaint, "/statistik", null,
                "Der CSV-Export bricht bei Umlauten in Excel um. Bitte BOM prüfen.",
                FeedbackStatus.Done, "Der Export trägt jetzt ein UTF-8-BOM.", 30),
            (FeedbackKind.Improvement, "/kalender", null,
                "Im Kalender fehlt eine Wochenansicht mit Agentenspalten.",
                FeedbackStatus.Deferred, "Zurückgestellt, bis klar ist, wer die Räume pflegt.", 44),
        ];

        var existing = (await db.Feedbacks.IgnoreQueryFilters().Select(f => f.Text).ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);

        var added = 0;
        foreach (var (kind, route, tab, text, status, response, daysAgo) in specs)
        {
            if (!existing.Add(text))
            {
                continue;
            }
            var created = DateTime.UtcNow.AddDays(-daysAgo);
            var entry = new FeedbackEntry
            {
                AgentId = DemoIdentity.AgentId,
                Kind = kind,
                PageRoute = route,
                PageTab = tab,
                Text = text,
                Status = status,
                Response = response,
                DeciderName = response is null ? null : DemoIdentity.Codename,
                DecidedAt = response is null ? null : created.AddDays(1),
            };
            db.Feedbacks.Add(entry);
            stamps.Add(new TimeStamp("Feedback", entry.Id, created));
            added++;
        }
        return added;
    }

    /// <summary>Informants with their meeting log; each is tied to an existing person record.</summary>
    private async Task<int> SeedInformantsAsync(
        AppDbContext db, Dictionary<string, Person> people, Dictionary<string, Faction> factions, CancellationToken ct)
    {
        var taken = (await db.Informants.IgnoreQueryFilters()
                .Where(i => i.PersonId != null).Select(i => i.PersonId!).ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);
        if (taken.Count > 0)
        {
            return 0;
        }

        var candidates = people.Values
            .Where(p => !p.IsRestricted && !p.IsDeleted)
            .OrderBy(p => p.ThreatScore ?? 0)
            .Take(3)
            .ToList();
        var faction = factions.Values.FirstOrDefault(f => !f.IsRestricted && !f.IsStateFaction);

        (InformantReliability Reliability, InformantStatus Status, string Description, string Contact, string[] Meetings)[] specs =
        [
            (InformantReliability.B, InformantStatus.Active,
                "Fahrer im Umfeld der Führungsebene; kennt Routen und Treffpunkte.",
                "Treffpunkt: Parkhaus Vinewood Blvd, Ebene 3",
                [
                    "Meldet eine geplante Waffenlieferung über den Hafen, Zeitfenster unklar.",
                    "Bestätigt die Lieferung; nennt zwei Fahrzeuge und eine Uhrzeit.",
                    "Keine neuen Erkenntnisse, wirkt angespannt. Kontaktfrequenz reduziert.",
                ]),
            (InformantReliability.C, InformantStatus.Active,
                "Barkeeper, hört Gespräche im Umfeld der Gruppierung mit.",
                "Kontakt über Prepaid-Nummer, Rückruf nur abends",
                [
                    "Berichtet von einem Streit zwischen zwei Untergruppen.",
                    "Nennt einen Namen, der bereits in der Akte steht — Angaben decken sich.",
                ]),
            (InformantReliability.D, InformantStatus.Burned,
                "Ehemaliges Mitglied; Quelle gilt seit dem Vorfall im Hafen als verbrannt.",
                "kein Kontakt mehr",
                [
                    "Letztes Treffen; Quelle berichtet von Verdacht innerhalb der Gruppierung.",
                ]),
        ];

        var added = 0;
        for (var i = 0; i < specs.Length && i < candidates.Count; i++)
        {
            var (reliability, status, description, contact, meetings) = specs[i];
            var person = candidates[i];
            var informant = new Informant
            {
                CaseNumber = await caseNumbers.NextAsync(db, InformantPrefix, ct),
                PersonId = person.Id,
                FactionId = faction?.Id,
                Description = description,
                ContactInfo = contact,
                Notes = "Angaben werden laufend mit der Funkaufklärung abgeglichen.",
                Reliability = reliability,
                Status = status,
                HandlerId = DemoIdentity.AgentId,
            };
            db.Informants.Add(informant);
            added++;

            var day = 40;
            foreach (var content in meetings)
            {
                db.InformantMeetings.Add(new InformantMeeting
                {
                    InformantId = informant.Id,
                    MeetingDate = DateTime.UtcNow.AddDays(-day),
                    HasTime = true,
                    Location = contact,
                    Content = content,
                });
                day -= 12;
                added++;
            }
        }
        return added;
    }

    /// <summary>Two past meetings with agenda and minutes plus one upcoming and one running; reminders pre-stamped so the worker stays quiet.</summary>
    private async Task<int> SeedMeetingsAsync(AppDbContext db, CancellationToken ct)
    {
        var existing = (await db.Meetings.IgnoreQueryFilters().Select(m => m.Title).ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        (string Title, int DaysOffset, MeetingStatus Status, string[] Agenda, string? Minutes)[] specs =
        [
            ("Wochenbesprechung Lagebild (KW 34)", -14, MeetingStatus.Held,
                ["Lagebild Süden der Stadt", "Stand Hafenobservation", "Personalien und Abmeldungen", "Verschiedenes"],
                "Lagebild besprochen. Die Observation im Hafen wird um zwei Wochen verlängert; Zuständigkeit bleibt "
                + "bei der Ermittlungsführung. Für die Gefahrenlage wurde eine Anhebung auf „DEFCON 4\" beschlossen."),
            ("Wochenbesprechung Lagebild (KW 35)", -7, MeetingStatus.Held,
                ["Rückblick Zugriff Hafenviertel", "Auswertung Bürgerhinweise", "Kopfgeld-Budget", "Verschiedenes"],
                "Der Zugriff im Hafenviertel verlief ohne Zwischenfälle. Die Auswertung der Bürgerhinweise ergab eine "
                + "deutlich gestiegene Zahl verwertbarer Meldungen. Das Kopfgeld-Budget wird aus dem Nachtragshaushalt gedeckt."),
            ("Wochenbesprechung Lagebild (KW 36)", 3, MeetingStatus.Planned,
                ["Lagebild", "Stand der offenen Ausschreibungen", "Öffentlicher Bereich: Rückmeldungen", "Verschiedenes"],
                null),
        ];

        var added = 0;
        foreach (var (title, dayOffset, status, agenda, minutes) in specs)
        {
            if (!existing.Add(title))
            {
                continue;
            }
            var start = DateTime.UtcNow.AddDays(dayOffset).Date.AddHours(19);
            var meeting = new Meeting
            {
                CaseNumber = await caseNumbers.NextAsync(db, MeetingPrefix, ct),
                Title = title,
                Start = start,
                End = start.AddHours(1),
                Location = "Lagezentrum, FIB HQ",
                Status = status,
                MinutesHtml = minutes is null ? null : Paragraph(minutes),
                AttendanceClosedAt = status == MeetingStatus.Held ? start.AddHours(2) : null,
                // pre-stamped so the reminder worker does not fire for seeded rows
                ReminderDaySentAt = start.AddDays(-1),
                ReminderSoonSentAt = start.AddMinutes(-30),
            };
            db.Meetings.Add(meeting);
            added++;

            var order = 0;
            foreach (var item in agenda)
            {
                db.MeetingAgendaItems.Add(new MeetingAgendaItem
                {
                    MeetingId = meeting.Id,
                    Title = item,
                    Sorting = order++,
                });
                added++;
            }

            if (status == MeetingStatus.Held)
            {
                db.MeetingAttendances.Add(new MeetingAttendance
                {
                    MeetingId = meeting.Id,
                    AgentId = DemoIdentity.AgentId,
                    Status = MeetingAttendanceStatus.Present,
                    Origin = MeetingAbsenceOrigin.None,
                });
                added++;
            }
        }
        return added + (existing.Add(RunningMeeting) ? await SeedRunningMeetingAsync(db, ct) : 0);
    }

    private const string RunningMeeting = "Lagerunde vor der Nachtschicht";

    /// <summary>One meeting that has just begun, so the page of a running one shows something.</summary>
    private async Task<int> SeedRunningMeetingAsync(AppDbContext db, CancellationToken ct)
    {
        var start = DateTime.UtcNow.AddMinutes(-20);
        var meeting = new Meeting
        {
            CaseNumber = await caseNumbers.NextAsync(db, MeetingPrefix, ct),
            Title = RunningMeeting,
            Start = start,
            End = start.AddHours(3),
            Location = "Besprechungsraum 2, FIB HQ",
            ReminderDaySentAt = start.AddDays(-1),
            ReminderSoonSentAt = start.AddMinutes(-30),
        };
        db.Meetings.Add(meeting);

        (string Title, string? Note, bool Done)[] agenda =
        [
            ("Übergabe der Tagschicht", "Ruhiger Tag, zwei offene Funksprüche. Fuchs kümmert sich.", true),
            ("Wer übernimmt das Terminal Nord?", "Dachs und Specht lösen um 22 Uhr ab.", false),
            ("Fahrzeuge und Ausrüstung", null, false),
            ("Verschiedenes", null, false),
        ];
        for (var i = 0; i < agenda.Length; i++)
        {
            var (title, note, done) = agenda[i];
            db.MeetingAgendaItems.Add(new MeetingAgendaItem
            {
                MeetingId = meeting.Id, Title = title, Sorting = i, NotesHtml = note is null ? null : Paragraph(note), Done = done,
                DoneAt = done ? start.AddMinutes(8) : null,
            });
        }

        string[] there = [Falke, Habicht, Fuchs, Dachs, Specht];
        foreach (var agent in there)
        {
            db.MeetingAttendances.Add(new MeetingAttendance
            {
                MeetingId = meeting.Id, AgentId = agent, Status = MeetingAttendanceStatus.Present, MarkedAt = start.AddMinutes(2), MarkedById = Falke,
            });
        }
        return 1 + agenda.Length + there.Length;
    }

    private static async Task<int> SeedAbsencesAsync(AppDbContext db, CancellationToken ct)
    {
        if (await db.Absences.IgnoreQueryFilters().AnyAsync(a => a.AgentId == DemoIdentity.AgentId, ct))
        {
            return 0;
        }

        (int FromOffset, int Days, AbsenceCategory Category, string Reason)[] specs =
        [
            (-40, 9, AbsenceCategory.Vacation, "Urlaub, in dringenden Fällen über die Leitstelle erreichbar."),
            (-16, 3, AbsenceCategory.Sick, "Krankgemeldet."),
            (5, 7, AbsenceCategory.RpBreak, "RP-Pause, danach wieder im regulären Dienst."),
        ];

        var added = 0;
        foreach (var (fromOffset, days, category, reason) in specs)
        {
            var from = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(fromOffset));
            db.Absences.Add(new Absence
            {
                AgentId = DemoIdentity.AgentId,
                FromDate = from,
                ToDate = from.AddDays(days - 1),
                Days = days,
                Category = category,
                Reason = reason,
                AcknowledgedAt = fromOffset < 0 ? DateTime.UtcNow.AddDays(fromOffset - 1) : null,
                AcknowledgedById = fromOffset < 0 ? DemoIdentity.AgentId : null,
                AcknowledgedByName = fromOffset < 0 ? DemoIdentity.Codename : null,
            });
            added++;
        }
        return added;
    }

    /// <summary>Milestone badges; the sweep worker would award them anyway, this makes the profile look lived-in from the first minute.</summary>
    private static async Task<int> SeedBadgesAsync(AppDbContext db, CancellationToken ct)
    {
        var existing = (await db.AgentBadges
                .Where(b => b.AgentId == DemoIdentity.AgentId)
                .Select(b => b.BadgeKey).ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);

        (string Key, string Note, int DaysAgo)[] specs =
        [
            ("erste-akte", "Erste Akte angelegt.", 180),
            ("aktenfuchs", "25 Akten angelegt.", 120),
            ("netzwerker", "25 Verknüpfungen erstellt.", 74),
            ("analyst", "10 Einstufungen vorgenommen.", 51),
            ("beobachter", "20 Observationen dokumentiert.", 33),
        ];

        var added = 0;
        foreach (var (key, note, daysAgo) in specs)
        {
            if (!existing.Add(key))
            {
                continue;
            }
            db.AgentBadges.Add(new AgentBadge
            {
                AgentId = DemoIdentity.AgentId,
                BadgeKey = key,
                AwardedAt = DateTime.UtcNow.AddDays(-daysAgo),
                Note = note,
            });
            added++;
        }
        return added;
    }

    /// <summary>One decoration from the starter catalog, so the personnel file shows a certificate to print.</summary>
    private static async Task<int> SeedDecorationsAsync(AppDbContext db, CancellationToken ct)
    {
        if (await db.DecorationAwards.AnyAsync(a => a.AgentId == DemoIdentity.AgentId, ct))
        {
            return 0;
        }
        var decoration = await db.Decorations.Where(d => d.IsActive).OrderBy(d => d.Order).FirstOrDefaultAsync(ct);
        if (decoration is null)
        {
            return 0;
        }
        db.DecorationAwards.Add(new DecorationAward
        {
            AgentId = DemoIdentity.AgentId,
            DecorationId = decoration.Id,
            AwardedOn = DateTime.Now.Date.AddDays(-12),
            Citation = decoration.DefaultCitation ?? "In Anerkennung besonderer Verdienste.",
            RecipientRank = Rank.Director,
            AwardedByName = "Behördenleitung",
        });
        return 1;
    }

    /// <summary>A small made-up regulation: two sections, four paragraphs, one changed paragraph still open for the demo agent, one for the HRT only.</summary>
    /// <remarks>Never the real regulation: this repository is public, the real text lives only in the database.</remarks>
    private static async Task<int> SeedRegulationAsync(AppDbContext db, CancellationToken ct)
    {
        if (await db.RegulationSections.IgnoreQueryFilters().AnyAsync(ct))
        {
            return 0;
        }

        var today = MeetingTime.Day(DateTime.UtcNow);
        var now = DateTime.UtcNow;
        var added = 0;

        RegulationSection Section(string title, int order)
        {
            var s = new RegulationSection { Title = title, SortOrder = order };
            db.RegulationSections.Add(s);
            added++;
            return s;
        }

        RegulationParagraph Paragraph(RegulationSection section, int order, string heading, RegulationAudience audience,
            params (int ValidDaysAgo, int PublishedDaysAgo, string Note, string Html)[] versions)
        {
            var p = new RegulationParagraph
            {
                SectionId = section.Id,
                Heading = heading,
                SortOrder = order,
                Audience = audience,
                CurrentVersion = versions.Length,
                AcknowledgeFromVersion = versions.Length,
            };
            db.RegulationParagraphs.Add(p);
            added++;
            for (var i = 0; i < versions.Length; i++)
            {
                var v = versions[i];
                db.RegulationVersions.Add(new RegulationParagraphVersion
                {
                    ParagraphId = p.Id,
                    Version = i + 1,
                    Heading = heading,
                    Audience = audience,
                    ContentHtml = v.Html,
                    ValidFrom = today.AddDays(-v.ValidDaysAgo),
                    ChangeNote = v.Note,
                    RequiresAcknowledgment = true,
                    PublishedById = DemoIdentity.AgentId,
                    PublishedByName = DemoIdentity.Codename,
                    PublishedAt = now.AddDays(-v.PublishedDaysAgo),
                });
                added++;
            }
            return p;
        }

        void Acknowledged(RegulationParagraph p, int version, int daysAgo)
        {
            db.RegulationAcknowledgments.Add(new RegulationAcknowledgment
            {
                ParagraphId = p.Id,
                Version = version,
                AgentId = DemoIdentity.AgentId,
                AcknowledgedAt = now.AddDays(-daysAgo),
            });
            added++;
        }

        var conduct = Section("Handlungsvorschriften", 10);
        var radio = Paragraph(conduct, 10, "Funkdisziplin", RegulationAudience.Bureau,
            (30, 31, "Erstfassung",
                "<p>Der Funk ist kurz und sachlich. Lagemeldungen gehen allen anderen Meldungen vor.</p>"
                + "<p>Namen von Personen, Adressen und Kennzeichen gehören nicht in den offenen Funk.</p>"),
            (2, 3, "Rufnamen ergänzt",
                "<p>Der Funk ist kurz und sachlich. Lagemeldungen gehen allen anderen Meldungen vor.</p>"
                + "<p>Jede Einheit meldet sich mit ihrem Rufnamen. Die Einsatzleitung vergibt die Rufnamen vor dem Einsatz.</p>"
                + "<p>Namen von Personen, Adressen und Kennzeichen gehören nicht in den offenen Funk.</p>"));
        // only the first version, so the new one reads as open
        Acknowledged(radio, 1, 29);
        var manner = Paragraph(conduct, 20, "Auftreten im Dienst", RegulationAudience.Bureau,
            (30, 31, "Erstfassung", "<p>Agenten treten im Dienst sachlich, höflich und bestimmt auf.</p>"));
        Acknowledged(manner, 1, 29);

        var equipment = Section("Dienstausrüstung", 20);
        Paragraph(equipment, 10, "Kleiderordnung", RegulationAudience.Bureau,
            (30, 31, "Erstfassung",
                "<p>Im Dienst ist die Kleidung gepflegt und zweckmäßig.</p>"
                + "<table><tbody><tr><td><p><strong>Anlass</strong></p></td><td><p><strong>Kleidung</strong></p></td></tr>"
                + "<tr><td><p>Innendienst</p></td><td><p>Geschäftskleidung</p></td></tr>"
                + "<tr><td><p>Einsatz</p></td><td><p>Weste mit Kennzeichnung</p></td></tr></tbody></table>"));
        Paragraph(equipment, 20, "Kleiderordnung des Hostage Rescue Team", RegulationAudience.Hrt,
            (10, 11, "Erstfassung", "<p>Im Einsatz trägt das HRT die taktische Ausrüstung, in der Bereitschaft zweckmäßige Kleidung.</p>"));

        return added;
    }
}
