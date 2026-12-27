using System.Globalization;
using NOOSE_Website.Services.Public;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Models.Investigations;
using NOOSE_Website.Models.Abductions;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Evidence;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Threat;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Models.Warrants;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.People;

/// <summary>What a person's pictures may be made of: only what the viewer's sections show.</summary>
public sealed class PersonPicture
{
    private PersonPicture()
    {
    }

    /// <summary>Set with the section "steckbrief".</summary>
    public PersonLook? Look { get; private init; }

    /// <summary>Newest first; empty without the section "fotos".</summary>
    public IReadOnlyList<PersonPhoto> Photos { get; private init; } = [];

    /// <summary>Loaded places, set with the section "orte".</summary>
    public IReadOnlyList<PersonLocation> Locations { get; private init; } = [];

    /// <summary>Set with the section "gefaehrdung".</summary>
    public int? Score { get; private init; }

    /// <summary>Stands in the head of everyone who opens the record.</summary>
    public Classification Classification { get; private init; }

    public static PersonPicture For(Person person, IReadOnlyList<SectionLink> links, bool profileLoaded)
    {
        bool Shows(string slug) => links.Any(l => l.Slug == slug);
        return new PersonPicture
        {
            Look = Shows("steckbrief") ? PersonLook.Parse(person.Look) : null,
            Photos = Shows("fotos") ? person.Photos.OrderByDescending(p => p.CreatedAt).ToList() : [],
            Locations = Shows("orte") && profileLoaded ? person.Locations : [],
            Score = Shows("gefaehrdung") ? person.ThreatScore : null,
            Classification = person.Classification,
        };
    }

    /// <summary>The head in profile; else the newest photo; else the question mark.</summary>
    public Scene Portrait
        => Look is { Drawable: true } ? Scenes.Scenes.Portrait(Look)
            : Photos.Count > 0 ? PersonEntries.PhotoScene(Photos[0])
            : Scenes.Scenes.Figure("frage");
}

/// <summary>Turns what a person page has loaded into entries with their pictures; plain text only.</summary>
public static class PersonEntries
{
    /// <summary>Entries a chapter lists before the rest is only named.</summary>
    public const int ChapterLimit = 8;

    /// <summary>Contacts, pins and parts one picture draws at most.</summary>
    public const int DrawnLimit = 12;

    private const int TextLimit = 600;

    // ratings the curve draws at most
    private const int CurveLimit = 30;

    /// <summary>Long text without markup and mentions, cut without splitting a sign; null when empty.</summary>
    public static string? Plain(string? text, int limit = TextLimit)
    {
        var plain = MentionParser.Strip(HtmlCleanup.PlainText(text)).Trim();
        if (plain.Length == 0)
        {
            return null;
        }
        return plain.Length <= limit
            ? plain
            : plain[..(char.IsHighSurrogate(plain[limit - 1]) ? limit - 1 : limit)].TrimEnd() + "…";
    }

    /// <summary>Day and month, the year only when it differs.</summary>
    public static string Date(DateTime utc)
    {
        var local = DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
        return local.ToString(local.Year == DateTime.Now.Year ? "dd.MM." : "dd.MM.yyyy", CultureInfo.InvariantCulture);
    }

    public static string PhotoUrl(PersonPhoto photo) => $"/dateien/personen/foto/{photo.Id}";

    public static Scene PhotoScene(PersonPhoto photo)
        => Scenes.Scenes.Photo(PhotoUrl(photo), photo.OriginalName, Date(photo.CreatedAt));

    /// <summary>The web around the record; beyond its limit it shows the page of contacts holding the chosen one.</summary>
    public static Scene Web(IReadOnlyList<(string Name, string? Href)> contacts, int current)
    {
        var start = current < 0 ? 0 : current / DrawnLimit * DrawnLimit;
        return Scenes.Scenes.Web(contacts.Skip(start).Take(DrawnLimit).ToList(), current < 0 ? -1 : current - start);
    }

    private static Scene Map(IReadOnlyList<MapPin> pins, int current)
    {
        var start = current / DrawnLimit * DrawnLimit;
        return Scenes.Scenes.Map(pins.Skip(start).Take(DrawnLimit).ToList(), current - start);
    }

