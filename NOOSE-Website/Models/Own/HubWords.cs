using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Navigation;

namespace NOOSE_Website.Models.Own;

/// <summary>The overview page of an area: its question and its picture.</summary>
public static class HubWords
{
    public static string Question(NavArea area) => area switch
    {
        NavArea.Akten => "Wen oder was suchst du?",
        NavArea.Ermittlung => "Woran arbeiten wir?",
        NavArea.Analyse => "Was sagen die Zahlen?",
        NavArea.Dienststelle => "Was ist im Haus los?",
        NavArea.Leitung => "Was musst du regeln?",
        _ => NavAreaCatalog.Name(area),
    };

    public static Scene Picture(NavArea area) => Scenes.Scenes.Figure(area switch
    {
        NavArea.Akten => "klammer",
        NavArea.Ermittlung => "lupe",
        NavArea.Analyse => "auge",
        NavArea.Dienststelle => "schild",
        NavArea.Leitung => "unterschrift",
        _ => "knoten",
    });
}
