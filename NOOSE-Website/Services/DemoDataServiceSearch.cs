using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Llm;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Saved searches and FIBI conversations of the demo visitor, who may store neither.</summary>
public partial class DemoDataService
{
    private static async Task<int> SeedSearchesAsync(AppDbContext db, Dictionary<string, Faction> factions, CancellationToken ct)
    {
        if (await db.SavedSearch.AnyAsync(s => s.AgentId == DemoIdentity.AgentId, ct))
        {
            return 0;
        }
        var fresh = factions.GetValueOrDefault("Los Santos Vagos");
        (string Name, SearchCriteria Asks, bool Watched)[] searches =
        [
            ("Alles zu den Vagos", new SearchCriteria { Text = "Vagos" }, true),
            ("Lager im Hafen", new SearchCriteria { Text = "Hafen", MaxMode = true }, false),
            ("Personen mit Decknamen Ghost", new SearchCriteria { Text = "Ghost", Facet = nameof(Person), Fuzzy = true }, false),
        ];
        db.SavedSearch.AddRange(searches.Select(s => new SavedSearch
        {
            AgentId = DemoIdentity.AgentId,
            Name = s.Name,
            SearchParameterJson = JsonSerializer.Serialize(s.Asks),
            IsWatched = s.Watched,
            LastCheckedAt = s.Watched ? DateTime.UtcNow.AddMinutes(-25) : null,
            UnseenHitsJson = s.Watched && fresh is not null ? SavedSearchRules.WriteKeys([$"{nameof(Faction)}:{fresh.Id}"]) : null,
        }));
        return searches.Length;
    }