    /// <summary>Vehicles, phones and weapons.</summary>
    public static List<EntryView> Things(Person person)
    {
        var things = new List<EntryView>();
        things.AddRange(person.Vehicles.Select(v => new EntryView(v.Designation, "Fahrzeug", v.LicensePlate,
            Scene: Scenes.Scenes.Figure("wagen"))));
        things.AddRange(person.PhoneNumbers.Select(p => new EntryView(p.Number, "Telefon", p.Designation,
            Scene: Scenes.Scenes.Figure("telefon"))));
        things.AddRange(person.Weapons.Select(w => new EntryView(w.Text, "Waffe", Scene: Scenes.Scenes.Figure("waffe"))));
        return things;
    }

    public static List<EntryView> Aliases(Person person)
        => person.Aliases.Select(a => new EntryView(a.AliasName, "Deckname", Scene: Scenes.Scenes.Figure("maske"))).ToList();

    /// <summary>The described look; writers are offered to start one.</summary>
    public static EntryView? Appearance(string personId, PersonLook? look, bool mayWrite)
    {
        var words = look?.Describe() ?? string.Empty;
        if (words.Length == 0 && !mayWrite)
        {
            return null;
        }
        return new EntryView(words.Length == 0 ? "Aussehen zusammenstellen" : words, words.Length == 0 ? null : "Aussehen",
            Href: $"/personen/{Uri.EscapeDataString(personId)}?tab=aussehen",
            Scene: Scenes.Scenes.Portrait(look));
    }

    public static EntryView? Tags(IReadOnlyList<Tag> tags)
        => tags.Count == 0 ? null : new EntryView(string.Join(", ", tags.Select(t => t.Name)), "Tags");

    public static List<EntryView> Photos(IReadOnlyList<PersonPhoto> photos)
        => photos.Select(p => new EntryView(p.OriginalName, Date(p.CreatedAt), Scene: PhotoScene(p), Large: true)).ToList();

    /// <summary>One entry per part of the score, each lighting its share of the ring.</summary>
    public static List<EntryView> Reasons(ThreatScoreDetail? detail, int? score)
    {
        if (detail is null || score is not { } value)
        {
            return [];
        }
        var parts = detail.PartialScores.Where(p => p.Points > 0).ToList();
        var shares = Shares(detail);
        return parts.Select((p, i) => new EntryView(p.Name,
                $"{p.Points.ToString("0.#", CultureInfo.GetCultureInfo("de-DE"))} Punkte",
                p.Driver.Count == 0 ? null : string.Join(", ", p.Driver),
                Scene: Scenes.Scenes.Ring(value, shares, i)))
            .ToList();
    }

    /// <summary>The section "Gefährdung": every part of the score, its course and how sure it is.</summary>
    public static List<EntryView> Hazard(ThreatScoreDetail? detail, int? score, int? confidence,
        IReadOnlyList<ThreatScorePoint> history)
    {
        var entries = new List<EntryView>();
        if (score is not { } value)
        {
            return entries;
        }
        var shares = Shares(detail);
        var german = CultureInfo.GetCultureInfo("de-DE");
        var lit = 0;
        foreach (var part in detail?.PartialScores ?? [])
        {
            var current = part.Points > 0 ? lit++ : -1;
            entries.Add(new EntryView(part.Name,
                $"{part.Points.ToString("0.#", german)} von {part.Cap.ToString("0", german)} Punkten",
                part.Driver.Count == 0 ? null : string.Join(", ", part.Driver),
                Scene: Scenes.Scenes.Ring(value, shares, current < DrawnLimit ? current : -1)));
        }

        var scores = history.Where(p => p.Score is not null).ToList();
        var course = Course(scores.Select(p => p.Score!.Value).ToList());
        entries.Add(scores.Count < 2
            ? new EntryView("Entwicklung", course, "Dafür braucht es mindestens zwei Bewertungen.",
                Scene: Scenes.Scenes.Ring(value, shares, -1))
            : new EntryView("Entwicklung", course, Trend(history),
                Scene: Scenes.Scenes.Curve(scores.TakeLast(CurveLimit).Select(p => p.Score!.Value).ToList())));

        if (confidence is { } sure)
        {
            entries.Add(new EntryView("Wie sicher ist der Wert?", $"{sure} %",
                "So vollständig ist die Akte erfasst. Ein niedriger Wert senkt die Gefährdung nie.",
                Scene: Scenes.Scenes.Ring(value, shares, -1)));
        }
        return entries;
    }

