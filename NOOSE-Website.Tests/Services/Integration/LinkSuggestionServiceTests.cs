using System.Security.Claims;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Integration tests for <see cref="LinkSuggestionService"/> against in-memory SQLite.</summary>
public sealed class LinkSuggestionServiceTests
{
    private static LinkSuggestionService NewService(SqliteTestContext ctx)
        => new(ctx.Factory);

    // Director => leadership => sees classified candidates.
    private static ClaimsPrincipal Leader()
        => ClaimsPrincipalBuilder.Agent("viewer").WithRank(Rank.Director).Build();

    // Trainee: not leadership => classified candidates hidden.
    private static ClaimsPrincipal NonLeader()
        => ClaimsPrincipalBuilder.Agent("viewer").WithRank(Rank.Trainee).Build();

    // ---- entity-type gate --------------------------------------------------

    [Fact]
    public async Task GetSuggestionsAsync_ReturnsEmpty_ForNonPersonEntityType()
    {
        using var ctx = new SqliteTestContext();
        var svc = NewService(ctx);

        var result = await svc.GetSuggestionsAsync("Faction", "f1", Leader());

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetSuggestionsAsync_ReturnsEmpty_WhenNoSignalsMatch()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Max Mueller"));
            db.People.Add(Seed.Person("p2", "Anna Schmidt"));
            db.SaveChanges();
        }
        var svc = NewService(ctx);

        var result = await svc.GetSuggestionsAsync("Person", "p1", Leader());

