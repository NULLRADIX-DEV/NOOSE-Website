using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Graph;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="ILinkSuggestionService" />
public class LinkSuggestionService(IDbContextFactory<AppDbContext> dbFactory) : ILinkSuggestionService
{
    private const int MaxSuggestions = 12;

    // bounds IN list
    private const int HopChunk = 500;

    private const string SqliteProvider = "Microsoft.EntityFrameworkCore.Sqlite";

    public async Task<List<LinkSuggestion>> GetSuggestionsAsync(string entityType, string entityId, ClaimsPrincipal viewer, CancellationToken cancellationToken = default)
    {
        // only person records yield suggestions; the signals are person-centric
        if (entityType != nameof(Person))
        {
            return new();
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var scope = ViewerScope.From(viewer);
        if (!await RecordVisibility.IsVisibleAsync(db, nameof(Person), entityId, scope.Clearance, cancellationToken))
        {
            return new();
        }
        // collation superset
        var literalNonAscii = db.Database.ProviderName != SqliteProvider;

        // candidate person -> set of matching reasons
        var candidates = new Dictionary<string, HashSet<string>>();
        void Add(string personId, string reason)
        {
            if (string.IsNullOrEmpty(personId) || personId == entityId)
            {
                return;
            }
            if (!candidates.TryGetValue(personId, out var reasons))
            {
                reasons = new();
                candidates[personId] = reasons;
            }
            reasons.Add(reason);
        }

        // ---- signal 1: same phone number (digits only) ----
        var ownNumbers = await db.PersonPhones.Where(t => t.PersonId == entityId)
            .Select(t => t.Number).ToListAsync(cancellationToken);
        var ownNumbersNorm = ownNumbers.Select(Normalize).Where(n => n.Length > 0).ToHashSet();
        if (ownNumbersNorm.Count > 0)
        {
            foreach (var digits in ownNumbersNorm)
            {
                var pattern = SubsequencePattern(digits, literalNonAscii);
                var other = await db.PersonPhones
                    .Where(t => t.PersonId != entityId && EF.Functions.Like(t.Number, pattern, "\\"))
                    .Select(t => new { t.PersonId, t.Number }).ToListAsync(cancellationToken);
                foreach (var t in other)
                {
                    if (ownNumbersNorm.Contains(Normalize(t.Number)))
                    {
                        Add(t.PersonId, $"gleiche Telefonnummer ({t.Number})");
                    }
                }
            }
        }

        // ---- signal 2: same faction ----
        // the reason names the faction
        var visibleFactions = db.Factions.OnlyVisible(db, scope.Clearance).Select(f => f.Id);
        var factionIds = await db.FactionMembers.Where(m => m.PersonId == entityId && visibleFactions.Contains(m.FactionId))
            .Select(m => m.FactionId).Distinct().ToListAsync(cancellationToken);
        if (factionIds.Count > 0)
        {
            var names = await db.Factions.Where(f => factionIds.Contains(f.Id))
                .Select(f => new { f.Id, f.Name }).ToDictionaryAsync(f => f.Id, f => f.Name, cancellationToken);
            var members = await db.FactionMembers
                .Where(m => m.PersonId != entityId && factionIds.Contains(m.FactionId))
                .Select(m => new { m.PersonId, m.FactionId }).ToListAsync(cancellationToken);
            foreach (var m in members)
            {
                Add(m.PersonId, $"gleiche Fraktion: {names.GetValueOrDefault(m.FactionId, "?")}");
            }
        }

        // ---- signal 3: same person group ----
        var visibleGroups = db.PersonGroups.OnlyVisible(db, scope.Clearance).Select(g => g.Id);
        var groupsIds = await db.PersonGroupMembers.Where(m => m.PersonId == entityId && visibleGroups.Contains(m.PersonGroupId))
            .Select(m => m.PersonGroupId).Distinct().ToListAsync(cancellationToken);
        if (groupsIds.Count > 0)
        {
            var names = await db.PersonGroups.Where(g => groupsIds.Contains(g.Id))
                .Select(g => new { g.Id, g.Name }).ToDictionaryAsync(g => g.Id, g => g.Name, cancellationToken);
            var members = await db.PersonGroupMembers
                .Where(m => m.PersonId != entityId && groupsIds.Contains(m.PersonGroupId))
                .Select(m => new { m.PersonId, m.PersonGroupId }).ToListAsync(cancellationToken);
            foreach (var m in members)
            {
                Add(m.PersonId, $"gleiche Gruppe: {names.GetValueOrDefault(m.PersonGroupId, "?")}");
            }
        }

        // ---- signal 4: shared tag ----
        var tagIds = await db.TagMappings
            .Where(z => z.EntityType == nameof(Person) && z.EntityId == entityId)
            .Select(z => z.TagId).Distinct().ToListAsync(cancellationToken);
        if (tagIds.Count > 0)
        {
            var tagNames = await db.Tags.Where(t => tagIds.Contains(t.Id))
                .Select(t => new { t.Id, t.Name }).ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);
            var mappings = await db.TagMappings
                .Where(z => z.EntityType == nameof(Person) && z.EntityId != entityId && tagIds.Contains(z.TagId))
                .Select(z => new { z.EntityId, z.TagId }).ToListAsync(cancellationToken);
            foreach (var z in mappings)
            {
                Add(z.EntityId, $"gemeinsamer Tag: {tagNames.GetValueOrDefault(z.TagId, "?")}");
            }
        }

        // ---- signal 5: shared link (same neighbour in the link graph) ----
        // also collects already-linked persons for exclusion
        var meKey = $"{nameof(Person)}:{entityId}";
        var alreadyLinked = new HashSet<string>();
        var ownLinks = await db.Links
            .Where(v => (v.SourceType == nameof(Person) && v.SourceId == entityId)
                || (v.TargetType == nameof(Person) && v.TargetId == entityId))
            .Select(v => new { v.SourceType, v.SourceId, v.TargetType, v.TargetId })
            .ToListAsync(cancellationToken);
        var neighbors = new HashSet<string>();
        var neighborIds = new Dictionary<string, HashSet<string>>();
        void Neighbor(string type, string id)
        {
            neighbors.Add($"{type}:{id}");
            if (!neighborIds.TryGetValue(type, out var set))
            {
                set = new();
                neighborIds[type] = set;
            }
            set.Add(id);
        }
        foreach (var v in ownLinks)
        {
            var source = $"{v.SourceType}:{v.SourceId}";
            var target = $"{v.TargetType}:{v.TargetId}";
            if (source == meKey)
            {
                Neighbor(v.TargetType, v.TargetId);
                if (v.TargetType == nameof(Person))
                {
                    alreadyLinked.Add(v.TargetId);
                }
            }
            else if (target == meKey)
            {
                Neighbor(v.SourceType, v.SourceId);
                if (v.SourceType == nameof(Person))
                {
                    alreadyLinked.Add(v.SourceId);
                }
            }
        }
        // a hidden neighbour explains nothing
        foreach (var (type, id) in await RecordVisibility.HiddenRefsAsync(db,
            neighborIds.SelectMany(n => n.Value.Select(id => (n.Key, id))).ToList(), scope, cancellationToken))
        {
            neighborIds[type].Remove(id);
        }
        foreach (var (type, idSet) in neighborIds)
        {
            // chunked IN lists
            foreach (var hopIds in idSet.Chunk(HopChunk))
            {
                var outgoing = await db.Links
                    .Where(v => v.SourceType == type && hopIds.Contains(v.SourceId) && v.TargetType == nameof(Person))
                    .Select(v => v.TargetId).ToListAsync(cancellationToken);
                foreach (var personId in outgoing)
                {
                    Add(personId, "gemeinsame Verknüpfung");
                }
                var incoming = await db.Links
                    .Where(v => v.TargetType == type && hopIds.Contains(v.TargetId) && v.SourceType == nameof(Person))
                    .Select(v => v.SourceId).ToListAsync(cancellationToken);
                foreach (var personId in incoming)
                {
                    Add(personId, "gemeinsame Verknüpfung");
                }
            }
        }

        // ---- signal 6: same surname / middle name / alias ----
        // first name (first word) ignored as too unspecific; compare surname, other name parts and aliases
        var ownName = await db.People.Where(p => p.Id == entityId)
            .Select(p => p.Name).FirstOrDefaultAsync(cancellationToken) ?? string.Empty;
        var ownAliases = await db.PersonAliases.Where(a => a.PersonId == entityId)
            .Select(a => a.AliasName).ToListAsync(cancellationToken);

        var tokenReason = new Dictionary<string, string>();
        void TokenRemember(string display, string reason)
        {
            var key = NormToken(display);
            if (key.Length >= 2 && !StopWords.Contains(key))
            {
                tokenReason.TryAdd(key, reason); // first entry wins, so order below = priority
            }
        }

        var ownNameParts = Words(ownName).Skip(1).ToList(); // drop first name
        var ownLastName = ownNameParts.LastOrDefault();
        if (ownLastName is not null)
        {
            TokenRemember(ownLastName, $"gleicher Nachname: {ownLastName}");
        }
        foreach (var part in ownNameParts.Where(t => t != ownLastName))
        {
            TokenRemember(part, $"gemeinsamer Namensteil: {part}");
        }
        foreach (var alias in ownAliases)
        {
            foreach (var word in Words(alias))
            {
                TokenRemember(word, $"gemeinsamer Alias: {alias.Trim()}");
            }
        }

        if (tokenReason.Count > 0)
        {
            // candidate names, also dropping the first name symmetrically;
            // a filed-away record is not offered as a new link
            var seenAliases = new HashSet<string>();
            var otherNames = new Dictionary<string, string>();
            var otherAliases = new List<(string PersonId, string AliasName)>();
            foreach (var token in tokenReason.Keys)
            {
                var pattern = SubsequencePattern(token, literalNonAscii);
                var names = await db.People.OnlyActive()
                    .Where(p => p.Id != entityId && EF.Functions.Like(p.Name, pattern, "\\"))
                    .Select(p => new { p.Id, p.Name }).ToListAsync(cancellationToken);
                foreach (var p in names)
                {
                    otherNames[p.Id] = p.Name;
                }
                var aliases = await db.PersonAliases
                    .Where(a => a.PersonId != entityId && EF.Functions.Like(a.AliasName, pattern, "\\"))
                    .Select(a => new { a.Id, a.PersonId, a.AliasName }).ToListAsync(cancellationToken);
                foreach (var a in aliases)
                {
                    if (seenAliases.Add(a.Id))
                    {
                        otherAliases.Add((a.PersonId, a.AliasName));
                    }
                }
            }
            foreach (var (id, name) in otherNames)
            {
                foreach (var word in Words(name).Skip(1))
                {
                    if (tokenReason.TryGetValue(NormToken(word), out var reason))
                    {
                        Add(id, reason);
                    }
                }
            }
            // candidate aliases (all words; an alias has no first name)
            foreach (var (personId, aliasName) in otherAliases)
            {
                foreach (var word in Words(aliasName))
                {
                    if (tokenReason.TryGetValue(NormToken(word), out var reason))
                    {
                        Add(personId, reason);
                    }
                }
            }
        }

        // also exclude existing typed person relations
        var related = await db.PersonRelations
            .Where(b => b.PersonAId == entityId || b.PersonBId == entityId)
            .Select(b => new { b.PersonAId, b.PersonBId }).ToListAsync(cancellationToken);
        foreach (var b in related)
        {
            alreadyLinked.Add(b.PersonAId == entityId ? b.PersonBId : b.PersonAId);
        }

        // candidates without an existing link/relation
        var ids = candidates.Keys.Where(p => !alreadyLinked.Contains(p)).ToList();
        if (ids.Count == 0)
        {
            return new();
        }

        // resolve + visibility
        var people = await db.People.OnlyVisible(db, scope.Clearance).Where(p => ids.Contains(p.Id))
            .Select(p => new { p.Id, p.Name, p.CaseNumber })
            .ToListAsync(cancellationToken);

        var result = new List<LinkSuggestion>();
        foreach (var p in people)
        {
            var reasons = candidates[p.Id];
            result.Add(new LinkSuggestion(
                nameof(Person), p.Id, p.Name, p.CaseNumber, $"/personen/{p.Id}",
                string.Join(" · ", reasons), reasons.Count));
        }

        return result
            .OrderByDescending(v => v.Strength)
            .ThenBy(v => v.Designation)
            .Take(MaxSuggestions)
            .ToList();
    }