    /// <summary>The history of the score in words; null below two ratings.</summary>
    public static string? Trend(IReadOnlyList<ThreatScorePoint> history)
    {
        var scores = history.Where(p => p.Score is not null).ToList();
        if (scores.Count < 2)
        {
            return null;
        }
        var first = scores[0];
        var last = scores[^1].Score!.Value;
        var since = Date(first.Timestamp);
        var from = first.Score!.Value;
        return from == last
            ? $"Seit dem {since} gleich bei {last}, {scores.Count} Bewertungen."
            : $"Seit dem {since} von {from} auf {last}, {scores.Count} Bewertungen.";
    }

    // first against last: a dip in between is not a direction
    private static string Course(IReadOnlyList<int> scores)
        => scores.Count < 2 ? "Noch kein Verlauf"
            : scores[^1] > scores[0] ? "Gestiegen"
            : scores[^1] < scores[0] ? "Gefallen" : "Gleich geblieben";

    /// <summary>The parts of the ring.</summary>
    public static List<int> Shares(ThreatScoreDetail? detail)
        => detail?.PartialScores.Where(p => p.Points > 0).Take(DrawnLimit).Select(p => (int)Math.Round(p.Points)).ToList() ?? [];

    /// <summary>Relations and links, newest relations first; all of them are contacts, <paramref name="take"/> become entries.</summary>
    public static List<EntryView> Ties(IReadOnlyList<RelationDisplay> relations, IReadOnlyList<LinkDisplay> links,
        int take = int.MaxValue)
    {
        var contacts = relations.Select(r => (Name: r.OtherPersonName, Href: (string?)$"/personen/{Uri.EscapeDataString(r.OtherPersonId)}"))
            .Concat(links.Select(l => (Name: l.OtherDesignation, Href: Scene.LocalAddress(l.Href))))
            .ToList();
        var entries = relations.Take(take)
            .Select(r => new EntryView(r.OtherPersonName, RelationTypeDisplay.Name(r.Type), Plain(r.Note),
                Href: $"/personen/{Uri.EscapeDataString(r.OtherPersonId)}"))
            .Concat(links.Take(Math.Max(0, take - relations.Count))
                .Select(l => new EntryView(l.OtherDesignation, RecordTypeDisplay.Name(l.OtherType), l.Label,
                    Href: Scene.LocalAddress(l.Href))));
        return entries.Select((e, i) => e with { Scene = Web(contacts, i) }).ToList();
    }

    /// <summary>Entries the section "Verknüpfungen" lists at first and adds with each step.</summary>
    public const int LinkedStep = 40;

    /// <summary>The first <paramref name="shown"/> connections, each with the web lighting it among all contacts.</summary>
    public static List<EntryView> Linked(IReadOnlyList<EntryView> entries, IReadOnlyList<(string Name, string? Href)> contacts,
        int shown)
        => entries.Take(shown).Select((e, i) => e with { Scene = Web(contacts, i) }).ToList();

    public static List<EntryView> Affiliations(IReadOnlyList<PersonAffiliation> affiliations)
        => affiliations.Select(a => new EntryView(a.Name, a.Type == nameof(PersonGroup) ? "Gruppe" : "Fraktion",
                string.Join(", ", new[] { a.IsSuspected ? "Verdacht" : null, a.IsLead ? "Leitung" : null, a.Role }
                    .Where(x => !string.IsNullOrWhiteSpace(x))),
                Href: AffiliationHref(a), Scene: Scenes.Scenes.Figure("gruppe")))
            .ToList();

    public static string AffiliationHref(PersonAffiliation affiliation)
        => affiliation.Type == nameof(PersonGroup) ? $"/personengruppen/{affiliation.Id}" : $"/fraktionen/{affiliation.Id}";

