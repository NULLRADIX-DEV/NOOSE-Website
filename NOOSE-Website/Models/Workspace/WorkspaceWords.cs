using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Services.Administration;

namespace NOOSE_Website.Models.Workspace;

/// <summary>What each page of the Administration workspace asks.</summary>
public static class WorkspaceWords
{
    /// <summary>The question of a section, by its slug.</summary>
    public static string Question(string slug) => slug switch
    {
        "" => "Was ist gerade offen?",
        "informationen" => "Wie arbeitet die Administration?",
        AdministrationChatRules.Slug => "Was gibt es zu besprechen?",
        "agents" => "Wer gehört dazu?",
        "beziehungen" => "Wer steht sich nahe?",
        "sicherheitspruefungen" => "Wer wird gerade überprüft?",
        "beurteilungen" => "Wer braucht eine Beurteilung?",
        "befoerderungen" => "Wer soll aufsteigen?",
        "versetzungen" => "Wer soll wechseln?",
        "auszeichnungen" => "Wer verdient eine Ehrung?",
        "dienstzeugnisse" => "Wer hat ein Zeugnis?",
        "schusswaffengebrauch" => "Wer hat geschossen?",
        "ermittlungsverfahren" => "Gegen wen läuft etwas?",
        "verfuegungen" => "Wie ging es aus?",
        "presse" => "Was geben wir bekannt?",
        "parlament" => "Was fragt das Parlament?",
        "buergertickets" => "Wer braucht eine Antwort?",
        "zeitstrahl" => "Was ist hier passiert?",
        "wiedervorlagen" => "Woran willst du erinnert werden?",
        "kommentare" => "Was sollen alle wissen?",
        _ => "Was suchst du?",
    };

    /// <summary>"Ein Antrag wartet." and "Drei Anträge warten."</summary>
    public static string Waiting(int count, string one, string many)
        => $"{NumberWords.Start(NumberWords.Count(count, one, many))} {NumberWords.Verb(count, "wartet", "warten")}";
}
