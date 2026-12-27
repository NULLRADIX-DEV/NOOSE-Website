namespace NOOSE_Website.Models.People;

/// <summary>A look being built next to the stored one; nothing changes there before it is saved.</summary>
public sealed class LookDraft
{
    private PersonLook _stored = new();

    /// <summary>The look as chosen so far.</summary>
    public PersonLook Look { get; private set; } = new();

    /// <summary>The draft differs from the stored look.</summary>
    public bool Dirty => Look.ToJson() != _stored.ToJson();

    /// <summary>The draft in words, and what a picture still needs.</summary>
    public string Sentence
    {
        get
        {
            var words = Look.Describe();
            return words.Length == 0 ? "Noch keine Angabe."
                : Look.Drawable ? $"{words}."
                : $"{words}. Für ein Bild fehlt noch die Frisur oder eine Kopfbedeckung.";
        }
    }

    /// <summary>Starts over from a stored look.</summary>
    public void Load(PersonLook? stored)
    {
        _stored = stored ?? new PersonLook();
        Look = _stored;
    }

    /// <summary>Takes a newer stored look; own choices stay.</summary>
    public void Follow(PersonLook? stored)
    {
        var edited = Dirty;
        _stored = stored ?? new PersonLook();
        if (!edited)
        {
            Look = _stored;
        }
    }

    /// <summary>One part; null is "Keine Angabe".</summary>
    public void Choose(string part, string? key) => Look = Look.With(part, key);

    /// <summary>One mark on or off.</summary>
    public void Mark(string key, bool on) => Look = Look.WithMark(key, on);

    /// <summary>"Alles zurücksetzen": every part open.</summary>
    public void Clear() => Look = new PersonLook();

    /// <summary>"Abbrechen": back to the stored look.</summary>
    public void Revert() => Look = _stored;
}
