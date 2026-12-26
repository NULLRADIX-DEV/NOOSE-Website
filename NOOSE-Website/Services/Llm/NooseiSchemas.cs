using System.Text.Json;

namespace NOOSE_Website.Services;

/// <summary>The fixed answer shapes NOOSEI must satisfy. Parsed once; bump the version when a shape changes.</summary>
public static class NooseiSchemas
{
    /// <summary>Generation of <see cref="Kurzbrief"/>; part of the brief content hash, so a change invalidates every cached brief.</summary>
    public const int KurzbriefVersion = 1;

    public const string KurzbriefName = "noose_kurzbrief";

    private const string KurzbriefJson = """
        {
          "type": "object",
          "additionalProperties": false,
          "required": ["tldr", "kernpunkte", "einstufung_bewertung", "verbindungen", "verlauf", "offene_punkte", "risiko"],
          "properties": {
            "tldr": {
              "type": "string",
              "description": "Zwei bis drei Sätze mit der Kernaussage der Akte."
            },
            "kernpunkte": {
              "type": "array",
              "description": "Die wichtigsten Fakten, je einer pro Eintrag, ohne Wiederholung des TL;DR.",
              "items": { "type": "string" }
            },
            "einstufung_bewertung": {
              "type": "string",
              "description": "Passt die vergebene Einstufung zur Aktenlage? Kurze Begründung, keine Empfehlung."
            },
            "verbindungen": {
              "type": "array",
              "description": "Wichtige Verbindungen zu anderen Akten, nur solche, die im Kontext stehen. Dazu zählen Zugehörigkeiten (Fraktion, Personengruppe, Partei — mit Rang bzw. Rolle und Leitung), Beziehungen zwischen Personen und gesetzte Verknüpfungen.",
              "items": {
                "type": "object",
                "additionalProperties": false,
                "required": ["wer", "art", "relevanz"],
                "properties": {
                  "wer": { "type": "string", "description": "Name oder Bezeichnung, genau wie im Kontext." },
                  "art": { "type": "string", "description": "Art der Verbindung, z. B. Mitglied, Kontakt, Konflikt." },
                  "relevanz": { "type": "string", "description": "Warum diese Verbindung zählt." }
                }
              }
            },
            "verlauf": {
              "type": "array",
              "description": "Ereignisse in zeitlicher Reihenfolge, älteste zuerst.",
              "items": {
                "type": "object",
                "additionalProperties": false,
                "required": ["wann", "was"],
                "properties": {
                  "wann": { "type": "string", "description": "Datum wie im Kontext angegeben; leer lassen, wenn unbekannt." },
                  "was": { "type": "string" }
                }
              }
            },
            "offene_punkte": {
              "type": "array",
              "description": "Was die Akte offen lässt: fehlende Angaben, ungeklärte Widersprüche.",
              "items": { "type": "string" }
            },
            "risiko": {
              "type": "object",
              "additionalProperties": false,
              "required": ["stufe", "begruendung"],
              "properties": {
                "stufe": { "type": "string", "enum": ["niedrig", "mittel", "hoch"] },
                "begruendung": { "type": "string", "description": "Kurze Begründung, ausschließlich aus den gelieferten Fakten." }
              }
            }
          }
        }
        """;

    /// <summary>Parsed once at first use; a JsonElement keeps its own document alive.</summary>
    public static JsonElement Kurzbrief { get; } = JsonDocument.Parse(KurzbriefJson).RootElement.Clone();

    /// <summary>The schema as text, for the prompt-only rung of the fallback ladder.</summary>
    public static string KurzbriefText => KurzbriefJson;

    public const string InventarName = "noose_inventar";

    private const string InventarJson = """
        {
          "type": "object",
          "additionalProperties": false,
          "required": ["inventare"],
          "properties": {
            "inventare": {
              "type": "array",
              "description": "Ein Eintrag je Inventar, nicht je Bild. Leer, wenn kein Inventar zu sehen ist.",
              "items": {
                "type": "object",
                "additionalProperties": false,
                "required": ["titel", "gesamtzahl", "gesamtgewicht_kg", "bargeld", "schwarzgeld", "kacheln"],
                "properties": {
                  "titel": { "type": ["string", "null"], "description": "Überschrift wie angezeigt, mit dem Text in Klammern." },
                  "gesamtzahl": { "type": ["integer", "null"], "description": "Angezeigte Zahl bei GEGENSTÄNDE, nicht selbst gerechnet." },
                  "gesamtgewicht_kg": { "type": ["number", "null"], "description": "Angezeigtes aktuelles Gewicht, nicht die Kapazität." },
                  "bargeld": { "type": ["integer", "null"], "description": "Angezeigter Betrag bei BARGELD." },
                  "schwarzgeld": { "type": ["integer", "null"], "description": "Angezeigter Betrag bei SCHWARZGELD." },
                  "kacheln": {
                    "type": "array",
                    "description": "Jede Kachel einzeln, in der Reihenfolge des Bildes.",
                    "items": {
                      "type": "object",
                      "additionalProperties": false,
                      "required": ["name", "katalogname", "menge", "gewicht_kg"],
                      "properties": {
                        "name": { "type": "string", "description": "Name wie auf der Kachel." },
                        "katalogname": { "type": ["string", "null"], "description": "Passender Name wörtlich aus dem Katalog, sonst null." },
                        "menge": { "type": ["integer", "null"], "description": "Menge unten links, null wenn nicht sicher lesbar." },
                        "gewicht_kg": { "type": ["number", "null"], "description": "Gewicht unten rechts, null wenn nicht sicher lesbar." }
                      }
                    }
                  }
                }
              }
            }
          }
        }
        """;

    /// <summary>Tiles read from inventory screenshots.</summary>
    public static JsonElement Inventar { get; } = JsonDocument.Parse(InventarJson).RootElement.Clone();
}