    private static async Task<int> SeedConversationsAsync(AppDbContext db, Dictionary<string, Person> people, Dictionary<string, Faction> factions, CancellationToken ct)
    {
        if (await db.NooseiConversations.AnyAsync(c => c.AgentId == DemoIdentity.AgentId, ct))
        {
            return 0;
        }
        var open = people.Values.Where(p => p.SecrecyLevel == DocumentClassification.None).OrderByDescending(p => p.ThreatScore ?? 0).ThenBy(p => p.Name).Take(3)
            .Select(p => new NooseiSource(nameof(Person), p.Id, p.Name)).ToList();
        var groups = factions.Values.Where(f => f.SecrecyLevel == DocumentClassification.None).OrderBy(f => f.Name).Take(4)
            .Select(f => new NooseiSource(nameof(Faction), f.Id, f.Name)).ToList();
        if (open.Count == 0 || groups.Count == 0)
        {
            return 0;
        }

        var subject = open[0];
        var now = DateTime.UtcNow;
        var added = 0;

        // sources, steps and a follow-up
        Talk($"Wer steht im Umfeld von {subject.Name}?", now.AddMinutes(-40),
            Turn($"Wer steht im Umfeld von {subject.Name}?",
                $"In der Akte von **{subject.Name}** sind mehrere Kontakte belegt. Am häufigsten taucht **{groups[0].Name}** auf.\n\n"
                + "- Die Zugehörigkeit steht in der Akte.\n- Zwei Beobachtungen nennen denselben Treffpunkt.\n\nOffen ist, wer die Treffen einberuft.",
                [subject, .. groups, .. open.Skip(1)], ["suche_akten", "lies_akte", "lies_akte", "zeige_verbindungen"], 1240));

        // one proposal of each state
        Talk("Wiedervorlagen für die Woche", now.AddDays(-1),
            Turn($"Leg mir zu {subject.Name} eine Wiedervorlage und ein Stichwort an und gib die Akte zur Beobachtung.",
                "Ich habe drei Vorschläge vorbereitet. Prüf die Angaben und übernimm, was stimmt.",
                [subject], ["lies_akte", "vorschlag_wiedervorlage", "vorschlag_stichwort", "vorschlag_beobachten"], 860,
                message => message.ProposalsJson = NooseiProposalJson.Serialize(
                [
                    new("demo-v1", NooseiProposalKind.Followup, "Wiedervorlage anlegen",
                        [new("Akte", subject.Name), new("Fällig", now.AddDays(7).ToLocalTime().ToString("dd.MM.yyyy")), new("Notiz", "Nachfragen, ob der Wagen verkauft wurde.")],
                        new NooseiProposalArgs { EntityType = subject.Type, EntityId = subject.Id }),
                    new("demo-v2", NooseiProposalKind.Tag, "Stichwort vergeben", [new("Akte", subject.Name), new("Stichwort", "Hafen")],
                        new NooseiProposalArgs { EntityType = subject.Type, EntityId = subject.Id })
                    {
                        State = NooseiProposalState.Dismissed, DecidedAt = now.AddDays(-1),
                    },
                    new("demo-v3", NooseiProposalKind.Watch, "Akte beobachten", [new("Akte", subject.Name)],
                        new NooseiProposalArgs { EntityType = subject.Type, EntityId = subject.Id })
                    {
                        State = NooseiProposalState.Executed, DecidedAt = now.AddDays(-1), ResultHref = $"/personen/{subject.Id}",
                    },
                ])));

        // what the reader has to know about an answer
        Talk("Was weiß man über das Lagerhaus?", now.AddDays(-3),
            Turn("Was weiß man über das Lagerhaus am Hafen?",
                "Zu dem Lagerhaus gibt es nur wenige Einträge. Genannt wird es im Vorgang FIB-V-2026-9999.",
                [groups[0]], ["suche_akten", "suche_akten"], 410, message =>
                {
                    message.Truncated = true;
                    message.UnsupportedCitations = "Nicht belegt: FIB-V-2026-9999, dieses Aktenzeichen stammt aus keinem Werkzeug-Ergebnis dieser Unterhaltung.";
                }));

        SeedRequests();
        return added;

        // question, tool rows and answer
        List<NooseiMessage> Turn(string question, string answer, IReadOnlyList<NooseiSource> sources, string[] tools, long tokens, Action<NooseiMessage>? more = null)
        {
            var last = new NooseiMessage
            {
                Role = "assistant", Content = answer, QuotaTokens = tokens, SourcesJson = new NooseiSources(sources, [], true).ToJson(),
            };
            more?.Invoke(last);
            return
            [
                new NooseiMessage { Role = "user", Content = question },
                .. tools.Select((tool, i) => new NooseiMessage { Role = "tool", ToolName = tool, ToolCallId = $"call_{i}", Content = "Demo" }),
                last,
            ];
        }

        void Talk(string title, DateTime at, List<NooseiMessage> messages)
        {
            var conversation = new NooseiConversation
            {
                AgentId = DemoIdentity.AgentId, Title = title, LastMessageAt = at, MessageCount = messages.Count, Mode = NooseiChatMode.Agency,
            };
            db.NooseiConversations.Add(conversation);
            for (var i = 0; i < messages.Count; i++)
            {
                (messages[i].ConversationId, messages[i].Sequence, messages[i].CreatedAt) = (conversation.Id, i + 1, at);
            }
            db.NooseiMessages.AddRange(messages);
            added += messages.Count + 1;
        }

        // six weeks of use for the quota page
        void SeedRequests()
        {
            var weeks = new Dictionary<(int Year, int Week), long>();
            LlmFeature[] features = [LlmFeature.Chat, LlmFeature.Proofread, LlmFeature.Chat, LlmFeature.Brief, LlmFeature.Compose];
            for (var i = 0; i < 24; i++)
            {
                var at = now.AddHours(-3 - i * i * 1.8);
                var (year, week) = IsoWeekPeriod.From(at.ToLocalTime());
                var tokens = 280L + i * 137 % 900;
                weeks[(year, week)] = weeks.GetValueOrDefault((year, week)) + tokens;
                db.LlmRequests.Add(new LlmRequestLog
                {
                    AgentId = DemoIdentity.AgentId, CreatedAt = at, BudgetYear = year, BudgetWeek = week, Feature = features[i % features.Length],
                    QuotaTokens = tokens, DurationMs = 4200 + i * 310, Success = i != 4,
                    ErrorMessage = i == 4 ? "FIBI hat nicht rechtzeitig geantwortet." : null,
                });
                added++;
            }
            // the running week stays open
            foreach (var ((year, week), consumed) in weeks.Where(w => w.Key != IsoWeekPeriod.Current()))
            {
                db.LlmQuotaPeriods.Add(new LlmQuotaPeriod
                {
                    AgentId = DemoIdentity.AgentId, Year = year, Week = week, BaseWeekly = 10_000, Consumed = consumed, ClosedAt = IsoWeekPeriod.Reset(year, week).ToUniversalTime(),
                });
                added++;
            }
        }
    }
}
