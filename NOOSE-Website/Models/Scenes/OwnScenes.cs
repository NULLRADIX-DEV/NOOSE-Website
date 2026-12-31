using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Scenes;

/// <summary>Pictures of the personal pages: a bell with what is new, a word out of dots.</summary>
public static class OwnScenes
{
    /// <summary>Balls around the bell; the page says the number.</summary>
    public const int BallLimit = 24;

    /// <summary>The bell rings while something is unread, each notice is a ball around it.</summary>
    public static Scene Bell(int unread)
        => Draw("laeuten", ("neu", Math.Clamp(unread, 0, BallLimit)));

    /// <summary>A short word or number written with dots, a line of text below it.</summary>
    public static Scene Word(string word, string? below = null)
        => Draw("wort", ("wort", PageText.Cut(word, 10, string.Empty)), ("unten", below));

    private static Scene Draw(string picture, params (string Key, object? Value)[] values)
    {
        var data = new Dictionary<string, object?>(StringComparer.Ordinal) { ["bild"] = picture };
        foreach (var (key, value) in values)
        {
            data[key] = value;
        }
        return new Scene("statistik", data);
    }
}
