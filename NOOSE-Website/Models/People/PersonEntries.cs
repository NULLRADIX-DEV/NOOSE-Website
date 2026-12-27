using System.Globalization;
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

/// <summary>Turns what a person page has loaded into entries with their pictures; plain text only.</summary>
public static class PersonEntries
{
    private const int TextLimit = 600;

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

    /// <summary>Address of the newest photo.</summary>
    public static PersonPhoto? NewestPhoto(Person person) => person.Photos.OrderByDescending(p => p.CreatedAt).FirstOrDefault();

    public static string PhotoUrl(PersonPhoto photo) => $"/dateien/personen/foto/{photo.Id}";

    /// <summary>The head in profile; else the newest photo; else the question mark.</summary>
    public static Scene Portrait(PersonLook? look, PersonPhoto? photo)
        => look is { Drawable: true } ? Scenes.Scenes.Portrait(look)
            : photo is not null ? PhotoScene(photo)
            : Scenes.Scenes.Figure("frage");

    private static Scene PhotoScene(PersonPhoto photo)
        => Scenes.Scenes.Photo(PhotoUrl(photo), photo.OriginalName, Date(photo.CreatedAt));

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
        => person.Aliases.Select(a => new EntryView(a.AliasName, "Deckname")).ToList();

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

    public static List<EntryView> Photos(Person person)
        => person.Photos.OrderByDescending(p => p.CreatedAt)
            .Select(p => new EntryView(p.OriginalName, Date(p.CreatedAt), Scene: PhotoScene(p), Large: true))
            .ToList();

    /// <summary>One entry per part of the score, each lighting its share of the ring.</summary>
    public static List<EntryView> Reasons(ThreatScoreDetail? detail, int? score)
    {
        if (detail is null || score is not { } value)
        {
            return [];
        }
        var parts = detail.PartialScores.Where(p => p.Points > 0).ToList();
        var shares = parts.Select(p => (int)Math.Round(p.Points)).ToList();
        return parts.Select((p, i) => new EntryView(p.Name,
                $"{p.Points.ToString("0.#", CultureInfo.GetCultureInfo("de-DE"))} Punkte",
                p.Driver.Count == 0 ? null : string.Join(", ", p.Driver),
                Scene: Scenes.Scenes.Ring(value, shares, i)))
            .ToList();
    }

    /// <summary>Relations and links, newest relations first, with the web around the record.</summary>
    public static List<EntryView> Ties(IReadOnlyList<RelationDisplay> relations, IReadOnlyList<LinkDisplay> links)
    {
        var ties = relations.Select(r => (Entry: new EntryView(r.OtherPersonName, RelationTypeDisplay.Name(r.Type),
                Plain(r.Note), Href: $"/personen/{Uri.EscapeDataString(r.OtherPersonId)}"), r.OtherPersonName))
            .Concat(links.Select(l => (Entry: new EntryView(l.OtherDesignation, RecordTypeDisplay.Name(l.OtherType),
                l.Label, Href: Scene.LocalAddress(l.Href)), l.OtherDesignation)))
            .ToList();
        var contacts = ties.Select(t => (t.Item2, t.Entry.Href)).ToList();
        return ties.Select((t, i) => t.Entry with { Scene = Scenes.Scenes.Web(contacts, i) }).ToList();
    }

    public static List<EntryView> Affiliations(IReadOnlyList<PersonAffiliation> affiliations)
        => affiliations.Select(a => new EntryView(a.Name, a.Type == nameof(PersonGroup) ? "Gruppe" : "Fraktion",
                string.Join(", ", new[] { a.IsSuspected ? "Verdacht" : null, a.IsLead ? "Leitung" : null, a.Role }
                    .Where(x => !string.IsNullOrWhiteSpace(x))),
                Href: AffiliationHref(a), Scene: Scenes.Scenes.Figure("gruppe")))
            .ToList();

    public static string AffiliationHref(PersonAffiliation affiliation)
        => affiliation.Type == nameof(PersonGroup) ? $"/personengruppen/{affiliation.Id}" : $"/fraktionen/{affiliation.Id}";

    /// <summary>Known places; the map counts over the places that have a pin.</summary>
    public static List<EntryView> Places(IReadOnlyList<PersonLocation> locations)
    {
        var pins = Pins(locations);
        var at = 0;
        return locations.Select(l => new EntryView(l.Text, Sub: l.Note,
                Scene: MapPlaces.Find(l.Text) is null ? null : Scenes.Scenes.Map(pins, at++)))
            .ToList();
    }

    public static List<MapPin> Pins(IReadOnlyList<PersonLocation> locations)
        => locations.Select(l => MapPlaces.Find(l.Text)).OfType<MapPin>().ToList();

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
        var address = $"/personen/{Uri.EscapeDataString(personId)}?tab=doks";
        return docs.Select((d, i) =>
        {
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
                Scene: Scenes.Scenes.Sheet("Asservat", e.Entry.CaseNumber, i % 2 == 1)))
            .ToList();

