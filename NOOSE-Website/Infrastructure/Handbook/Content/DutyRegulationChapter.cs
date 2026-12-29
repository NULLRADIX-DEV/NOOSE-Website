using Article = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededArticle;
using Chapter = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededChapter;

namespace NOOSE_Website.Infrastructure.Handbook.Content;

/// <summary>Chapter eight: ranks, divisions and departments on the site.</summary>
/// <remarks>Key and slugs are kept for existing rows and links.</remarks>
internal static class DutyRegulationChapter
{
    internal static readonly Chapter Chapter = new(
        "kap-dienstvorschrift", "dienstgrade-und-abteilungen", "Dienstgrade, Divisions und Departments",
        "Wie die Seite Dienstgrade, Divisions, Departments, Board und Administration Division abbildet. Den Wortlaut regelt die Dienstverordnung.",
        "Policy",
        [
            new Article("art-dvo-dienstgrade", "dienstgrade", "Dienstgrade",
                "Die zehn Dienstgrade, die Titel im HRT und welche Rechte die Seite an einen Dienstgrad knüpft.",
                """
                <p>Die Seite kennt zehn <strong>Dienstgrade</strong>: Trainee, Special Agent, Senior Special
                Agent, Assistant Special Agent in Charge, Special Agent in Charge, Deputy Section Chief, Section
                Chief, Assistant Director, Deputy Director und Director. Im <strong>Hostage Rescue Team</strong>
                tragen die sechs mittleren eigene Titel: Operator, Senior Operator, Assistant Leading Operator,
                Leading Operator, Deputy Commanding Operator und Commanding Operator.</p>
                <p>Die Titel im HRT zeigt die Seite nur im Haus: in der Personalliste, im Profil, im Organigramm und im
                Menü hinter deinem Namen. Alles, was die Behörde verlässt, also Briefe an Bewerber, öffentliche Seiten und
                Urkunden, trägt den Dienstgrad ohne HRT-Titel.</p>
                <p>An einige Dienstgrade knüpft die Seite selbst Rechte:</p>
                <ul>
                <li><strong>Special Agent</strong> (Operator): ab hier bis zum Special Agent in Charge gehört jeder Agent
                zu einem Department, das HRT lässt sich setzen, und die Klarnamen aller Kollegen werden sichtbar.</li>
                <li><strong>Senior Special Agent</strong> (Senior Operator): die höchste Einstufung vergeben,
                selbst veröffentlichen und aus der Kasse auszahlen.</li>
                <li><strong>Assistant Special Agent in Charge</strong> und <strong>Special Agent in Charge</strong>
                (Assistant Leading Operator, Leading Operator): leiten ein Department. Beide haben dieselben Rechte.
                Die Seite schaltet mit der Leitung nichts frei, meldet ihnen aber den Schusswaffengebrauch aus
                ihrem Department.</li>
                <li><strong>Deputy Section Chief</strong> und <strong>Section Chief</strong> (Deputy Commanding
                Operator, Commanding Operator): Beginn der Führung, beide leiten eine Division und haben dieselben
                Rechte. Sie dürfen Akten auf SAP setzen, stellen Beförderungsanträge, entscheiden in der eigenen
                Division über Beförderungen bis zum Special Agent in Charge und unterschreiben die Urkunden ihrer
                Division. Ein Department haben sie nicht mehr, sie sind für alle zuständig.</li>
                <li><strong>Assistant Director</strong> und darüber: das Board of Directors. Es entscheidet über
                Beförderungen in allen Divisions und liest Akten jeder Freigabestufe.</li>
                </ul>
                <p>Was ein Dienstgrad im Dienst bedeutet, etwa Befugnisse, Freigaben, Ausrüstung und Gehalt,
                regelt die <em>Dienstverordnung</em> (unten unter <em>Hilfe</em>).</p>
                """),

            new Article("art-dvo-abteilungen", "abteilungen", "Divisions, Departments und Board",
                "Wie die Seite Divisions, Departments, Board und Administration Division führt, mit Plätzen und Zugang.",
                """
                <p>Jeder Agent mit Dienstgrad gehört auf der Seite <strong>genau einer Division</strong> an: der
                <strong>Investigation Division (ID)</strong> oder dem <strong>Hostage Rescue Team (HRT)</strong>. Die
                frühere Criminal Investigation Division (CID) und die Counterterrorism Division (CTD) sind in der ID
                aufgegangen. Die beiden Divisions schließen einander aus: Wer im HRT dient, ist nicht zugleich in der ID.
                Das HRT lässt sich erst ab dem Dienstgrad Special Agent setzen; ein Trainee gehört deshalb immer zur ID.
                In den Listen und Auswahlfeldern der Seite heißt die Division noch <em>Abteilung</em>.</p>
                <p>Das <strong>Board of Directors</strong> ergibt sich allein aus dem Dienstgrad: Wer Assistant
                Director oder höher ist, sitzt im Board. Seine bisherige Division merkt sich die Seite trotzdem;
                wird jemand später wieder unter den Assistant Director gestuft, kehrt er dorthin zurück.</p>
                <p>Quer zu den Divisions gibt es drei <strong>Departments</strong>: die <strong>Drug Observation
                Administration (DOA)</strong>, die <strong>Gang Investigation Unit (GIU)</strong> und die
                <strong>Criminal Investigation Unit (CIU)</strong>. Jedes hat eine eigene Freigabestufe, etwa
                <em>GIU intern</em>, die seine Mitglieder lesen. Von Special Agent bis Special Agent in Charge
                gehört jeder Agent zu genau einem Department, gleich ob er in der ID oder im HRT dient. Ein Trainee
                hat keines, und die Führung ab Deputy Section Chief auch nicht: sie ist für alle Departments
                zuständig. Wer dorthin aufsteigt, verliert sein Department. Die Special
                Agents in Charge und die Assistant Special Agents in Charge leiten ihr Department. Aufgaben, die zu
                keinem Department gehören, sind <strong>innerbehördliche Aufgaben</strong> und stehen allen
                offen.</p>
                <p>Wer vom Trainee zum Special Agent befördert wird, bekommt ein Department, sobald die Administration
                Division oder das Board entscheidet: die Seite fragt danach und lässt sich ohne Auswahl nicht bestätigen.
                Entscheidet sonst jemand aus der Führung, steht der Agent mit <em>Department offen</em> da. Die früheren
                Mitglieder der CTD sind der CIU zugeordnet. Wer vorher in der CID war, steht ebenfalls mit <em>Department
                offen</em> da, bis die Administration Division oder das Board ihm eines gibt. Diese Agenten listet die
                Administration unter <em>Zugeteilte Agents</em>; in der <em>Agenten-Verwaltung</em> zeigst du sie links
                unter <em>Zeigen</em> mit <em>Department offen</em>.</p>
                <p>Die <strong>Administration Division</strong> ist weder Division noch Department, sondern ein
                zusätzliches Kennzeichen am Konto, das es schon ab Trainee gibt. Wer es trägt, behält Division und
                Department. Auf der Seite darf er Bewerbungen bearbeiten, Tests zuweisen, Ausbildungsmodule abhaken,
                Departments zuordnen, das Handbuch pflegen und Akten der Stufe AAP lesen. Bewerbungen, Tests, Einarbeitung
                und Departments teilt sich die Administration Division nur mit dem Board; die übrige Führung, etwa die
                Leitung des HRT, hat darauf keinen Zugriff.</p>
                <p>Die Plätze je Einheit sind ein <strong>weiches Limit</strong>: Board 4, ID 27, HRT 9; die
                Administration Division und die Departments haben kein festes Limit. Die Seite zählt mit und zeigt im
                Organigramm je Einheit, wie viele Plätze besetzt sind, etwa „3 von 4“. Ist eine Division voll, fragt sie
                ausdrücklich nach, bevor jemand einen Platz darüber hinaus bekommt, und prüft diese Bestätigung selbst.
                Möglich ist das also, aber nie aus Versehen.</p>
                <p>Die Division eines bestehenden Agenten ändern nur <strong>das Board und Admins</strong>, in der
                Agenten-Verwaltung. Das Department setzen die Administration Division und das Board.
                Ein neues Konto gibt das Board oder ein Admin in jede Division frei, ein Section Chief oder
                Deputy Section Chief nur in die eigene. Wird jemand unter Special Agent herabgestuft, wechselt er
                aus dem HRT in die ID und verliert sein Department.</p>
                <p>Welche Aufgaben Divisions und Departments haben, regelt die <em>Dienstverordnung</em> (unten
                unter <em>Hilfe</em>).</p>
                """),
        ]);
}
