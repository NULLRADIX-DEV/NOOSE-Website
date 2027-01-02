using NOOSE_Website.Data.Entities.Presentations;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Presentations;

/// <summary>Title, description and who may see a presentation.</summary>
public sealed class PresentationInput
{
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public PresentationAccess Access { get; set; }

    /// <summary>Group of a closed presentation.</summary>
    public AnnouncementAudience? Audience { get; set; }
    public string? TargetId { get; set; }
    public Rank? MinRank { get; set; }

    /// <summary>Invited agents of a private presentation; ignored otherwise.</summary>
    public List<string> InviteIds { get; set; } = [];
}

/// <summary>What all slides of a presentation look and move like, unless one says otherwise.</summary>
public sealed record DeckDesign(
    SlideTone Tone = SlideTone.Black,
    SlideTypeface Typeface = SlideTypeface.Strong,
    SlideTransition Transition = SlideTransition.Dots,
    SlideTempo Tempo = SlideTempo.Normal)
{
    public static DeckDesign Of(Presentation presentation)
        => new(presentation.Tone, presentation.Typeface, presentation.Transition, presentation.Tempo);

    /// <summary>Every value is one the site knows.</summary>
    public bool IsKnown => Enum.IsDefined(Tone) && Enum.IsDefined(Typeface) && Enum.IsDefined(Transition) && Enum.IsDefined(Tempo);

    public void ApplyTo(Presentation presentation)
        => (presentation.Tone, presentation.Typeface, presentation.Transition, presentation.Tempo) = (Tone, Typeface, Transition, Tempo);
}

/// <summary>The editable part of one slide.</summary>
public sealed class SlideInput
{
    public SlideLayout Layout { get; set; }
    public string? Title { get; set; }
    public string? BodyHtml { get; set; }
    public string? Notes { get; set; }
    public SlideTone? Tone { get; set; }
    public SlideTransition? Transition { get; set; }
    public SlideAlignment Alignment { get; set; }
    public SlideBuild Build { get; set; }
    public bool Backdrop { get; set; }

    /// <summary>Every chosen value is one the site knows.</summary>
    public bool IsKnown => (Tone is not { } tone || Enum.IsDefined(tone)) && (Transition is not { } way || Enum.IsDefined(way))
        && Enum.IsDefined(Alignment) && Enum.IsDefined(Build);
}

/// <summary>One presentation in a list.</summary>
public sealed record PresentationListItem(
    string Id,
    string Title,
    string? Description,
    PresentationAccess Access,
    string AccessLabel,
    string OwnerId,
    string OwnerCodename,
    int SlideCount,
    DateTime UpdatedAt);

/// <summary>The first slide of a presentation as a list shows it.</summary>
/// <param name="Text">Its text, one line per paragraph.</param>
/// <param name="ImageId">Its picture, only where the layout shows one.</param>
public sealed record PresentationCover(string PresentationId, SlideLayout Layout, string? Title, string? Text, string? ImageId);

/// <summary>A presentation with its slides in order, for viewing, presenting and editing.</summary>
/// <param name="MayManage">Owner or leadership with write access: may edit, delete and present.</param>
/// <param name="Files">The Google Slides decks imported into it, oldest first.</param>
/// <param name="LiveInviteOnly">The viewer only watches the running session by invitation: slides without notes,
/// and nothing about owner, audience, invites or imports.</param>
public sealed record PresentationView(
    Presentation Presentation,
    IReadOnlyList<PresentationSlide> Slides,
    IReadOnlyList<string> InviteIds,
    string OwnerCodename,
    string AccessLabel,
    bool MayManage,
    IReadOnlyList<PresentationFileItem> Files,
    bool LiveInviteOnly = false);

/// <summary>The stored PDF of an imported deck, for the file endpoint.</summary>
/// <param name="Revision">Counts the refreshes; a request for another revision gets nothing.</param>
public sealed record PresentationPdfAccess(string FileNameSaved, int Revision, DateTime ImportedAt);

/// <summary>One imported Google Slides deck of a presentation.</summary>
/// <param name="SourceId">Google file id of a deck that came by link or sign-in; a refresh reads that file.</param>
/// <param name="SlideCount">Slides of the presentation that show one of its pages.</param>
public sealed record PresentationFileItem(
    string Id,
    string Title,
    int PageCount,
    ImportSourceKind SourceKind,
    string? SourceId,
    DateTime ImportedAt,
    string ImportedByCodename,
    int SlideCount,
    string? ImportedById = null);