    /// <summary>Known places; the map counts over the places that have a pin.</summary>
    public static List<EntryView> Places(IReadOnlyList<PersonLocation> locations, int take = int.MaxValue)
    {
        var pins = Pins(locations);
        return locations.Take(take).Select(l => new EntryView(l.Text, Sub: l.Note,
                Scene: MapPlaces.Find(l.Text) is { } pin ? Map(pins, pins.IndexOf(pin)) : null))
            .ToList();
    }

    /// <summary>Each pin once.</summary>
    public static List<MapPin> Pins(IReadOnlyList<PersonLocation> locations)
        => locations.Select(l => MapPlaces.Find(l.Text)).OfType<MapPin>().Distinct().ToList();

    /// <summary>Newest first; the path has one knot per entry.</summary>
    public static List<EntryView> Timeline(IReadOnlyList<TimelineEntry> entries, int take = int.MaxValue)
    {
        var shown = entries.Take(take).ToList();
        var dates = shown.Select(e => Date(e.Timestamp)).ToList();
        return shown.Select((e, i) => new EntryView(e.Title, dates[i],
                string.Join(", ", new[] { TimelineCategoryDisplay.Name(e.Category), e.ActorName }
                    .Where(x => !string.IsNullOrWhiteSpace(x))),
                Plain(e.Detail), Scene.LocalAddress(e.Href),
                // the path is long enough with a few labels
                Scene: dates.Count > 12 ? null : Scenes.Scenes.Timeline(dates, i, still: false)))
            .ToList();
    }

    public static List<EntryView> Docs(string personId, IReadOnlyList<PersonDocDisplay> docs)
    {
        return docs.Select((d, i) =>
        {
            var address = PersonDocPage.Address(personId, d.Doc.Id);
            var title = Plain(d.Doc.Reason, 120) ?? "Dok";
            var date = Date(d.Doc.Timestamp);
            var about = string.Join(", ", new[]
            {
                $"Ausgang: {MeasureOutcomeDisplay.Name(d.Doc.Outcome)}", d.OrgName ?? d.Doc.Faction,
            }.Where(x => !string.IsNullOrWhiteSpace(x)));
            var text = Plain(d.Doc.ReceivedInformation);
            return new EntryView(title, date, about, text, address,
                Scene: Scenes.Scenes.Paper("Dok", title, $"{date}, {about}", text, i % 2 == 1, address));
        }).ToList();
    }

    public static List<EntryView> Warrants(IReadOnlyList<WarrantView> warrants)
        => warrants.Select((w, i) =>
        {
            var title = WarrantTypeDisplay.Name(w.Warrant.Type);
            var state = WarrantStateDisplay.Name(w.State);
            var address = $"/anordnungen/{w.Warrant.Id}";
            return new EntryView(title, state, w.Warrant.Subject, Href: address,
                Scene: Scenes.Scenes.Paper("Anordnung", title, $"{Date(w.Warrant.CreatedAt)}, {state}",
                    Plain(w.Warrant.Justification), i % 2 == 1, address));
        }).ToList();

    public static List<EntryView> Evidence(IReadOnlyList<EvidenceEntryDisplay> entries)
        => entries.Select((e, i) => new EntryView(
                e.Lines.Count == 0 ? e.Entry.CaseNumber : string.Join(", ", e.Lines.Select(l => $"{l.Quantity} x {l.ItemName}")),
                EvidenceEntryTypeDisplay.Name(e.Entry.Type), $"{e.Entry.CaseNumber}, {Date(e.Entry.Timestamp)}",
                Href: $"/asservatenkammer/eintrag/{e.Entry.Id}",
                Scene: e.Lines.FirstOrDefault(l => l.HasImage) is { } pictured
                    // the first item with a picture stands for the entry
                    ? Scenes.Scenes.Photo($"/dateien/asservate/{pictured.ItemId}", pictured.ItemName, Date(e.Entry.Timestamp))
                    : Scenes.Scenes.Sheet("Asservat", e.Entry.CaseNumber, i % 2 == 1)))
            .ToList();

    public static List<EntryView> Comments(IReadOnlyList<Comment> comments)
        => comments.Select(c =>
        {
            var (title, rest) = NoteText.Plain(c.Text);
            return new EntryView(title.Length == 0 && rest is null ? "Notiz" : title, Date(c.CreatedAt), c.AuthorName,
                Plain(rest), Scene: Scenes.Scenes.Figure("schrift"));
        }).ToList();