    public static List<EntryView> Comments(IReadOnlyList<Comment> comments)
        => comments.Select(c => new EntryView(ListWording.Summary(c.Text) ?? "Notiz", Date(c.CreatedAt), c.AuthorName,
                Plain(c.Text), Scene: Scenes.Scenes.Figure("schrift")))
            .ToList();

    public static List<EntryView> Observations(IReadOnlyList<ObservationDisplay> observations)
        => observations.Select(o => new EntryView(Plain(o.Obs.Location, 120) ?? "Ohne Ort", Date(o.Obs.Start),
                Plain(o.Obs.Sighting), Plain(o.Obs.Result), Scene: Scenes.Scenes.Figure("auge")))
            .ToList();

    public static List<EntryView> Routes(IReadOnlyList<DrugRoute> routes)
        => routes.Select(r => new EntryView(r.Designation, Href: $"/drogenrouten/{r.Id}")).ToList();

    /// <summary>Photos, docs, evidence and orders, newest first.</summary>
    public static List<EntryView> Papers(Person person, IReadOnlyList<PersonDocDisplay> docs,
        IReadOnlyList<EvidenceEntryDisplay> evidence, IReadOnlyList<WarrantView> warrants, bool photos, int take)
    {
        var all = new List<(DateTime At, EntryView Entry)>();
        if (photos)
        {
            var shown = person.Photos.OrderByDescending(p => p.CreatedAt).ToList();
            all.AddRange(Photos(person).Select((e, i) => (shown[i].CreatedAt, e with { Meta = "Foto", Sub = Date(shown[i].CreatedAt) })));
        }
        all.AddRange(Docs(person.Id, docs).Select((e, i) => (docs[i].Doc.Timestamp, e with { Meta = "Dok", Sub = e.Meta, More = null })));
        all.AddRange(Evidence(evidence).Select((e, i) => (evidence[i].Entry.Timestamp, e)));
        all.AddRange(Warrants(warrants).Select((e, i) => (warrants[i].Warrant.CreatedAt, e)));
        return all.OrderByDescending(x => x.At).Take(take).Select(x => x.Entry).ToList();
    }

    /// <summary>Entries of every section that has its data loaded, among those the viewer gets.</summary>
    public static Dictionary<string, List<EntryView>> BySection(Person person, PersonRecordData data,
        IReadOnlyList<PersonAffiliation>? affiliations, ThreatScoreDetail? detail,
        IReadOnlyList<ClassificationHistory>? history, bool profileLoaded, IReadOnlyList<SectionLink> links)
    {
        var sections = new Dictionary<string, List<EntryView>>(StringComparer.Ordinal)
        {
            ["fotos"] = Photos(person),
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
        if (PersonLook.Parse(person.Look)?.Describe() is { Length: > 0 } words)
        {
            sections["aussehen"] = [new EntryView(words, "Aussehen")];
        }
        if (detail is not null)
        {
            sections["gefaehrdung"] = Reasons(detail, person.ThreatScore);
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
        var offered = links.Select(l => l.Slug).ToHashSet(StringComparer.Ordinal);
        return sections.Where(s => offered.Contains(s.Key)).ToDictionary(s => s.Key, s => s.Value, StringComparer.Ordinal);
    }

    /// <summary>The picture of a section page.</summary>
    public static Scene SectionScene(string slug, Person person, IReadOnlyList<PersonLocation> locations)
    {
        var look = PersonLook.Parse(person.Look);
        var photo = NewestPhoto(person);
        return slug switch
        {
            "steckbrief" => Portrait(look, photo),
            "aussehen" => Scenes.Scenes.Portrait(look),
            "fotos" => photo is null ? Portrait(look, null) : PhotoScene(photo),
            "zusatzfelder" => Scenes.Scenes.Lines(4, -1, true),
            "gefaehrdung" => person.ThreatScore is { } score ? Scenes.Scenes.Ring(score, [], -1) : Scenes.Scenes.Figure("frage"),
            "einstufung" => Scenes.Scenes.Steps(ClassificationDisplay.All.Select(ClassificationDisplay.Name).ToList(),
                ClassificationDisplay.All.ToList().IndexOf(person.Classification)),
            "oeffentlich" => Scenes.Scenes.Frame("profil", look),
            "sachfahndung" => Scenes.Scenes.Figure("wagen"),
            "zugehoerigkeit" => Scenes.Scenes.Figure("gruppe"),
            "entfuehrungen" => Scenes.Scenes.Figure("schellen"),
            "hinweisgeber" => Scenes.Scenes.Figure("umschlag"),
            "orte" => Scenes.Scenes.Map(Pins(locations), 0),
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
}