    /// <summary>Reduces a phone number to its digits.</summary>
    private static string Normalize(string? number)
        => string.IsNullOrEmpty(number) ? string.Empty : new string(number.Where(char.IsDigit).ToArray());

    /// <summary>Builds a LIKE pattern for the characters in order; rare fold pairs are missed.</summary>
    public static string SubsequencePattern(string normalized, bool literalNonAscii = false)
    {
        var pattern = new StringBuilder("%");
        foreach (var c in normalized)
        {
            pattern.Append(c switch
            {
                '%' or '_' or '\\' => "\\" + c,
                > '\u007f' when !literalNonAscii => "_",
                _ => c.ToString(),
            }).Append('%');
        }
        return pattern.ToString();
    }

    /// <summary>Splits a name/alias into words at whitespace and common punctuation.</summary>
    private static List<string> Words(string? text)
        => string.IsNullOrWhiteSpace(text)
            ? new()
            : text.Split(new[] { ' ', '\t', '\n', '\r', '-', '/', ',', '.', ';' }, StringSplitOptions.RemoveEmptyEntries).ToList();

    /// <summary>Normalises a name word for matching (lowercase letters/digits only).</summary>
    private static string NormToken(string word)
        => new string(word.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

    /// <summary>Common articles/particles that would only produce noise as a sole name/alias match.</summary>
    private static readonly HashSet<string> StopWords = new()
    {
        "der", "die", "das", "den", "dem", "von", "van", "de", "el", "la", "le", "the", "of", "und", "and",
    };
}