    public static List<EntryView> Observations(IReadOnlyList<ObservationDisplay> observations)
        => observations.Select(o => new EntryView(Plain(o.Obs.Location, 120) ?? "Ohne Ort", Date(o.Obs.Start),
                Plain(o.Obs.Sighting), Plain(o.Obs.Result), Scene: Scenes.Scenes.Figure("auge")))
            .ToList();

    public static List<EntryView> Routes(IReadOnlyList<DrugRoute> routes)
        => routes.Select(r => new EntryView(r.Designation, Href: $"/drogenrouten/{r.Id}")).ToList();

    /// <summary>Cases in which the record is named as the perpetrator.</summary>
    public static List<EntryView> Abductions(IReadOnlyList<AbductionDisplay> rows)
        => rows.Select(r => new EntryView(r.VictimCodename, AbductionOutcomeDisplay.Name(r.Abduction.Outcome),
                string.Join(", ", new[]
                {
                    r.Abduction.CaseNumber,
                    Date(r.Abduction.Timestamp),
                    r.Abduction.InformationLeaked ? $"Abfluss: {LeakSeverityDisplay.Name(r.Abduction.LeakSeverity)}" : "kein Abfluss",
                    r.CompromisedActiveCount > 0 ? $"{r.CompromisedActiveCount} kompromittierte Akte(n)" : null,
                }.Where(x => !string.IsNullOrWhiteSpace(x))),
                Href: $"/entfuehrungen/{r.Abduction.Id}", Scene: Scenes.Scenes.Figure("schellen")))
            .ToList();

    /// <summary>Tips of linked citizens; the service already leaves promised anonymity out.</summary>
    public static List<EntryView> Tips(IReadOnlyList<TipHistoryRow> rows)
        => rows.Select(r => new EntryView(Plain(r.Excerpt, 120) ?? r.CaseNumber, TipStatusDisplay.Name(r.Status),
                string.Join(", ", new[] { r.CaseNumber, r.CitizenName, TipTrust.Label(r.TrustTier), Date(r.CreatedAt) }
                    .Where(x => !string.IsNullOrWhiteSpace(x))),
                Href: $"/hinweise/{r.Id}", Scene: Scenes.Scenes.Figure("umschlag")))
            .ToList();

    public static List<EntryView> Investigations(IReadOnlyList<InvestigationListItem> rows)
        => rows.Select(r => new EntryView(r.Title, InvestigationDisplay.Name(r.Status),
                string.Join(", ", new[] { r.CaseNumber, r.TaskforceName }.Where(x => !string.IsNullOrWhiteSpace(x))),
                Href: $"/ermittlungen/{r.Id}?tab={InvestigationTabs.People}", Scene: Scenes.Scenes.Figure("lupe")))
            .ToList();

    public static List<EntryView> Followups(IReadOnlyList<FollowupItem> items)
        => items.Select(w =>
        {
            var (title, rest) = NoteText.Plain(w.Note);
            return new EntryView(title.Length == 0 && rest is null ? "Wiedervorlage" : title, Date(w.DueAt),
                w.Done ? "Erledigt" : $"Zuständig: {w.ResponsibleCodename ?? "niemand"}", Plain(rest),
                Urgent: w.Overdue && !w.Done, Scene: Scenes.Scenes.Figure("wieder"));
        }).ToList();

    public static List<EntryView> Sources(IReadOnlyList<Source> sources)
        => sources.Select(q => new EntryView(q.Title, SourceTypeDisplay.Name(q.Type), Date(q.CreatedAt), Plain(q.Description),
                Scene: Scenes.Scenes.Figure("klammer")))
            .ToList();