        Assert.Empty(result);
    }

    // ---- signal 1: same phone number ---------------------------------------

    [Fact]
    public async Task GetSuggestionsAsync_SuggestsPersonWithSamePhone_IgnoringFormatting()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Max Mueller"));
            db.People.Add(Seed.Person("p2", "Anna Schmidt"));
            db.PersonPhones.Add(new PersonPhone { PersonId = "p1", Number = "0176 / 555-1234" });
            db.PersonPhones.Add(new PersonPhone { PersonId = "p2", Number = "01765551234" });
            db.SaveChanges();
        }
        var svc = NewService(ctx);

        var result = await svc.GetSuggestionsAsync("Person", "p1", Leader());

        var s = Assert.Single(result);
        Assert.Equal("p2", s.TargetId);
        Assert.Equal("Anna Schmidt", s.Designation);
        Assert.Equal("/personen/p2", s.Href);
        Assert.Equal(1, s.Strength);
        Assert.Contains("gleiche Telefonnummer", s.Reason);
    }

    // ---- signal 2: same faction --------------------------------------------

    [Fact]
    public async Task GetSuggestionsAsync_SuggestsFellowFactionMember()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Max Mueller"));
            db.People.Add(Seed.Person("p2", "Anna Schmidt"));
            db.Factions.Add(Seed.Faction("f1", "Ballas"));
            db.FactionMembers.Add(new FactionMember { FactionId = "f1", PersonId = "p1" });
            db.FactionMembers.Add(new FactionMember { FactionId = "f1", PersonId = "p2" });
            db.SaveChanges();
        }
        var svc = NewService(ctx);

        var result = await svc.GetSuggestionsAsync("Person", "p1", Leader());

        var s = Assert.Single(result);
        Assert.Equal("p2", s.TargetId);
        Assert.Equal("gleiche Fraktion: Ballas", s.Reason);
        Assert.Equal(1, s.Strength);
    }

    // ---- signal 3: same person group ---------------------------------------

    [Fact]
    public async Task GetSuggestionsAsync_SuggestsFellowGroupMember()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Max Mueller"));
            db.People.Add(Seed.Person("p2", "Anna Schmidt"));
            db.PersonGroups.Add(new PersonGroup { Id = "g1", Name = "Kartell", CaseNumber = "FIB-G-2026-0001" });
            db.PersonGroupMembers.Add(new PersonGroupMember { PersonGroupId = "g1", PersonId = "p1" });
            db.PersonGroupMembers.Add(new PersonGroupMember { PersonGroupId = "g1", PersonId = "p2" });
            db.SaveChanges();
        }
        var svc = NewService(ctx);

        var result = await svc.GetSuggestionsAsync("Person", "p1", Leader());

        var s = Assert.Single(result);
        Assert.Equal("p2", s.TargetId);
        Assert.Equal("gleiche Gruppe: Kartell", s.Reason);
    }

    // ---- signal 4: shared tag ----------------------------------------------

    [Fact]
    public async Task GetSuggestionsAsync_SuggestsPersonSharingTag()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Max Mueller"));
            db.People.Add(Seed.Person("p2", "Anna Schmidt"));
            db.Tags.Add(new Tag { Id = "t1", Name = "Waffenhandel" });
            db.TagMappings.Add(new TagMapping { TagId = "t1", EntityType = "Person", EntityId = "p1" });
            db.TagMappings.Add(new TagMapping { TagId = "t1", EntityType = "Person", EntityId = "p2" });
            db.SaveChanges();
        }
        var svc = NewService(ctx);

        var result = await svc.GetSuggestionsAsync("Person", "p1", Leader());

        var s = Assert.Single(result);
        Assert.Equal("p2", s.TargetId);
        Assert.Equal("gemeinsamer Tag: Waffenhandel", s.Reason);
    }

    // ---- signal 5: shared link (common neighbour in the link graph) --------

    [Fact]
    public async Task GetSuggestionsAsync_SuggestsPersonSharingLinkNeighbour()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Max Mueller"));
            db.People.Add(Seed.Person("p2", "Anna Schmidt"));
            db.Factions.Add(Seed.Faction("fX", "Vagos"));
            // both persons link to the same faction node -> common neighbour.
            db.Links.Add(new Link { SourceType = "Person", SourceId = "p1", TargetType = "Faction", TargetId = "fX" });
            db.Links.Add(new Link { SourceType = "Person", SourceId = "p2", TargetType = "Faction", TargetId = "fX" });
            db.SaveChanges();
        }
        var svc = NewService(ctx);

        var result = await svc.GetSuggestionsAsync("Person", "p1", Leader());

        var s = Assert.Single(result);
        Assert.Equal("p2", s.TargetId);
        Assert.Equal("gemeinsame Verknüpfung", s.Reason);
    }

    // ---- signal 6: same surname / alias ------------------------------------

    [Fact]
    public async Task GetSuggestionsAsync_SuggestsPersonWithSameSurname()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Max Mustermann"));
            db.People.Add(Seed.Person("p2", "Anna Mustermann"));
            db.SaveChanges();
        }
        var svc = NewService(ctx);

        var result = await svc.GetSuggestionsAsync("Person", "p1", Leader());

        var s = Assert.Single(result);
        Assert.Equal("p2", s.TargetId);
        Assert.Equal("gleicher Nachname: Mustermann", s.Reason);
    }

    [Fact]
    public async Task GetSuggestionsAsync_SuggestsPersonWithSharedAlias()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Max Mueller"));
            db.People.Add(Seed.Person("p2", "Anna Schmidt"));
            db.PersonAliases.Add(new PersonAlias { PersonId = "p1", AliasName = "Ghost" });
            db.PersonAliases.Add(new PersonAlias { PersonId = "p2", AliasName = "Ghost" });
            db.SaveChanges();
        }
        var svc = NewService(ctx);

        var result = await svc.GetSuggestionsAsync("Person", "p1", Leader());

        var s = Assert.Single(result);
        Assert.Equal("p2", s.TargetId);
        Assert.Equal("gemeinsamer Alias: Ghost", s.Reason);
    }

    // ---- exclusions --------------------------------------------------------

    [Fact]
    public async Task GetSuggestionsAsync_ExcludesAlreadyLinkedPerson()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Max Mueller"));
            db.People.Add(Seed.Person("p2", "Anna Schmidt"));
            db.Factions.Add(Seed.Faction("f1", "Ballas"));
            // would be a candidate via shared faction ...
            db.FactionMembers.Add(new FactionMember { FactionId = "f1", PersonId = "p1" });
            db.FactionMembers.Add(new FactionMember { FactionId = "f1", PersonId = "p2" });
            // ... but is already directly linked person-to-person.
            db.Links.Add(new Link { SourceType = "Person", SourceId = "p1", TargetType = "Person", TargetId = "p2" });
            db.SaveChanges();
        }
        var svc = NewService(ctx);

        var result = await svc.GetSuggestionsAsync("Person", "p1", Leader());

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetSuggestionsAsync_ExcludesExistingPersonRelation()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Max Mueller"));
            db.People.Add(Seed.Person("p2", "Anna Schmidt"));
            db.Factions.Add(Seed.Faction("f1", "Ballas"));
            db.FactionMembers.Add(new FactionMember { FactionId = "f1", PersonId = "p1" });
            db.FactionMembers.Add(new FactionMember { FactionId = "f1", PersonId = "p2" });
            db.PersonRelations.Add(new PersonRelation { PersonAId = "p1", PersonBId = "p2", Type = RelationType.Family });
            db.SaveChanges();
        }
        var svc = NewService(ctx);

        var result = await svc.GetSuggestionsAsync("Person", "p1", Leader());

        Assert.Empty(result);
    }

    // ---- classified visibility ---------------------------------------------

    [Fact]
    public async Task GetSuggestionsAsync_HidesClassifiedCandidate_FromNonLeadership()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Max Mueller"));
            db.People.Add(Seed.Person("p2", "Anna Schmidt", p => p.IsClassified = true));
            db.Factions.Add(Seed.Faction("f1", "Ballas"));
            db.FactionMembers.Add(new FactionMember { FactionId = "f1", PersonId = "p1" });
            db.FactionMembers.Add(new FactionMember { FactionId = "f1", PersonId = "p2" });
            db.SaveChanges();
        }
        var svc = NewService(ctx);

        var result = await svc.GetSuggestionsAsync("Person", "p1", NonLeader());

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetSuggestionsAsync_ShowsClassifiedCandidate_ToLeadership()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Max Mueller"));
            db.People.Add(Seed.Person("p2", "Anna Schmidt", p => p.IsClassified = true));
            db.Factions.Add(Seed.Faction("f1", "Ballas"));
            db.FactionMembers.Add(new FactionMember { FactionId = "f1", PersonId = "p1" });
            db.FactionMembers.Add(new FactionMember { FactionId = "f1", PersonId = "p2" });
            db.SaveChanges();
        }
        var svc = NewService(ctx);

        var result = await svc.GetSuggestionsAsync("Person", "p1", Leader());

        var s = Assert.Single(result);
        Assert.Equal("p2", s.TargetId);
    }

    // ---- ranking & cap -----------------------------------------------------

    [Fact]
    public async Task GetSuggestionsAsync_RanksByStrength_MostSignalsFirst()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Max Mueller"));
            db.People.Add(Seed.Person("p2", "Anna Schmidt")); // faction + phone => strength 2
            db.People.Add(Seed.Person("p3", "Ben Krause"));    // faction only => strength 1
            db.Factions.Add(Seed.Faction("f1", "Ballas"));
            db.FactionMembers.Add(new FactionMember { FactionId = "f1", PersonId = "p1" });
            db.FactionMembers.Add(new FactionMember { FactionId = "f1", PersonId = "p2" });
            db.FactionMembers.Add(new FactionMember { FactionId = "f1", PersonId = "p3" });
            db.PersonPhones.Add(new PersonPhone { PersonId = "p1", Number = "111" });
            db.PersonPhones.Add(new PersonPhone { PersonId = "p2", Number = "111" });
            db.SaveChanges();
        }
        var svc = NewService(ctx);

        var result = await svc.GetSuggestionsAsync("Person", "p1", Leader());

        Assert.Equal(2, result.Count);
        Assert.Equal("p2", result[0].TargetId);
        Assert.Equal(2, result[0].Strength);
        Assert.Equal("p3", result[1].TargetId);
        Assert.Equal(1, result[1].Strength);
    }

    [Fact]
    public async Task GetSuggestionsAsync_CapsResultsAtTwelve()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Ziel Person"));
            db.Factions.Add(Seed.Faction("f1", "Ballas"));
            db.FactionMembers.Add(new FactionMember { FactionId = "f1", PersonId = "p1" });
            // 13 fellow members, each with a distinct surname (one shared-faction signal each).
            for (var i = 1; i <= 13; i++)
            {
                var id = $"cand{i}";
                db.People.Add(Seed.Person(id, $"Kandidat Nachname{i:00}"));
                db.FactionMembers.Add(new FactionMember { FactionId = "f1", PersonId = id });
            }
            db.SaveChanges();
        }
        var svc = NewService(ctx);

        var result = await svc.GetSuggestionsAsync("Person", "p1", Leader());

        Assert.Equal(12, result.Count);
    }

    private static void SeedNoise(SqliteTestContext ctx, int count)
    {
        using var db = ctx.NewContext();
        db.Factions.Add(Seed.Faction("fNoise", "Rauschen"));
        for (var i = 1; i <= count; i++)
        {
            var id = $"noise{i}";
            db.People.Add(Seed.Person(id, $"Rest Zeta{i}"));
            db.Links.Add(new Link { SourceType = "Person", SourceId = id, TargetType = "Faction", TargetId = "fNoise" });
            db.PersonAliases.Add(new PersonAlias { PersonId = id, AliasName = $"Beiname{i}" });
            db.PersonPhones.Add(new PersonPhone { PersonId = id, Number = $"9{i:0000}" });
        }
        db.SaveChanges();
    }

    private static (LinkSuggestionService svc, QueryCounter counter) CountedService(SqliteTestContext ctx)
    {
        var counter = new QueryCounter();
        return (new LinkSuggestionService(counter.FactoryFor(ctx)), counter);
    }

    [Fact]
    public async Task Shared_neighbour_loads_only_the_neighbourhood()
    {
        using var ctx = new SqliteTestContext();
        SeedNoise(ctx, 2000);
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Max Mueller"));
            db.People.Add(Seed.Person("p2", "Anna Schmidt"));
            db.People.Add(Seed.Person("p3", "Ben Krause"));
            db.People.Add(Seed.Person("p4", "Cem Yilmaz"));
            db.People.Add(Seed.Person("p5", "Dora Weiss"));
            db.Factions.Add(Seed.Faction("fX", "Vagos"));
            db.Links.Add(new Link { SourceType = "Person", SourceId = "p1", TargetType = "Faction", TargetId = "fX" });
            db.Links.Add(new Link { SourceType = "Person", SourceId = "p2", TargetType = "Faction", TargetId = "fX" });
            db.Links.Add(new Link { SourceType = "Person", SourceId = "p3", TargetType = "Faction", TargetId = "fX" });
            db.Links.Add(new Link { SourceType = "Person", SourceId = "p4", TargetType = "Faction", TargetId = "fX" });
            db.Links.Add(new Link { SourceType = "Person", SourceId = "p1", TargetType = "Person", TargetId = "p3" });
            db.PersonRelations.Add(new PersonRelation { PersonAId = "p4", PersonBId = "p1", Type = RelationType.Family });
            db.Links.Add(new Link { SourceType = "Person", SourceId = "p5", TargetType = "Person", TargetId = "p1" });
            db.Links.Add(new Link { SourceType = "Person", SourceId = "p5", TargetType = "Faction", TargetId = "fX" });
            db.SaveChanges();
        }
        var (svc, counter) = CountedService(ctx);

        var result = await svc.GetSuggestionsAsync("Person", "p1", Leader());

        var s = Assert.Single(result);
        Assert.Equal("p2", s.TargetId);
        Assert.Equal("gemeinsame Verknüpfung", s.Reason);
        Assert.True(counter.RowsRead < 100, $"{counter.RowsRead} rows");
    }

    [Fact]
    public async Task Name_prefilter_keeps_punctuated_names()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Anna OBrien"));
            db.People.Add(Seed.Person("p2", "Tom O'Brien"));
            db.SaveChanges();
        }

        var result = await NewService(ctx).GetSuggestionsAsync("Person", "p1", Leader());

        var s = Assert.Single(result);
        Assert.Equal("p2", s.TargetId);
        Assert.Equal("gleicher Nachname: OBrien", s.Reason);
    }

    [Fact]
    public async Task Name_prefilter_keeps_other_case_umlauts()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Anna Müller"));
            db.People.Add(Seed.Person("p2", "Tom MÜLLER"));
            db.SaveChanges();
        }

        var result = await NewService(ctx).GetSuggestionsAsync("Person", "p1", Leader());

        Assert.Equal("p2", Assert.Single(result).TargetId);
    }

    [Fact]
    public async Task Names_and_aliases_not_loaded_wholesale()
    {
        using var ctx = new SqliteTestContext();
        SeedNoise(ctx, 2000);
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Max Mueller"));
            db.People.Add(Seed.Person("p2", "Anna Schmidt"));
            db.People.Add(Seed.Person("p3", "Eva Mueller", p => p.IsArchived = true));
            db.PersonAliases.Add(new PersonAlias { PersonId = "p1", AliasName = "Ghost" });
            db.PersonAliases.Add(new PersonAlias { PersonId = "p2", AliasName = "Ghost" });
            db.SaveChanges();
        }
        var (svc, counter) = CountedService(ctx);

        var result = await svc.GetSuggestionsAsync("Person", "p1", Leader());

        var s = Assert.Single(result);
        Assert.Equal("p2", s.TargetId);
        Assert.Equal("gemeinsamer Alias: Ghost", s.Reason);
        Assert.True(counter.RowsRead < 100, $"{counter.RowsRead} rows");
    }

    [Fact]
    public async Task Phone_prefilter_keeps_formatted_numbers()
    {
        using var ctx = new SqliteTestContext();
        SeedNoise(ctx, 200);
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Max Mueller"));
            db.People.Add(Seed.Person("p2", "Anna Schmidt"));
            db.People.Add(Seed.Person("p3", "Ben Krause"));
            db.PersonPhones.Add(new PersonPhone { PersonId = "p1", Number = "+49 151-234" });
            db.PersonPhones.Add(new PersonPhone { PersonId = "p2", Number = "49 151 234" });
            db.PersonPhones.Add(new PersonPhone { PersonId = "p3", Number = "0049151234" });
            db.SaveChanges();
        }
        var (svc, counter) = CountedService(ctx);

        var result = await svc.GetSuggestionsAsync("Person", "p1", Leader());

        var s = Assert.Single(result);
        Assert.Equal("p2", s.TargetId);
        Assert.Equal("gleiche Telefonnummer (49 151 234)", s.Reason);
        Assert.True(counter.RowsRead < 100, $"{counter.RowsRead} rows");
    }

    [Fact]
    public void LinkSuggestion_non_ascii_pattern_keeps_letters_on_mariadb()
    {
        // utf8mb4_general_ci compares case- and accent-insensitively, so the literal letter is a superset
        Assert.Equal("%\u043f%\u0440%\u0438%", LinkSuggestionService.SubsequencePattern("\u043f\u0440\u0438", literalNonAscii: true));
        Assert.Equal("%\\%%\\_%a%", LinkSuggestionService.SubsequencePattern("%_a", literalNonAscii: true));
        // SQLite folds only ASCII case, so a non-ASCII letter stays a wildcard there
        Assert.Equal("%_%_%", LinkSuggestionService.SubsequencePattern("\u043f\u0440"));
    }

    [Fact]
    public async Task Multi_reason_candidate_keeps_reason_order()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Max Mueller"));
            db.People.Add(Seed.Person("p2", "Anna Mueller"));
            db.PersonPhones.Add(new PersonPhone { PersonId = "p1", Number = "555 12" });
            db.PersonPhones.Add(new PersonPhone { PersonId = "p2", Number = "55512" });
            db.PersonAliases.Add(new PersonAlias { PersonId = "p1", AliasName = "Ghost" });
            db.PersonAliases.Add(new PersonAlias { PersonId = "p2", AliasName = "Ghost" });
            db.SaveChanges();
        }

        var result = await NewService(ctx).GetSuggestionsAsync("Person", "p1", Leader());

        var s = Assert.Single(result);
        Assert.Equal(3, s.Strength);
        Assert.Equal("gleiche Telefonnummer (55512) \u00b7 gleicher Nachname: Mueller \u00b7 gemeinsamer Alias: Ghost", s.Reason);
    }

    [Fact]
    public async Task Shared_neighbour_hop_chunks_large_neighbourhoods()
    {
        async Task<(int Commands, string[] Targets)> RunAsync(int neighbours)
        {
            using var ctx = new SqliteTestContext();
            using (var db = ctx.NewContext())
            {
                db.People.Add(Seed.Person("p1", "Max Mueller"));
                for (var i = 1; i <= neighbours; i++)
                {
                    db.Factions.Add(Seed.Faction($"f{i}", $"Fraktion {i}"));
                    db.Links.Add(new Link { SourceType = "Person", SourceId = "p1", TargetType = "Faction", TargetId = $"f{i}" });
                }
                // one person in the first, the last and a middle chunk
                foreach (var (person, faction) in new[] { ("q1", 1), ("q2", neighbours / 2), ("q3", neighbours) })
                {
                    db.People.Add(Seed.Person(person, $"Zora {person}"));
                    db.Links.Add(new Link { SourceType = "Person", SourceId = person, TargetType = "Faction", TargetId = $"f{faction}" });
                }
                db.SaveChanges();
            }
            var (svc, counter) = CountedService(ctx);
            var result = await svc.GetSuggestionsAsync("Person", "p1", Leader());
            return (counter.Commands, result.Select(r => r.TargetId).Order().ToArray());
        }

        var small = await RunAsync(400);
        var large = await RunAsync(1200);

        Assert.Equal(["q1", "q2", "q3"], small.Targets);
        Assert.Equal(["q1", "q2", "q3"], large.Targets);
        // each 500 neighbours of a type cost one outgoing and one incoming statement: 1 chunk vs 3
        Assert.Equal(2 * (3 - 1), large.Commands - small.Commands);
    }
}
