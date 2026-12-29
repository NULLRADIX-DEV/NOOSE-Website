using Article = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededArticle;
using Chapter = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededChapter;
using Step = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededStep;

namespace NOOSE_Website.Infrastructure.Handbook.Content;

/// <summary>Chapter two: the records themselves and everything that hangs off them.</summary>
internal static class RecordsChapter
{
    internal static readonly Chapter Chapter = new(
        "kap-akten", "akten-fuehren", "Akten führen",
        "Personen, Fraktionen, Einstufungen, Freigabestufen, Verknüpfungen und der Papierkorb.", "FolderShared",
        [
            new Article("art-personenakte", "personenakte", "Die Personenakte",
                "Die wichtigste Akte der Behörde und wie sie aufgebaut ist.",
                """
                <p>Zu jeder Person, mit der das FIB zu tun hat, gibt es <strong>genau eine Akte</strong>.
                Alles, was über sie bekannt ist, läuft dort zusammen: Vernehmungen, Observationen, Fotos,
                Fraktionszugehörigkeit, Fahndung, Notizen.</p>
                <p>Eine neue Akte legst du unter <em>Akten</em>, <em>Personen-Akten</em>, mit <em>Neue Person</em> an. Pflicht ist nur
                der Name. Das <strong>Aktenzeichen</strong>, die feste Nummer der Akte, vergibt das System selbst.</p>
                <p>Die Akte beginnt mit dem <em>Überblick</em>: ein Satz zur Person, die wichtigsten Angaben und darunter die Reiter
                <em>Zuletzt passiert</em>, <em>Zu tun</em>, <em>Umfeld</em>, <em>Unterlagen</em> und <em>Steckbrief</em>. Links stehen die <strong>Abschnitte</strong>, geordnet in <em>Steckbrief</em>, <em>Gefahr</em>,
                <em>Umfeld</em>, <em>Orte</em>, <em>Verlauf</em> und <em>Unterlagen</em>. Du siehst nur die Abschnitte, für die deine
                Rechte reichen. Mit <em>In dieser Akte suchen</em> findest du ein Wort in allen Abschnitten. Unter dem Überblick stehen
                <em>Eintrag schreiben</em> für eine Notiz und <em>Mehr</em> für alles andere, etwa <em>Bearbeiten</em>,
                <em>Drucken</em> oder <em>Akte folgen</em>.</p>
                <p>Der <em>Zeitstrahl</em> unter <em>Verlauf</em> zeigt zuerst die neuesten Einträge, mit <em>Mehr laden</em> folgen
                die nächsten.</p>
                <p>Fotos kommen über <em>Fotos hochladen</em> in die Galerie oder direkt aus der
                <strong>Zwischenablage</strong>: Knopf <em>Bild einfügen</em> oder <strong>Strg+V</strong>, solange
                du nicht in einem Textfeld stehst. So landet ein Screenshot ohne Umweg über eine Datei in der Akte.
                Das geht genauso in den Galerien von Fraktionen, Personengruppen und Parteien und bei
                den Bildern unter <em>Quellen</em>. Sind auf einer Seite mehrere davon zu sehen, nimmt
                Strg+V die, in die du zuletzt geklickt hast, sonst die oberste.</p>
                <p>Lege lieber <strong>eine</strong> Akte gut an als drei halbe. Wenn du unsicher bist, ob es
                die Person schon gibt, such zuerst. Die Suche findet auch ähnlich klingende Schreibweisen.</p>
                <p>Die Seite passt beim Anlegen zusätzlich auf. Gibt es schon eine Akte mit
                <strong>gleichem Namen</strong>, einem Namen, der <strong>gleich klingt</strong> oder nur
                <strong>vertippt</strong> ist, oder mit derselben <strong>Telefonnummer</strong>, fragt sie vor dem
                Speichern nach, auch über die Aliase und archivierte Akten. Ein Klick auf einen Treffer öffnet ihn
                in einem neuen Tab, deine Eingaben bleiben stehen. Ist es dieselbe Person, brichst du ab; sonst
                legst du mit <em>Trotzdem anlegen</em> an. Dieselbe Frage kommt, wenn du eine neue Person direkt
                als Mitglied einer Fraktion, Gruppe oder Partei einträgst.</p>
                <p>Ist es doch passiert, führt die <strong>Führung</strong> zwei Akten zusammen: bei den
                <em>Personen-Akten</em> links unter <em>Zusammenführen</em> oder direkt aus den <em>Ermittlungshinweisen</em> unter <em>Analyse</em>.
                Alles aus der doppelten Akte wandert in die bleibende: Doks, Observationen, Fotos, Steckbrief,
                Verknüpfungen, Notizen, Mitgliedschaften und Verlauf. Die doppelte landet im Papierkorb, ihr Name
                bleibt als Alias stehen. Einstufung und Lebensstatus der bleibenden Akte ändern sich dabei
                nicht. Bei der Freigabestufe gilt die strengere der beiden, nur Offen und FAP ergeben zusammen Offen. Sind beide eingestuft, aber auf
                verschiedenen Stufen, wird daraus EAP, bis das Board die Stufe neu setzt.</p>
                """,
                DiagramKey: "personenakte",
                NavKey: "personen",
                Steps:
                [
                    new Step("Search", "Zuerst suchen",
                        "Tippe den Namen in die Suche. Vielleicht gibt es die Akte längst. Eine zweite Akte zur selben Person ist der häufigste Fehler."),
                    new Step("PersonAdd", "Akte anlegen",
                        "Bei den Personen-Akten auf „Neue Person“. Der Name reicht, alles andere kannst du später ergänzen. Warnt die Seite vor einer Dublette, sieh dir den Treffer erst an."),
                    new Step("ContactPage", "Steckbrief füllen",
                        "Aliase, Telefonnummer, Fahrzeuge, Waffen: Das ist der Teil, den andere am häufigsten brauchen."),
                    new Step("Shield", "Einstufung setzen",
                        "Erst wenn es einen Anlass gibt. Eine Einstufung ohne Grund verzerrt später jede Auswertung."),
                    new Step("Link", "Verknüpfen",
                        "Fraktion, Vorgang, andere Personen. Eine Akte ohne Verbindungen ist eine Sackgasse."),
                ]),

            new Article("art-steckbrief", "steckbrief", "Der Steckbrief",
                "Aliase, Telefon, Fahrzeuge, Waffen: die Merkmale, nach denen gesucht wird.",
                """
                <p>Zum <strong>Steckbrief</strong> gehören in der Personenakte die Abschnitte <em>Angaben</em>, <em>Aussehen</em>,
                <em>Fotos</em> und <em>Zusatzfelder</em>. Unter <em>Angaben</em> stehen die harten Merkmale: Aliase und Spitznamen,
                Telefonnummer, Fahrzeuge mit Kennzeichen und bekannte Waffen. Orte stehen im Abschnitt <em>Bekannte Orte</em>.</p>
                <p>Diese Felder sind kein Beiwerk. Nach genau diesen Angaben wird gesucht, wenn jemand nur ein
                Kennzeichen oder einen Spitznamen hat. Ein eingetragenes Alias findet die Akte auch dann, wenn
                niemand den echten Namen kennt.</p>
                <p>Trag ein, was du <strong>belegen</strong> kannst, und hänge den Beleg als Quelle an. Eine
                Vermutung gehört in eine Notiz, nicht in den Steckbrief.</p>
                <p>Ist das <strong>Bearbeiten direkt in der Akte</strong> eingeschaltet, klickst du in der Akte einer Person,
                Fraktion, Personengruppe, Partei, Route, Operation oder eines Vorgangs auf eine Angabe. Ein kleines Fenster geht auf,
                du änderst sie und klickst auf <em>Speichern</em>. Eine neue Angabe zu einer Person legst du mit <em>Angabe
                hinzufügen</em> an. Hat ein Kollege dasselbe inzwischen geändert, wird nichts still überschrieben: Das Fenster sagt es
                dir, und erst wenn du noch einmal speicherst, gilt deine Änderung.</p>
                """),

            new Article("art-aktenzeichen", "aktenzeichen", "Aktenzeichen",
                "Woher die Nummer kommt und wozu sie gut ist.",
                """
                <p>Jede Akte bekommt beim Anlegen ein <strong>Aktenzeichen</strong>, eine feste,
                menschenlesbare Nummer wie <em>FIB-P-2026-0001</em>. Sie besteht aus der Behörde, einem
                Buchstaben für die Aktenart, dem Jahr und einer laufenden Nummer.</p>
                <p>Das Aktenzeichen vergibt das System selbst und es ändert sich nie. Genau deshalb ist es das
                Richtige, wenn du im Funk, in einem Bericht oder gegenüber einer Partnerbehörde eine bestimmte
                Akte benennen willst: Namen sind mehrdeutig, Aktenzeichen nicht.</p>
                """),

            new Article("art-einstufung", "einstufung", "Einstufungen",
                "Prüffall, Verdachtsfall, gesichert staatsgefährdend und was daran hängt.",
                """
                <p>Die <strong>Einstufung</strong> sagt, wie ernst die Behörde eine Person oder Fraktion nimmt.
                Es gibt drei Stufen, und sie bauen aufeinander auf:</p>
                <ul>
                <li><strong>Prüffall</strong>: Es gibt Anhaltspunkte, mehr nicht. Wir schauen hin.</li>
                <li><strong>Verdachtsfall</strong>: Der Verdacht ist belegt genug, um aktiv zu ermitteln.</li>
                <li><strong>Gesichert staatsgefährdend</strong>: die höchste Stufe. Die Bewertung ist
                abgeschlossen.</li>
                </ul>
                <p>Eine Einstufung zu setzen ist eine <strong>Entscheidung</strong>, keine Notiz. Jede Änderung
                wird mit Begründung und Datum festgehalten und ist im Abschnitt <em>Einstufung</em> als
                Verlauf nachlesbar. Die höchste Stufe darf erst ab Senior Special Agent vergeben werden. Wer
                eine Einstufung <strong>herabsetzt</strong>, muss das begründen, mehr dazu unter
                <em>Begründungspflicht</em>.</p>
                <p>Die Einstufung hebt außerdem den <strong>Bedrohungs-Score</strong> auf einen festen Sockel.
                Eine leichtfertige Einstufung färbt also die ganze Lageübersicht ein.</p>
                """,
                DiagramKey: "einstufung"),

            new Article("art-verschlusssachen", "verschlusssachen", "Freigabestufen",
                "Neun Stufen von Offen bis SAP: wer eine Akte lesen darf und wer die Stufe setzt.",
                """
                <p>Die <strong>Freigabestufe</strong> bestimmt, wer eine Akte lesen darf. Es gibt sie an Personen,
                Fraktionen, Personengruppen, Parteien, Operationen, Vorgängen, Routen, Dokumenten und Dateien der
                Bibliothek. Eine neue Akte steht auf <em>FAP</em>, es sei denn, eine automatische Freigabe für
                Partnerbehörden trifft sie, dann steht sie auf <em>Offen</em>. Die neun Stufen und ihre Leser:</p>
                <ul>
                <li><strong>Offen</strong>: alle Agenten des FIB. Nur offene Akten sehen
                Partnerbehörden und die Öffentlichkeit.</li>
                <li><strong>FAP</strong> (Federal Access Program): alle Agenten des FIB, nie Partnerbehörden oder
                die Öffentlichkeit. Das ist der Normalfall.</li>
                <li><strong>EAP</strong> (Executive Access Program): das Board of Directors.</li>
                <li><strong>RAP</strong> (Rescue Access Program): das HRT und Agenten, denen RAP einzeln vergeben
                wurde.</li>
                <li><strong>AAP</strong> (Administrative Access Program): die Administration Division und Agenten,
                denen AAP einzeln vergeben wurde.</li>
                <li><strong>SAP</strong> (Special Access Program): nur die Agenten auf der SAP-Liste der Akte.</li>
                <li><strong>DOA intern</strong>, <strong>GIU intern</strong> und <strong>CIU intern</strong>: die
                Mitglieder des Departments.</li>
                </ul>
                <p>Das Board, Admins und die Nur-Lese-Aufsicht lesen jede Stufe. Für Section Chief und Deputy
                Section Chief gilt das nicht: Sie lesen eine Stufe über FAP nur, wenn sie selbst dazugehören. Solche
                Akten heißen auf der Seite <strong>eingestuft</strong>. In den Listen steht meist die Stufe dabei, sobald eine
                Akte nicht offen ist.</p>
                <p><strong>Wer die Stufe setzt:</strong> Offen und FAP setzt jeder mit Schreibrecht. RAP, AAP und die
                Stufe eines Departments setzt, wer sie selbst liest. SAP geht ab Deputy Section Chief, EAP nur im
                Board. Admins setzen jede Stufe. Du änderst sie beim Bearbeiten, in vielen Akten auch unter <em>Mehr</em> mit
                <em>Freigabestufe ändern</em>. Angeboten wird dir nur, was du setzen darfst.</p>
                <p><strong>Wenn eine FAP-Akte nach außen geht:</strong> Gibst du sie für Partner frei, schreibst sie
                öffentlich aus oder beantragst in einer Ermittlung eine Anordnung gegen die Person, wird sie auf
                <em>Offen</em> gestuft. Die Seite fragt dich vorher und schreibt den Grund in den Verlauf. Endet die
                Freigabe, bleibt die Akte offen, bis jemand sie umstuft. Eingestufte Akten gehen nie nach außen.</p>
                <p><strong>Die SAP-Liste:</strong> Bei SAP wählst du gleich die Agenten aus, du selbst kommst
                automatisch dazu. Die Liste steht oben auf der Akte. Wer auf ihr steht und schreiben darf, ändert sie
                mit <em>Liste ändern</em>, ebenso das Board und Admins. Mindestens ein aktiver Agent muss darauf
                bleiben. Nimmst du dich selbst herunter, verlierst du den Zugriff, die Seite fragt vorher nach.
                Bekommt die Akte eine andere Stufe, wird die Liste gelöscht.</p>
                <p>Die Stufe gilt <strong>überall</strong>. Doks, Observationen, Fotos, Notizen und Quellen
                folgen ihrer Akte. Was du nicht lesen darfst, fehlt in Listen, Suche, Statistik und bei FIBI. Wo eine
                andere Akte darauf verweist, steht höchstens <em>nicht sichtbare Akte</em>. In Discord-Kanälen
                erscheinen nur offene Akten und FAP. In den Listen filterst du unter
                <em>Genauer filtern</em> mit <em>Freigabe</em> nach der Stufe.</p>
                <p>Eine strenge Stufe macht eine Akte nicht besser. Was niemand findet, hilft auch niemandem. Stufe
                nur ein, wenn du den Grund nennen kannst. Wer eine Stufe so ändert, dass jemand Neues mitlesen darf,
                muss einen Grund angeben.</p>
                <p>Taskforces, Funkkanäle und Einsatzalarme haben keine Freigabestufe, sondern den Schalter
                <strong>Verschlusssache</strong>. Eine Taskforce unter Verschluss sehen ihre Mitglieder und die Führung,
                einen Funkkanal nur die Führung, einen Einsatzalarm das HRT und die Führung.</p>
                """,
                """
                <p>Alle Stufen außer Offen stehen der Sicherheitsfreigabe 5 („Top Secret“) gleich. Wer Inhalte daraus
                weitergibt, riskiert eine Disziplinarmaßnahme nach § 24 Landesbeamtengesetz und Strafe nach § 86 StGB.
                Den Wortlaut regelt die <em>Dienstverordnung</em> (unter <em>Hilfe</em>).</p>
                """,
                DiagramKey: "vs-stufen"),

            new Article("art-begruendungspflicht", "begruendungspflicht", "Begründungspflicht",
                "Vier Änderungen an einer Akte gehen nur mit einem Grund.",
                """
                <p>Manche Änderungen sind nicht nur eine Korrektur, sondern eine <strong>Entscheidung</strong>,
                die später jemand nachvollziehen muss. Vier davon verlangen deshalb einen Grund:</p>
                <ul>
                <li>eine <strong>Einstufung herabsetzen</strong>, etwa vom Verdachtsfall zum Prüffall oder
                zurück auf <em>Unbekannt</em>,</li>
                <li>eine <strong>Freigabestufe lockern</strong>, von FAP auf Offen oder von einer eingestuften Akte
                auf eine andere Stufe als EAP, zum Beispiel von <em>EAP</em> auf <em>RAP</em>. Dasselbe gilt, wenn du
                die Verschlusssache einer Taskforce aufhebst,</li>
                <li>eine <strong>Akte löschen</strong>: Person, Fraktion, Personengruppe, Partei, Vorgang,
                Operation oder Taskforce,</li>
                <li>eine <strong>Fahndung aufheben</strong>, die an der Personenakte ausgeschrieben ist.</li>
                </ul>
                <p>Die Seite fragt dich dann in einem Fenster nach dem Grund. Ohne Grund wird nichts geändert.
                Bei der Einstufung schreibst du ihn wie gewohnt in das Feld <em>Begründung</em>.</p>
                <p>Der Grund steht danach als eigene Zeile <em>Begründung</em> im <strong>Zeitstrahl</strong>
                der Akte und im Änderungsprotokoll unter <em>Nachweis</em>, direkt neben der Änderung, die er
                erklärt. Partnerbehörden sehen den Grund nicht, auch nicht im Verlauf der Einstufung.</p>
                <p>Eine offene Akte oder eine FAP-Akte strenger einstufen, die Einstufung heraufsetzen oder zur
                Fahndung ausschreiben braucht keinen eigenen Grund. Eine öffentliche Ausschreibung zurückzuziehen verlangt ohnehin einen Grund.</p>
                """,
                """
                <p>Die Dienstaufsicht fragt bei einer Herabstufung nicht „was“, sondern „warum“. Schreib den Grund
                so, dass ihn jemand versteht, der die Akte nicht kennt: „Hinweise haben sich nicht bestätigt,
                siehe Dok vom 12.10.“ hilft, „erledigt“ hilft niemandem.</p>
                """),

            new Article("art-fraktionen", "fraktionen", "Fraktionen",
                "Die Akte einer organisierten Gruppe: Mitglieder, Ränge, Bestände, Beziehungen.",
                """
                <p>Eine <strong>Fraktion</strong> ist eine organisierte Gruppe mit eigener Struktur: Ränge, Führung, oft ein
                Anwesen. Ihre Akte funktioniert wie eine Personenakte mit Überblick und Abschnitten links, darunter
                <em>Mitglieder</em>, <em>Bestände</em>, <em>Einsätze</em> und <em>Beziehungen</em>. Du findest sie unter <em>Akten</em>,
                <em>Organisationen</em>.</p>
                <p>Mitglieder werden mit ihrer Personenakte verknüpft, nicht als Namen eingetippt. Dadurch
                sieht man von beiden Seiten dasselbe: die Person zeigt ihre Fraktion, die Fraktion ihre
                Mitglieder.</p>
                <p>Beim Hinzufügen lässt sich eine bestehende Person gleich <strong>aus ihrer bisherigen
                Fraktion entfernen</strong>, praktisch beim Wechsel zwischen Gruppierungen. Ohne diese
                Auswahl bleibt sie in beiden Fraktionen. Vor der Bestätigung zeigt die Liste, in welchen
                Fraktionen die Person derzeit steht. Mehrere auf einmal trägst du mit <em>Per Liste hinzufügen</em> ein.</p>
                <p>Jedes Mitglied hat einen <strong>Status</strong>: <em>Bestätigtes Mitglied</em> oder
                <em>Verdacht</em>. Wer nur vermutet wird, kommt als Verdacht in die Akte und rückt in den
                bestätigten Teil, sobald die Mitgliedschaft belegt ist. Das änderst du im <em>Mehr</em> am Eintrag mit
                <em>Bearbeiten</em>. Gibt es
                Verdachtsfälle, teilt sich die Liste in <em>Bestätigte Mitglieder</em> und <em>Verdacht</em>.
                Die Personenakte, der Druck und FIBI markieren den Verdacht ebenfalls. Beim Einfügen mehrerer
                Namen gilt der gewählte Status für alle.</p>
                <p>Für den <em>Stand</em> der Akte zählen vier Bereiche einzeln, sie stehen in den <em>Stammdaten</em>. Wer die
                Mitgliederliste pflegt, erneuert nur den Stand der Mitglieder. Stammdaten anzufassen zählt nicht als „gepflegt“.</p>
                <p>Unter <em>Bestände</em> stehen die <strong>Routen</strong>, die die Fraktion betreibt.
                Jede Route hat eine eigene Akte. Von hier legst du mit <em>Neue Route</em> eine an, die Fraktion ist dann schon
                eingetragen.</p>
                """,
                NavKey: "fraktionen"),

            new Article("art-personengruppen", "personengruppen", "Personengruppen",
                "Der lose Zusammenschluss und warum er im Zweifel die richtige Wahl ist.",
                """
                <p>Eine <strong>Personengruppe</strong> ist ein loser Zusammenschluss ohne feste Struktur: eine Clique, eine Zelle,
                eine Gruppe, die zusammen auftritt, aber keine Ränge kennt. Nimm sie, wenn du Leute zusammenfassen willst, ohne eine
                Organisation zu behaupten, die es nicht gibt.</p>
                <p>Sie hat Mitglieder wie eine Fraktion, aber keine Ränge und keine Bestände. Konflikte und Bündnisse hältst du unter
                <em>Beziehungen</em> fest. Genau das ist ihr Zweck: weniger Behauptung.</p>
                <p>Im Zweifel: Personengruppe. Stellt sich später eine feste Struktur heraus, legst du immer noch eine Fraktionsakte
                an. Eine vorschnelle Fraktionsakte suggeriert eine Struktur, die niemand belegt hat.</p>
                """,
                NavKey: "personengruppen"),

            new Article("art-parteien", "parteien", "Parteien",
                "Die politische Organisation, getrennt von den Fraktionen geführt.",
                """
                <p>Eine <strong>Partei</strong> ist eine politische Organisation mit Mitgliedern. Sie wird getrennt von den Fraktionen
                geführt, weil politische Arbeit anders bewertet wird als organisierte Kriminalität. Du findest sie unter
                <em>Akten</em>, <em>Organisationen</em>.</p>
                <p>Die Akte funktioniert wie die einer Personengruppe: Mitglieder werden mit ihrer Personenakte verknüpft und
                bekommen eine <em>Rolle</em>. Einstufung, Beziehungen und Notizen sind wie überall.</p>
                """,
                NavKey: "parteien"),

            new Article("art-drogenrouten", "drogenrouten", "Routen",
                "Die Route als eigene Akte: Stationen mit Beweisbildern, Beteiligte und die Fraktion dahinter.",
                """
                <p>Eine <strong>Route</strong> hat eine eigene Akte. Darin hältst du fest, wie Drogen, Schwarzgeld,
                Waffen oder andere Ware laufen, was ihr belegt habt und wer daran beteiligt ist. Was über die
                Route läuft, steht im Feld <em>Ware</em>.</p>
                <p>Den Verlauf legst du unter <em>Beweisbilder</em> als Stationen an, in der Reihenfolge der
                Route, zum Beispiel Sammeln, Verarbeiten, Verkauf. Jede Station hat einen Ort, eine Beschreibung
                und eigene Beweisbilder. Im <em>Mehr</em> eines Bildes machst du es mit <em>Als Titelbild setzen</em> zum
                Titelbild der Akte. Entfernst du
                eine Station, bleiben ihre Bilder unter „Ohne Station“ erhalten. Dort stehen auch ältere Fotos,
                die noch zu keiner Station gehören.</p>
                <p>Unter <em>Aktivität</em> trägst du mit <em>Sichtung eintragen</em> ein, wie viele Personen gerade auf
                der Route oder an einer Station sind. Auch eine 0 zählt, wenn niemand da war. Die Akte zeigt daraus
                Durchschnitt, Höchstwert, Verlauf und Stoßzeiten. Den Vergleich aller Routen findest du in der
                Statistik unter <em>Routen</em>. Ändern und löschen kann eine Sichtung nur, wer sie eingetragen hat,
                oder die Führung. Partnerbehörden sehen Sichtungen nie.</p>
                <p>Personen, die an der Route beteiligt sind, verknüpfst du mit ihrer Personenakte und gibst
                ihnen eine Rolle wie Fahrer oder Verkäufer.</p>
                <p>Eine Route gehört <strong>höchstens einer Fraktion</strong>. Solange unklar ist, wer sie
                betreibt, bleibt das Feld leer. Du änderst sie über <em>Bearbeiten</em>. Wechselt die Route zu einer anderen Fraktion, fragt die Seite
                vor dem Speichern nach, und beide Fraktionsakten vermerken den Wechsel in ihrem Verlauf. Die
                Fraktionsakte zeigt ihre Routen unter <em>Bestände</em>, und jede aktive Route zählt in den
                Bedrohungswert der Fraktion.</p>
                <p>Jede Route gibt es nur einmal. Groß- und Kleinschreibung zählen dabei nicht, „Kokain Nord“
                und „kokain nord“ sind dieselbe Route. Eine archivierte Route gibt ihren Namen frei; holst du
                sie zurück, während eine andere Akte den Namen trägt, lehnt die Seite das ab.</p>
                <p>Jede Route hat <strong>eine Kategorie</strong>, zum Beispiel Drogen, Schwarzgeld oder Waffen,
                oder noch keine. Du wählst sie beim Anlegen oder in den <em>Stammdaten</em>. Die Liste steht nach
                Kategorien gegliedert, links zeigst du nur eine davon an. Welche Kategorien es gibt, pflegt die
                Führung in den <em>Einstellungen</em> unter <em>Routen-Kategorien</em>.</p>
                <p>Mit <em>Nach Ware</em> unter <em>Ordnen</em> ordnest du die Liste stattdessen nach dem, was über die Route läuft: Unter
                „Bufo“ stehen alle Bufo-Routen, Routen ohne Ware unter „Ohne Ware“. Die Schreibweise zählt dabei
                nicht, die Überschrift nimmt die, die die meisten Routen tragen.</p>
                """,
                NavKey: "drogenrouten"),

            new Article("art-verknuepfungen", "verknuepfungen", "Akten verknüpfen",
                "Warum eine Verknüpfung immer in beide Richtungen sichtbar ist.",
                """
                <p>Viele Akten haben einen Abschnitt <em>Verknüpfungen</em>. Dort stellst du mit <em>Verknüpfen</em> eine Verbindung zu
                einer anderen Akte her, egal welcher Art: Person zu Fraktion, Vorgang zu Dokument, Operation zu Person. Fraktionen,
                Personengruppen und Parteien halten ihr Verhältnis zueinander unter <em>Beziehungen</em> fest.</p>
                <p>Eine Verknüpfung ist <strong>immer beidseitig</strong>. Du legst sie einmal an, und sie
                erscheint auf beiden Akten. Du musst sie also nie doppelt pflegen, und du kannst dich darauf
                verlassen, dass auf der Gegenseite dasselbe steht.</p>
                <p>Gib jeder Verknüpfung möglichst eine <strong>Bezeichnung</strong> mit, etwa „gehört zu“. Zwischen zwei Personen
                gibt es zusätzlich <em>Beziehung hinzufügen</em> mit <em>Art der Beziehung</em> und Notiz. Eine Verbindung ohne
                Begründung ist in drei Wochen nicht mehr nachvollziehbar.</p>
                """,
                DiagramKey: "verknuepfung"),

            new Article("art-quellen", "quellen", "Quellen anhängen",
                "Der Beleg zur Behauptung: Bild, Datei, Link oder Freitext.",
                """
                <p>Der Abschnitt <em>Quellen</em> nimmt Belege auf: einen Screenshot, ein Dokument, einen Link
                oder ein wörtliches Zitat als Freitext. Du fügst sie mit <em>Quelle hinzufügen</em> an, wählst die Art und schreibst
                eine kurze Beschreibung dazu. Bilder gehen schneller mit <em>Bilder hochladen</em>.</p>
                <p>Die Faustregel dieser Behörde: <strong>was in der Akte steht, soll belegbar sein</strong>.
                Eine Beobachtung ohne Quelle ist ein Gerücht und im Zweifelsfall genau das, was vor Gericht
                zusammenbricht.</p>
                <p>Quellen hängen an der Akte, nicht an dir. Wer die Akte sehen darf, sieht auch die Quellen.
                Verweist eine Quelle auf eine andere Akte, die du nicht lesen darfst, bleibt deren Name verdeckt.</p>
                """),

            new Article("art-kommentare", "kommentare", "Notizen und Erwähnungen",
                "Was du zu einer Akte festhältst und wie du jemanden hinzuziehst.",
                """
                <p>Jede Akte hat einen Abschnitt <em>Notizen</em>. Er ist der richtige Ort für alles, was
                Einschätzung ist und nicht Tatsache: Vermutungen, offene Fragen, Absprachen. Unter jeder Notiz
                stehen Datum und Verfasser. Ändern kannst du nur deine eigenen, auch später noch. Danach steht
                <em>bearbeitet</em> daran, und ein Klick darauf zeigt, was vorher dastand.</p>
                <p>Mit einem <strong>@</strong> ziehst du jemanden dazu. Du bekommst eine Auswahlliste, wählst
                den Agenten, und er bekommt eine Benachrichtigung mit Link auf genau diese Akte. Genauso lässt
                sich eine <strong>andere Akte</strong> erwähnen; sie erscheint dann als anklickbarer Verweis
                mitten im Text.</p>
                <p>Ein Bild kannst du direkt mit <strong>Strg+V</strong> einfügen. Es wird an der Akte
                abgelegt, nicht bei dir. Wer die Akte nicht sehen darf, sieht auch das Bild nicht.</p>
                <p>Du musst die Akte dafür nicht einmal öffnen: die <em>Schnellerfassung</em> unten nimmt unter <em>Notiz</em>
                denselben Text entgegen, hängt ihn an die Akte, die du dort auswählst, und lässt dich auf der Seite stehen, auf der du
                gerade arbeitest. In einer Personenakte geht es auch mit <em>Eintrag schreiben</em>.</p>
                """),

            new Article("art-stichworte", "stichworte-und-zusatzfelder", "Stichworte und Zusatzfelder",
                "Zwei Wege, eine Akte über die vorgesehenen Felder hinaus zu beschreiben.",
                """
                <p><strong>Stichworte</strong> (Tags) sind freie Schlagworte, die du an jede Akte hängen
                kannst. Sie sind dafür da, quer durch den Bestand zu filtern: alle Akten zu einem Einsatz, zu
                einem Stadtteil, zu einem Thema.</p>
                <p>Damit daraus kein Wildwuchs wird, pflegt die Führung die Liste der Stichworte unter
                <em>Einstellungen</em> bei <em>Tags</em>. An der Akte setzt du sie unter <em>Mehr</em> mit <em>Tags ändern</em>. Zwei Stichworte für dieselbe Sache trennen genau die
                Akten, die zusammengehören.</p>
                <p><strong>Zusatzfelder</strong> sind etwas anderes: eigene, von der Führung definierte Felder,
                die an jeder Akte einer Art erscheinen. Sie sind die Antwort auf „wir bräuchten hier noch ein
                Feld für …“, ohne dass die Seite umgebaut werden muss.</p>
                """),

            new Article("art-wiedervorlagen", "wiedervorlagen", "Reminder",
                "Die Erinnerung an einer Akte, damit nichts liegen bleibt.",
                """
                <p>Ein <strong>Reminder</strong> ist eine Erinnerung, die an einer Akte hängt: „am 14. um 18 Uhr
                nochmal prüfen, ob sich die Fraktionslage geändert hat“. Du setzt Tag, Uhrzeit, Text und wer
                zuständig ist. Ohne Uhrzeit gilt er den ganzen Tag.</p>
                <p>Mit einer Uhrzeit wählst du auch, wann die Meldung kommt: <strong>zur Zeit selbst</strong>,
                <strong>10 Minuten</strong>, <strong>1 Stunde</strong> oder <strong>1 Tag vorher</strong>. Unter den Feldern
                steht in einem Satz, wann das ist. Ist der Zeitpunkt schon vorbei, kommt die Meldung sofort.</p>
                <p>Die Meldung bekommen der Zuständige und alle, die der Akte folgen, soweit sie die Akte sehen dürfen:
                unter <em>Meldungen</em>, als Push auf dem Handy und über Discord, so wie jeder es in seinem Profil eingestellt
                hat. Sie kommt einmal. Änderst du Tag, Uhrzeit oder Vorlauf, kommt sie für die neue Zeit noch einmal.</p>
                <p>Alle Reminder, für die du zuständig bist, stehen unter <em>Meine Reminder</em> im Menü hinter deinem Namen oben
                rechts, geordnet nach <strong>Überfällig</strong>, <strong>Heute</strong>, <strong>Morgen</strong> und danach nach Tagen.
                Dort verschiebst du einen mit <em>Einen Tag später</em> oder <em>Eine Woche später</em> oder hakst ihn mit
                <em>Erledigt</em> ab, ohne die Akte zu öffnen. Die Uhrzeit bleibt beim Verschieben gleich. Ist er schon überfällig,
                zählt das Verschieben ab heute: ein Tag später heißt dann morgen.</p>
                <p>Hängt einer deiner Reminder an einer Akte, die du nicht sehen darfst, zählt die Seite ihn
                nur mit, ohne Akte und ohne Notiz. Umhängen kann ihn, wer zur Führung gehört und die Akte lesen
                darf.</p>
                <p>Bleibt ein Reminder sieben Tage überfällig, erfährt die Führung davon, einmal je
                Fälligkeitsdatum. Verschiebst du ihn, beginnt die Frist neu.</p>
                <p>Nutze sie großzügig. Eine Akte, die auf etwas wartet, ohne dass jemand daran erinnert wird,
                wartet für immer.</p>
                """,
                NavKey: "wiedervorlagen"),

            new Article("art-watchlist", "beobachtete-akten", "Beobachtete Akten",
                "Einer Akte folgen und gesagt bekommen, wenn sich etwas ändert.",
                """
                <p>Mit <em>Mehr</em> und dann <em>Akte folgen</em> setzt du eine Akte auf deine <strong>Beobachtungsliste</strong>. Ab
                dann wirst du benachrichtigt, wenn sich an ihr etwas ändert: eine neue Notiz, eine neue Einstufung, ein neues Dok.</p>
                <p>Unter <em>Beobachtete Akten</em> im Menü hinter deinem Namen stehen alle, denen du folgst, die geänderten zuerst.
                Das ist der schnellste Weg zu „was ist bei meinen Sachen passiert, während ich weg war“. Mit <em>Gesehen</em> hakst du
                eine Änderung ab, mit <em>Nicht mehr folgen</em> nimmst du die Akte von der Liste.</p>
                <p>Die Liste ist deine allein. Niemand sieht, welchen Akten du folgst.</p>
                """,
                NavKey: "watchlist"),

            new Article("art-akte-teilen", "akte-in-discord-teilen", "Eine Akte in Discord teilen",
                "Kollegen gezielt auf eine Akte stoßen, ohne die Adresse von Hand zu kopieren.",
                """
                <p>Bei Personen, Fraktionen, Personengruppen, Parteien, Routen, Vorgängen und Operationen findest du unter <em>Mehr</em>
                den Eintrag <em>In Discord teilen</em>. Damit postest du einen kurzen Hinweis auf die Akte in einen Discord-Kanal, den
                die Führung dafür eingerichtet hat. Auch eine gesuchte Person teilst du so, von ihrer Personenakte aus.</p>
                <p>Im Beitrag stehen nur Art, Name und Aktenzeichen der Akte, dein <strong>Hinweis</strong> (ein
                Satz, höchstens 300 Zeichen) und ein Link. Der Link öffnet die Akte erst nach der Anmeldung und
                zeigt jedem Leser nur, was seine Rechte hergeben. Gepingt wird niemand, und dein Name steht nicht im
                Beitrag.</p>
                <p><strong>Teilen lassen sich nur offene Akten und FAP</strong>, auch vom Board. Bei allen anderen
                Freigabestufen steht dort <em>Teilen gesperrt (eingestufte Akte)</em>: in einem Kanal lesen auch Leute mit, die die Akte nicht sehen
                dürfen, und schon der Name kann zu viel sein.</p>
                <p>Teilen darf jeder interne Agent mit Schreibrecht, höchstens fünfmal in zehn Minuten. Jedes Teilen
                steht im Zugriffsprotokoll. Fehlt der Eintrag, hat die Führung noch keinen Kanal eingerichtet oder
                Discord ist ausgeschaltet.</p>
                <p>Die Kanäle legt die Führung in den <em>Einstellungen</em> unter <em>Discord-Kanäle</em> im Teil <em>Akten teilen</em> an, mit
                einem Namen und der Webhook-URL des Discord-Kanals. Eine gespeicherte URL zeigt die Seite danach
                nicht mehr an; wer sie ersetzen will, trägt einfach eine neue ein.</p>
                """,
                Steps:
                [
                    new Step("Send", "Teilen wählen",
                        "Auf der Akte unter „Mehr“ auf „In Discord teilen“. Bei einer eingestuften Akte ist es gesperrt."),
                    new Step("Forum", "Kanal wählen",
                        "Zur Wahl stehen nur die Kanäle, die die Führung eingerichtet hat."),
                    new Step("EditNote", "Hinweis schreiben",
                        "Ein Satz, worauf die Kollegen achten sollen. Er ist freiwillig."),
                ]),

            new Article("art-akten-export", "akten-exportieren", "Listen und Akten herunterladen",
                "Eine Liste als CSV, eine ganze Akte als Dossier und warum beides protokolliert wird.",
                """
                <p>Auf den Listen der <em>Personen</em>, <em>Fraktionen</em>, <em>Personengruppen</em>, <em>Parteien</em>,
                <em>Routen</em>, <em>Vorgänge</em> und <em>Operationen</em> steht neben dem Suchfeld unter <em>Mehr</em> der Eintrag
                <em>CSV herunterladen</em>. Ist er dort der einzige, steht er gleich als Knopf da. Er lädt die Liste <strong>genau so</strong> herunter, wie du sie gerade siehst: mit deinen Filtern,
                in deiner Sortierung, mit den Spalten der Liste. Die Datei öffnest du in Excel oder Google Tabellen. Herunterladen darf
                jeder interne Agent, in der Datei steht nie mehr als auf deinem Bildschirm.</p>
                <p>Die <strong>Führung</strong> und die Nur-Lese-Aufsicht laden außerdem jede dieser Akten als
                <strong>Dossier</strong> herunter,
                auf der Akte unter <em>Mehr</em> mit <em>Dossier herunterladen</em>. Das Dossier ist eine Textdatei (<em>.md</em>) mit allem,
                was die Akte hergibt (Steckbrief, Einstufung, Doks, Verknüpfungen und so weiter), aber nur so weit,
                wie die Rechte dessen reichen, der es herunterlädt. Im Kopf stehen, wer es wann exportiert hat, die
                Freigabestufe, wenn die Akte nicht offen ist, und der Satz, dass es nur mit Freigabe der Führung
                weitergegeben werden darf.</p>
                <p>Jeder Download steht im <strong>Zugriffsprotokoll</strong>: bei einer Liste die Art und die Zahl
                der Zeilen, beim Dossier die Akte. Eine Datei verlässt das Haus und lässt sich nicht zurückholen.
                Lade nur herunter, was du wirklich außerhalb der Seite brauchst. Für alles andere gibt es die
                Druckansicht (<em>Mehr</em>, <em>Drucken</em>) und den Link auf die Akte.</p>
                """,
                Steps:
                [
                    new Step("FilterList", "Liste eingrenzen",
                        "Filter und Sortierung einstellen. Die Datei enthält genau die Zeilen, die du siehst."),
                    new Step("Download", "CSV herunterladen",
                        "Auf der Liste neben dem Suchfeld, meist unter „Mehr“. Jeder Download steht im Zugriffsprotokoll."),
                    new Step("FileDownload", "Dossier (Führung)",
                        "Auf der Akte unter „Mehr“ lädt „Dossier herunterladen“ sie ganz als Textdatei."),
                ]),

            new Article("art-neu-seit-besuch", "neu-seit-besuch", "Was ist neu an dieser Akte?",
                "Was andere eingetragen haben, seit du zuletzt drin warst.",
                """
                <p>Öffnest du eine Akte, die du schon kennst, steht in ihrem Überblick unter <em>Zu tun</em>
                eine Zeile wie <em>„Fünf neue Einträge seit deinem letzten Besuch“</em>. Zeigst du auf die Zeile,
                steht rechts, was es ist und wann du zuletzt da warst, auf dem Handy steht es gleich in der
                Zeile: <em>„Einstufung geändert, 1 Dok und 3 Notizen. Du warst zuletzt am
                16.09. um 14:20 hier.“</em> Gezählt wird, was <strong>andere</strong> seitdem eingetragen haben.
                Was du selbst geschrieben hast, zählt nicht mit, das kennst du ja.</p>
                <p>Ein Klick auf die Zeile springt in den <strong>Zeitstrahl</strong> der Akte. Dort trägt jeder
                dieser Einträge ein <em>Neu</em>, und der Filter <em>Neu</em> ganz vorn blendet alles andere
                aus.</p>
                <p>Ein <strong>Besuch</strong> ist nicht jeder Seitenaufruf. Wer die Akte öffnet, einer
                Verknüpfung folgt und zurückkommt, ist noch beim selben Besuch. Die Markierungen bleiben
                stehen, auch nach dem Neuladen. Erst nach einer halben Stunde Pause beginnt ein neuer.</p>
                <p>Es zählt, <strong>wann</strong> etwas eingetragen wurde, nicht wann es passiert ist. Eine
                Observation, die jemand heute für letzte Woche nachträgt, steht im Zeitstrahl weit unten und
                ist trotzdem neu.</p>
                <p>Die Zeile gibt es an Personen, Fraktionen, Parteien, Personengruppen, Routen, Vorgängen, Operationen
                und Taskforces. Beim ersten Öffnen einer Akte erscheint sie nicht, und auch nicht, wenn nichts
                dazugekommen ist.</p>
                """,
                Steps:
                [
                    new Step("FiberNew", "Zeile lesen",
                        "Unter Zu tun steht, was andere seit deinem letzten Besuch eingetragen haben."),
                    new Step("Timeline", "In den Zeitstrahl springen",
                        "Ein Klick auf die Zeile öffnet ihn. Jeder neue Eintrag trägt ein Neu."),
                    new Step("FilterList", "Nur Neues zeigen",
                        "Der Filter Neu ganz vorn blendet alles andere aus."),
                ]),

            new Article("art-aktualitaet", "aktualitaet", "Die Aktualitäts-Ampel",
                "Aktuell, wird älter, veraltet: wie alt die Angaben einer Akte sind.",
                """
                <p>Im Überblick einer Fraktionsakte steht unter <em>Steckbrief</em> beim <em>Stand</em> die <strong>Ampel</strong> in
                Worten: <em>Aktuell</em>, <em>Wird älter</em> oder <em>Veraltet</em>. Eine veraltete Akte meldet sich außerdem unter
                <em>Zu tun</em>. Die Ampel misst nicht, wie gut die Akte ist, sondern nur, wann
                zuletzt jemand nachgesehen hat.</p>
                <p>Wichtig: Bei Fraktionen hängt die Ampel an <strong>vier getrennten Stempeln</strong>: Mitglieder, Bestände, Aktivitäten und Doks.
                Du siehst sie in den <em>Stammdaten</em> unter <em>Stand der Akte</em>. Der älteste davon bestimmt die Ampel. Am Namen
                der Fraktion zu schrauben setzt sie <em>nicht</em> zurück, und das ist Absicht: sonst würde eine Rechtschreibkorrektur
                eine drei Monate alte Mitgliederliste als frisch ausweisen.</p>
                <p>Die anderen Akten haben nur einen Stempel, die letzte Änderung. Eine veraltete Akte ist kein Vorwurf, sondern eine Arbeitsanweisung.</p>
                """),

            new Article("art-aktenfuehrer", "aktenfuehrer", "Der Aktenführer",
                "Wer eine Personenakte aktuell hält und wie du eine übernimmst.",
                """
                <p>Jede Personenakte kann einen <strong>Aktenführer</strong> und eine <strong>Vertretung</strong>
                haben. Der Aktenführer hält die Akte aktuell, die Vertretung springt ein, wenn er abwesend ist. Du
                siehst beide im Überblick der Akte unter <em>Steckbrief</em> bei <em>Aktenführung</em>.</p>
                <p>Hat eine Akte keinen Aktenführer, kannst du sie unter <em>Mehr</em> mit <em>Aktenführung übernehmen</em> selbst
                führen. Mit <em>Aktenführung abgeben</em> trittst du zurück. Bist du Aktenführer und gibt es eine Vertretung, rückt sie
                nach. Wer Aktenführer und Vertretung ändert, entscheidet die Führung oder der Aktenführer selbst über
                <em>Aktenführung ändern</em>. Wer neu eingetragen wird, bekommt eine Benachrichtigung.</p>
                <p>Bei Fraktionen, Personengruppen und Parteien übernimmt der <strong>Ermittlungsleiter</strong> diese Rolle, bei
                Vorgängen die <strong>Vorgangsleitung</strong>. Werden Akten, die du so führst, älter, stehen sie in <em>Meine
                Schicht</em> unter <em>Akten</em>. Deine Personenakten listest du dort auch mit <em>Meine Personenakten</em>. Bei den
                Personen-Akten zeigen links <em>Nur meine Akten</em> und <em>Ohne Aktenführung</em> deine Akten oder alle, die noch
                niemand führt.</p>
                <p>Eine neue Zuteilung setzt die Ampel nicht zurück: sie misst weiter, wann zuletzt jemand an der
                Akte gearbeitet hat. Scheidet ein Agent aus, übergibt die Führung seine Akten mit dem Rest seiner
                Arbeit an einen Nachfolger.</p>
                """),

            new Article("art-papierkorb", "papierkorb", "Der Papierkorb",
                "Gelöschtes ist nicht weg, und die Führung holt es zurück.",
                """
                <p>Akten löscht nur die <strong>Führung</strong>, auf der Akte unter <em>Mehr</em> mit <em>Löschen</em>. Eine gelöschte Akte
                wird nicht vernichtet. Sie wandert in den
                <strong>Papierkorb</strong> und verschwindet nur aus Listen, Suche und Verknüpfungen. Der
                Inhalt bleibt erhalten. Beim Löschen fragt die Seite nach einem <strong>Grund</strong>; er
                steht danach im Zeitstrahl der Akte.</p>
                <p>Unter <em>Leitung</em>, <em>Papierkorb</em>, liegen die gelöschten Einträge <strong>aller</strong> Aktenarten an
                einer Stelle, nach Tagen geordnet und mit dem, der gelöscht hat. Links wählst du die Art. Der Papierkorb gehört der Führung, die Aufsicht liest mit. Ein Klick auf
                <em>Zurückholen</em> holt eine Akte zurück, als wäre nichts gewesen.</p>
                <p>Deshalb ist Löschen kein Drama, aber auch keine Lösung für „ich will das nicht mehr
                sehen“. Dafür gibt es das <strong>Archiv</strong>.</p>
                """,
                NavKey: "papierkorb"),

            new Article("art-archiv", "akten-archivieren", "Akten archivieren",
                "Erledigtes aus dem Weg räumen, ohne es zu löschen.",
                """
                <p>Eine Akte, die niemand mehr braucht, muss nicht gelöscht werden. Du kannst sie
                <strong>archivieren</strong>: sie verschwindet aus den Listen, aus den Auswahlfeldern und aus
                der normalen Suche, bleibt aber vollständig erhalten und lesbar.</p>
                <p><em>Archivieren</em> findest du auf der Akte unter <em>Mehr</em>. Du
                kannst einen Grund angeben; er steht danach oben auf der Akte und im Nachweis. Zurückholen darf
                sie jeder, der schreiben darf: ein Klick auf <em>Zurückholen</em> oben auf der Akte.</p>
                <p><strong>Archiv ist nicht Papierkorb.</strong> Im Papierkorb liegt Gelöschtes, das nur die
                Führung zurückholt. Das Archiv ist der ruhende Bestand: die Akte ist da, sie steht nur nicht
                mehr im Weg. Verknüpfungen, Erwähnungen und der Beziehungsgraph zeigen sie weiterhin an, im
                Graph blass, damit man sieht, woran man ist.</p>
                <p>Willst du eine archivierte Akte sehen, wähl in der Liste links <em>Das Archiv</em> oder stell unter <em>Genauer
                filtern</em> bei <em>Archiv</em> auf <em>Mit Archiv</em>. In der Suche schaltest du links <em>Archiv</em> ein. Eine
                archivierte Akte bleibt bearbeitbar, zählt aber nicht mehr in Statistik und Aktualitäts-Ampel mit.</p>
                """,
                Steps:
                [
                    new Step("Archive", "Archivieren",
                        "Auf der Akte unter „Mehr“. Der Grund ist freiwillig, hilft aber dem Nächsten."),
                    new Step("FilterList", "Wiederfinden",
                        "In der Liste „Das Archiv“ wählen oder in der Suche „Archiv“ einschalten."),
                    new Step("Unarchive", "Zurückholen",
                        "Ein Klick auf „Zurückholen“ oben auf der Akte. Sie steht sofort wieder in allen Listen."),
                ]),
        ]);
}