    /// <summary>Photos, docs, evidence and orders, newest first; only the shown ones are built.</summary>
    public static List<EntryView> Papers(string personId, IReadOnlyList<PersonPhoto> photos, IReadOnlyList<PersonDocDisplay> docs,
        IReadOnlyList<EvidenceEntryDisplay> evidence, IReadOnlyList<WarrantView> warrants, int take)
    {
        var newestPhotos = photos.OrderByDescending(p => p.CreatedAt).Take(take).ToList();
        var newestDocs = docs.OrderByDescending(d => d.Doc.Timestamp).Take(take).ToList();
        var newestEvidence = evidence.OrderByDescending(e => e.Entry.Timestamp).Take(take).ToList();
        var newestWarrants = warrants.OrderByDescending(w => w.Warrant.CreatedAt).Take(take).ToList();

        var all = new List<(DateTime At, EntryView Entry)>();
        all.AddRange(Photos(newestPhotos).Select((e, i) => (newestPhotos[i].CreatedAt, e with { Meta = "Foto", Sub = e.Meta })));
        all.AddRange(Docs(personId, newestDocs).Select((e, i) => (newestDocs[i].Doc.Timestamp, e with { Meta = "Dok", Sub = e.Meta, More = null })));
        all.AddRange(Evidence(newestEvidence).Select((e, i) => (newestEvidence[i].Entry.Timestamp, e)));
        all.AddRange(Warrants(newestWarrants).Select((e, i) => (newestWarrants[i].Warrant.CreatedAt, e)));
        return all.OrderByDescending(x => x.At).Take(take).Select(x => x.Entry).ToList();
    }

    /// <summary>Numbers behind the side list, read off the loaded lists; a section without its data has none.</summary>
    public static Dictionary<string, int> Counts(Person person, PersonPicture picture, PersonRecordData data,
        IReadOnlyList<PersonAffiliation>? affiliations, ThreatScoreDetail? detail,
        IReadOnlyList<ClassificationHistory>? history, bool profileLoaded, IReadOnlyList<SectionLink> links)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        void Add(string slug, int? count)
        {
            if (count is { } value && links.Any(l => l.Slug == slug))
            {
                counts[slug] = value;
            }
        }

        Add("fotos", picture.Photos.Count);
        Add("zugehoerigkeit", affiliations?.Count);
        Add("einstufung", history?.Count);
        if (profileLoaded)
        {
            Add("steckbrief", person.Vehicles.Count + person.PhoneNumbers.Count + person.Weapons.Count + person.Aliases.Count);
            Add("orte", person.Locations.Count);
        }
        Add("aussehen", picture.Look?.Describe() is { Length: > 0 } ? 1 : null);
        Add("gefaehrdung", detail?.PartialScores.Count(p => p.Points > 0));
        Add("verknuepfungen", data.Relations?.Count + data.Links?.Count);
        // the newest few say nothing about the number
        Add("historie", data.TimelineComplete ? data.Timeline?.Count : null);
        Add("doks", data.Docs?.Count);
        Add("ueberwachung", data.Observations?.Count);
        Add("kommentare", data.Comments?.Count);
        Add("asservate", data.Evidence?.Count);
        Add("anordnungen", data.Warrants?.Count);
        Add("drogenrouten", data.Routes?.Count);
        Add("entfuehrungen", data.Abductions?.Count);
        Add("hinweisgeber", data.Tips?.Count);
        Add("ermittlungen", data.Investigations?.Count);
        // what is still to do
        Add("wiedervorlagen", data.Followups?.Count(w => !w.Done));
        Add("quellen", data.Sources?.Count);
        return counts;
    }

    /// <summary>Entries of every section that has its data loaded, for the search inside the record.</summary>
    public static Dictionary<string, List<EntryView>> BySection(Person person, PersonPicture picture, PersonRecordData data,
        IReadOnlyList<PersonAffiliation>? affiliations, ThreatScoreDetail? detail,
        IReadOnlyList<ClassificationHistory>? history, bool profileLoaded, IReadOnlyList<SectionLink> links)
    {
        var sections = new Dictionary<string, List<EntryView>>(StringComparer.Ordinal)
        {
            ["fotos"] = Photos(picture.Photos),
        };
        if (affiliations is not null)
        {
            sections["zugehoerigkeit"] = Affiliations(affiliations);
        }
        if (history is not null)
        {
            sections["einstufung"] = history.Select(h => new EntryView(ClassificationDisplay.Name(h.Value), Date(h.Timestamp),
                Plain(h.Justification))).ToList();
        }
        if (profileLoaded)
        {
            sections["steckbrief"] = [.. Things(person), .. Aliases(person)];
            sections["orte"] = Places(person.Locations);
        }
        if (picture.Look?.Describe() is { Length: > 0 } words)
        {
            sections["aussehen"] = [new EntryView(words, "Aussehen")];
        }
        if (detail is not null)
        {
            sections["gefaehrdung"] = Reasons(detail, picture.Score);
        }
        if (data.Relations is { } relations && data.Links is { } linked)
        {
            sections["verknuepfungen"] = Ties(relations, linked);
        }
        if (data.Timeline is { } timeline)
        {
            sections["historie"] = Timeline(timeline);
        }
        if (data.Docs is { } docs)
        {
            sections["doks"] = Docs(person.Id, docs);
        }
        if (data.Observations is { } observations)
        {
            sections["ueberwachung"] = Observations(observations);
        }
        if (data.Comments is { } comments)
        {
            sections["kommentare"] = Comments(comments);
        }
        if (data.Evidence is { } evidence)
        {
            sections["asservate"] = Evidence(evidence);
        }
        if (data.Warrants is { } warrants)
        {
            sections["anordnungen"] = Warrants(warrants);
        }
        if (data.Routes is { } routes)
        {
            sections["drogenrouten"] = Routes(routes);
        }
        if (data.Abductions is { } abductions)
        {
            sections["entfuehrungen"] = Abductions(abductions);
        }
        if (data.Tips is { } tips)
        {
            sections["hinweisgeber"] = Tips(tips);
        }
        if (data.Investigations is { } investigations)
        {
            sections["ermittlungen"] = Investigations(investigations);
        }
        if (data.Followups is { } followups)
        {
            sections["wiedervorlagen"] = Followups(followups);
        }
        if (data.Sources is { } sources)
        {
            sections["quellen"] = Sources(sources);
        }
        var offered = links.Select(l => l.Slug).ToHashSet(StringComparer.Ordinal);
        return sections.Where(s => offered.Contains(s.Key)).ToDictionary(s => s.Key, s => s.Value, StringComparer.Ordinal);
    }

    /// <summary>The picture of a section page, made of what the viewer may see.</summary>
    public static Scene SectionScene(string slug, PersonPicture picture)
        => slug switch
        {
            "steckbrief" => picture.Portrait,
            "aussehen" => Scenes.Scenes.Portrait(picture.Look),
            "fotos" => picture.Photos.Count > 0 ? PhotoScene(picture.Photos[0]) : picture.Portrait,
            "zusatzfelder" => Scenes.Scenes.Lines(4, -1, true),
            "gefaehrdung" => picture.Score is { } score ? Scenes.Scenes.Ring(score, [], -1) : Scenes.Scenes.Figure("frage"),
            "einstufung" => Scenes.Scenes.Steps(ClassificationDisplay.All.Select(ClassificationDisplay.Name).ToList(),
                ClassificationDisplay.All.ToList().IndexOf(picture.Classification)),
            "oeffentlich" => Scenes.Scenes.Frame("profil", picture.Look),
            "sachfahndung" => Scenes.Scenes.Figure("wagen"),
            "zugehoerigkeit" => Scenes.Scenes.Figure("gruppe"),
            "entfuehrungen" => Scenes.Scenes.Figure("schellen"),
            "hinweisgeber" => Scenes.Scenes.Figure("umschlag"),
            "orte" => Map(Pins(picture.Locations), 0),
            "ueberwachung" => Scenes.Scenes.Figure("auge"),
            "historie" or "doks" or "kommentare" => Scenes.Scenes.Figure("schrift"),
            "ermittlungen" => Scenes.Scenes.Figure("lupe"),
            "wiedervorlagen" => Scenes.Scenes.Figure("wieder"),
            "asservate" => Scenes.Scenes.Figure("kiste"),
            "quellen" => Scenes.Scenes.Figure("klammer"),
            "anordnungen" => Scenes.Scenes.Figure("unterschrift"),
            "ki-kurzbrief" => Scenes.Scenes.Lines(5, -1),
            _ => Scenes.Scenes.Figure("knoten"),
        };
}
