using Article = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededArticle;
using Chapter = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededChapter;
using Step = NOOSE_Website.Infrastructure.Handbook.HandbookContent.SeededStep;

namespace NOOSE_Website.Infrastructure.Handbook.Content;

/// <summary>Chapter six: people, ranks, recruiting and money.</summary>
internal static class PersonnelChapter
{
    internal static readonly Chapter Chapter = new(
        "kap-personal", "personal-und-fuehrung", "Personal & Führung",
        "Personalakte, Beförderung, Ausbildung, Bewerbungen, Partner und Kasse.", "Groups",
        [
            new Article("art-personalakte", "personalakte", "Die Personalakte",
                "Was über einen Agenten geführt wird und wer es sieht.",
                """
                <p>Zu jedem Agenten gehört eine <strong>Personalakte</strong>. Darin stehen der Verlauf seiner
                Dienstgrade, Vermerke der Führung, Beförderungen, abgehakte Ausbildungsmodule und, falls es dazu kam, das
                Ausscheiden.</p>
                <p>Die Personalakte ist etwas anderes als die Personenakte. Die Personenakte beschreibt jemanden,
                über den wir ermitteln; die Personalakte beschreibt einen von uns.</p>
                <p>Der Abschnitt <em>Vermerke</em> ist dabei mehr als ein Notizzettel: Hier werden
                <strong>Belobigungen</strong> festgehalten und die <strong>Disziplinarmaßnahmen</strong>. Ein Verweis ist
                hier ein Vermerk der Art <em>Negativer Vermerk</em>; die Bezeichnung lässt sich überschreiben, wenn
                <em>Verweis</em> oder <em>Ermahnung</em> genauer trifft. Welche Maßnahme wer verhängen darf, prüft die
                Seite nicht, das regelt die <em>Dienstverordnung</em> (unten unter <em>Hilfe</em>).</p>
                <p>Dienstliche <strong>Beurteilungen</strong> stehen nicht unter den Vermerken, sondern im eigenen
                Abschnitt <em>Beurteilungen</em>: ein Titel (vorbelegt mit <em>Beurteilung vom</em> und dem Datum), eine
                Note von 1 (sehr gut) bis 5 (ungenügend) und ein Text. Den Abschnitt sehen nur der Agent selbst, die
                Führung, die Administration Division und die Aufsicht; eintragen und löschen dürfen Führung und
                Administration Division. Liegt die letzte Beurteilung mehr als vier Wochen zurück, weist der Abschnitt
                darauf hin.</p>
                <p>Die Akte ist in <strong>Abschnitte</strong> gegliedert, die links stehen. Ganz oben ist der
                <em>Überblick</em>. Unter <em>Laufbahn</em> findest du <em>Dienstgrade</em>, <em>Beförderungen</em>,
                <em>Module</em>, <em>Interne Tests</em> und <em>Beurteilungen</em>, unter <em>Personal</em> die
                <em>Vermerke</em>, <em>Ehrenzeichen</em>, <em>Abzeichen</em>, <em>Freigaben</em> und
                <em>Administration</em>. Dazu kommen <em>Schusswaffengebrauch</em> und <em>Entführungen</em>, die
                <em>Finanzierung</em>, <em>Verpflegung</em> und das <em>KI-Kontingent</em> sowie unter
                <em>Führung</em> die <em>Dienstaufsicht</em> und die <em>Notizen</em>. Auf dem Überblick steht ein
                Knopf für den nächsten Schritt, alles Weitere wie <em>Dienstausweis drucken</em>,
                <em>Druckansicht</em> oder <em>Arbeit übergeben</em> findest du dort auch unter <em>Mehr</em>.</p>
                <p>Öffnen kann eine Personalakte jeder interne Agent, aber nicht jeder sieht alle Abschnitte. Dienstaufsicht
                und Notizen lesen nur die Führung, die Administration Division und die Aufsicht. Persönliche
                Abschnitte wie Beurteilungen, Finanzierung oder Freigaben siehst du bei dir selbst, bei Kollegen nur mit
                dem passenden Recht.</p>
                """,
                NavKey: "personal"),

            new Article("art-personal-board", "personal-board", "Das Personal-Board",
                "Alle Agenten als Karten und wer sie verschieben darf.",
                """
                <p>Unter <em>Personal</em> steht jeder Agent des FIB als <strong>Karte</strong> in einer Spalte. Links
                wählst du unter <em>Spalten nach</em>, wonach sie geordnet sind: <em>Dienstgrad</em>, <em>Department</em>
                oder <em>Abteilung</em>. Oben suchst du nach Codename, Dienstnummer oder Klarname, soweit du Klarnamen
                siehst. <em>Als Liste zeigen</em> wechselt zur Liste, <em>Als Board zeigen</em> zurück. Die Seite merkt
                sich deine Wahl. Ein Klick auf eine Karte öffnet die Personalakte.</p>
                <p>Wer den Wert ändern darf, zieht die Karte in eine andere Spalte oder wählt das Ziel im Menü
                <em>Verschieben</em> der Karte. Auf dem Handy siehst du eine Spalte, die du oben auswählst, und
                verschiebst über das Menü:</p>
                <ul>
                <li><strong>Dienstgrad</strong>: das Board of Directors, dazu Section Chief und Deputy Section Chief in
                der eigenen Abteilung bis Special Agent in Charge.</li>
                <li><strong>Department</strong>: die Administration Division und das Board of Directors, für Agenten von
                Special Agent bis Special Agent in Charge.</li>
                <li><strong>Abteilung</strong>: das Board of Directors. Das HRT ist ab Special Agent möglich.</li>
                </ul>
                <p>Vor jeder Änderung fragt die Seite nach. Danach wird der Agent abgemeldet und meldet sich neu
                an.</p>
                """),

            new Article("art-dienstausweis", "dienstausweis", "Der Dienstausweis",
                "Der gedruckte Ausweis, was draufsteht und wie jemand von außen seine Echtheit prüft.",
                """
                <p>Jeder aktive Agent mit einer <strong>Dienstnummer</strong> von 01 bis 99 hat einen
                <strong>Dienstausweis</strong>. Du druckst ihn in deinem <em>Profil</em> mit <em>Dienstausweis
                drucken</em>; die Führung und die Administration Division finden denselben Knopf in der
                <em>Personalakte</em>, auf dem Überblick oder unter <em>Mehr</em>, und drucken ihn für jeden Agenten.
                Teamleitungen, Partner und Konten ohne Dienstnummer haben keinen.</p>
                <p>Auf dem Ausweis stehen dein Lichtbild (das freigegebene Profilbild, sonst deine Initialen), dein Name,
                dein Dienstgrad, deine Division (die Zeile heißt noch <em>Abteilung</em>), die Dienstnummer und ein
                <strong>QR-Code</strong>. Der Name ist dein Codename. Der Klarname steht nie darauf, auch nicht auf dem
                Ausweis, den die Führung für dich druckt. Der Ausweis gilt, solange du im Dienst bist; ein Ablaufdatum
                gibt es nicht.</p>
                <p>Scannt jemand den Code oder tippt die Adresse darunter ab, landet er auf der Prüfseite
                <em>/ausweis/Nummer</em>. Sie sagt nur drei Dinge: ob der Ausweis gültig ist, wie sein Inhaber
                heißt und welchen Rang er hat. Vergleiche beides mit dem Ausweis, den dir jemand zeigt. Ein Ausweis
                eines ausgeschiedenen Agenten gilt dort als ungültig, ohne Namen und Rang.</p>
                <p>Die Prüfseite ist <strong>standardmäßig abgeschaltet</strong>; ein Admin schaltet das Modul
                <em>Dienstausweis-Prüfung</em> in den <em>Einstellungen</em> unter <em>Module und Not-Aus</em> ein. Sie
                antwortet außerdem nur für Agenten, die sich in ihrem Profil unter <em>Mitarbeiterliste</em>
                öffentlich zeigen; für alle anderen, gesperrte Konten eingeschlossen, sagt sie dasselbe wie bei einer
                erfundenen Nummer: gibt es nicht.</p>
                """,
                RoleplayHtml: """
                <p>Im Rollenspiel ist der Ausweis das, was du auf Zuruf zeigst. Wer ihn prüfen will, scannt den
                Code in der Spielwelt auf dem Handy; die Seite bestätigt, dass es dich gibt und dass du noch dabei
                bist.</p>
                """),

            new Article("art-inaktivitaet", "inaktivitaets-radar", "Das Inaktivitäts-Radar",
                "Wer seit Wochen kein Lebenszeichen gibt und was die Führung dann tut.",
                """
                <p>Unter <em>Personal</em> hat die Führung links die Seite <em>Inaktiv</em>. Sie listet Agenten, von denen
                die Seite seit einer Weile nichts gesehen hat. Als <strong>Lebenszeichen</strong> zählt alles, was du hier
                tust: etwas schreiben, eine Akte öffnen oder die Seite überhaupt aufrufen. Das jüngste davon steht in der
                Liste. Klickst du auf eine Zeile, öffnet sich die Seite des Agenten mit allen dreien einzeln. Oben kannst
                du suchen, nach Stufe filtern und die Reihenfolge wählen.</p>
                <p><strong>Abgemeldete Tage zählen nicht.</strong> Wer zwei Wochen still war und davon zehn Tage
                abgemeldet, kommt auf vier Tage ohne Lebenszeichen. Läuft gerade eine Abmeldung, steht in der Zeile
                <em>abgemeldet</em>, auf der Seite des Agenten auch, bis wann. Ein frisch freigegebenes, entsperrtes oder
                wieder aufgenommenes Konto zählt erst ab diesem Tag.</p>
                <p>Die Liste ist nach Dauer gestuft. Zu jeder Stufe gibt es auf der Seite des Agenten den passenden
                Knopf:</p>
                <ul>
                <li><strong>Nachfassen</strong> (Grundwert ab 14 Tagen): Der Agent bekommt eine Benachrichtigung und, wenn
                der Kanal dafür eingerichtet ist, einen Discord-Ping mit der Bitte, sich zu melden oder eine Abmeldung
                einzutragen. Diese Nachricht lässt sich nicht stummschalten. Dort steht danach, wer wann nachgefasst hat,
                und <em>Erneut nachfassen</em> geht frühestens nach 24 Stunden. So schreibt niemand doppelt.</li>
                <li><strong>Vermerk</strong> (ab 30 Tagen, Knopf <em>Vermerk schreiben</em>): Ein vorausgefüllter Eintrag
                in der Personalakte, Art <em>Negativer Vermerk</em>. Text und Art lassen sich vor dem Eintragen
                ändern.</li>
                <li><strong>Kündigung prüfen</strong> (ab 60 Tagen, Knopf <em>Kündigen</em>): Der übliche
                Kündigungsdialog, der Grund ist schon ausgefüllt. Danach öffnet sich <em>Arbeit übergeben</em> (siehe
                <em>Ausscheiden aus der Behörde</em>).</li>
                </ul>
                <p>Die drei Schwellen stellt die Führung in den <em>Einstellungen</em> unter <em>Inaktivität</em> ein.
                Das Radar entscheidet nichts von selbst: es meldet sich nicht in der Glocke und kündigt niemanden.
                Sobald der Agent wieder ein Lebenszeichen gibt, verschwindet er aus der Liste.</p>
                <p>Die Seite sieht nur, was auf der Seite passiert. Wer im Spiel aktiv ist, aber nie hier hereinschaut,
                steht trotzdem im Radar. Deshalb ist Nachfassen der erste Schritt, nicht der Vermerk. Wer gerade
                abgemeldet ist, bekommt keine Bitte um Rückmeldung.</p>
                <p>Seitenbesuche zählt die Seite erst seit dem Update, mit dem das Radar kam. Vorher hinterließ gar keine
                Spur, wer nur Listen oder das Brett las. Steht ein Agent nur mit einer älteren Spur im Radar, ist sein
                Eintrag deshalb <em>vorläufig</em>: Bis die Besuche so lange gezählt wurden wie die erste Schwelle, bietet
                das Radar dort nur <em>Nachfassen</em> an.</p>
                """),

            new Article("art-dienstaufsicht", "dienstaufsicht", "Die Dienstaufsicht",
                "Ein Blatt mit allem, was vor einem Beförderungs-, Ermahnungs- oder Kündigungsgespräch zählt.",
                """
                <p>In der Personalakte steht links unter <em>Führung</em> die <em>Dienstaufsicht</em>. Sie sammelt auf
                einem Blatt, was sonst über ein halbes Dutzend Seiten verteilt ist, und stellt neben die Zahlen die
                <strong>Mitte</strong> aller aktiven Agenten, bezeichnet als <em>Team</em>: Die eine Hälfte liegt darüber,
                die andere darunter. Oben wählst du den Zeitraum: <strong>30</strong>, <strong>90</strong> oder
                <strong>365 Tage</strong>. Darunter wechselst du zwischen den Themen.</p>
                <ul>
                <li><strong>Aktivität</strong>: das letzte Lebenszeichen, die Tage ohne eines (abgemeldete ausgenommen,
                wie im Inaktivitäts-Radar), die Einträge je Woche und die Punkte wie in der Bestenliste.</li>
                <li><strong>Reminder</strong>: wie viele im Zeitraum pünktlich oder verspätet erledigt wurden und wie
                viele offen und überfällig sind.</li>
                <li><strong>Besprechungen</strong>: anwesend, abgemeldet, gefehlt. Es zählen nur Besprechungen, deren
                Anwesenheit abgeschlossen ist. Dort stehen auch die Abmeldetage.</li>
                <li><strong>Akte</strong>: Belobigungen, negative Vermerke und Abzeichen.</li>
                <li><strong>Gegenaufklärung</strong>: Zugriffe, verschiedene Akten, Zugriffe zwischen 22 und 6 Uhr und
                welche Regeln bei diesem Agenten anschlagen. Diesen Teil sieht nur die Führung, nicht die
                Nur-Lese-Aufsicht.</li>
                </ul>
                <p>Das Blatt urteilt nicht. Eine Zahl weit unter dem Team ist ein Grund, nachzufragen, kein Befund: wer
                viel im Einsatz ist, schreibt wenig. Für das Gespräch gibt es das Blatt auch auf Papier: Die
                <em>Druckansicht</em> der Personalakte nimmt den gewählten Zeitraum mit.</p>
                <p>Die Dienstaufsicht sehen die Führung, die Administration Division und die Nur-Lese-Aufsicht.</p>
                """),

            new Article("art-wiedervorlagen-rueckstand", "wiedervorlagen-rueckstand", "Der Reminder-Rückstand",
                "Welche Reminder in der Behörde liegen bleiben und wie die Führung sie umhängt.",
                """
                <p>Unter <em>Reminder-Rückstand</em> im Bereich <em>Leitung</em> sieht die Führung die
                offenen <strong>Reminder</strong> aller Agenten zu den Akten, die sie selbst lesen darf. Zuerst stehen nur die
                <strong>überfälligen</strong> da. Links wechselst du zu <em>Alle offenen</em>, zu denen, die der Führung
                schon gemeldet sind, und zu denen <em>Ohne Zuständigen</em>. Sortieren lässt sich nach <em>Am längsten</em>,
                <em>Nach Agent</em> und <em>Nach Akte</em>.</p>
                <p>Die Zeichnung daneben zeigt alle offenen auf einen Blick: jede Kugel ist ein Reminder, je weiter rechts
                und je heller, desto länger wartet er. Zeigst du auf eine Zeile, leuchtet ihr Stapel.</p>
                <p>Mit <em>Umhängen</em> gibst du einen Reminder einem anderen Agenten. Angeboten wird nur, wer gerade
                zugeteilt werden kann, und wer die Akte nicht sehen darf, wird abgelehnt. Der neue Zuständige bekommt eine
                Benachrichtigung. Steht dort <em>nicht mehr zuteilbar</em>, ist der bisherige Zuständige gekündigt,
                gesperrt oder gar nicht mehr da. Dann wartet der Reminder auf niemanden.</p>
                <p>Ist ein Reminder <strong>sieben Tage</strong> überfällig, bekommt die Führung eine Benachrichtigung. Es
                ist immer dieselbe Meldung, bis du sie gelesen hast, und sie nennt weder Akte noch Agent. Wann sie kam,
                steht hier am Reminder. Jeder Reminder meldet sich dort nur einmal; erst ein neues Fälligkeitsdatum setzt
                das zurück. Im Profil lässt sich die Meldung stummschalten.</p>
                <p>Reminder an Akten, deren Freigabestufe du nicht liest, fehlen in der Liste. Bist du selbst
                zuständig, bleibt die Zeile stehen, aber ohne Akte und Notiz, und lässt sich nicht umhängen. Die
                <strong>Nur-Lese-Aufsicht</strong> sieht die Liste, hängt aber nichts um.</p>
                """,
                NavKey: "wiedervorlagen.rueckstand"),

            new Article("art-befoerderung", "befoerderung", "Beförderung",
                "Vom Antrag bis zum neuen Dienstgrad.",
                """
                <p>Eine <strong>Beförderung</strong> beginnt als Antrag: jemand aus der Führung (ab Deputy Section
                Chief) oder aus der Administration Division schlägt einen Agenten für den nächsten Dienstgrad vor
                und begründet es. Der Antrag steht dann zur Entscheidung. Solange gegen den Agenten ein
                Disziplinarverfahren läuft, lässt sich die Beförderung nicht genehmigen.</p>
                <p>Gesperrt ist sie auch ohne passende <strong>Beurteilung</strong>: Die letzte darf höchstens 14 Tage
                alt und nicht mangelhaft oder ungenügend sein. Der Grund steht am Antrag, beantragen kannst du
                trotzdem. Das Board und Admins können die Sperre mit einer Begründung aufheben, sie landet im
                Protokoll. Erstfreigabe und Degradierung sind davon nicht betroffen.</p>
                <p>Fehlt die Beurteilung, forderst du sie mit <em>Beurteilung anfordern</em> an, in der Personalakte,
                in den <em>Freigaben</em> oder gleich im Antrag. Die Administration Division und die Leitung der
                Division des Agenten bekommen eine Meldung. Wartet eine Beförderung darauf, steht der Agent in der
                Übersicht der Beurteilungen ganz oben.</p>
                <p>Darfst du den Zieldienstgrad selbst vergeben, entfällt der Umweg über die Genehmigung: Der
                Knopf im Antrag heißt dann <em>Befördern</em>, die Begründung ist Pflicht und wird zum
                Beförderungsgrund, und die Beförderung gilt sofort. Scheitert sie, etwa an einem laufenden
                Disziplinarverfahren, bleibt der Antrag offen stehen.</p>
                <p>Entscheiden darf erst ab <strong>Deputy Section Chief</strong>, und nur so weit, wie der Dienstgrad
                reicht: Das <strong>Board</strong> entscheidet für alle Divisions. Ein <strong>Section Chief</strong> oder
                <strong>Deputy Section Chief</strong> entscheidet nur in seiner eigenen Division, und nur über Dienstgrade
                bis zum Special Agent in Charge; wer Deputy Section Chief, Section Chief oder Assistant Director werden
                soll, den befördert nur das Board. Die Schwelle fällt mit der „Führung“ zusammen, bleibt aber an die
                eigene Division gebunden: Wer befördert, verändert dauerhaft die Rechte eines Kontos.</p>
                <p>Dieselbe Grenze gilt für jeden anderen Weg, einen Dienstgrad zu vergeben: ein neues Konto
                freigeben, einen Bewerber annehmen oder den Dienstgrad in der Agenten-Verwaltung ändern. Die
                Liste der offenen Anträge, der Zähler im Menü und die Knöpfe zeigen dir nur, was du auch
                entscheiden darfst: einem Section Chief oder Deputy Section Chief die Anträge seiner Division,
                dem Board alle.</p>
                <p>Wer genehmigt, schreibt einen <strong>Beförderungsgrund</strong> dazu; wer ablehnt, kann einen
                Grund angeben. Der Grund steht danach am Antrag in der Personalakte. Mit der Entscheidung wird der
                Dienstgrad gesetzt und im Verlauf festgehalten. Wird jemand vom Trainee zum Special Agent
                befördert und entscheidet die Administration Division oder das Board, wählt der Entscheider dabei
                auch das <strong>Department</strong>; ohne Auswahl lässt sich die Beförderung nicht bestätigen.
                Entscheidet ein Section Chief oder Deputy Section Chief, bleibt das Department offen, bis die
                Administration Division es zuordnet. Wer zum Deputy Section Chief oder höher aufsteigt, verliert
                sein Department. Der Betroffene wird einmal abgemeldet und muss sich neu
                anmelden, damit die neuen Rechte greifen.</p>
                <p>Eine genehmigte Beförderung erscheint mit Beförderungsgrund im Beförderungskanal auf Discord und
                pingt den Beförderten, der zusätzlich eine Benachrichtigung bekommt. Eine Herabstufung über einen
                Antrag und eine Ablehnung erscheinen dort nicht. Am Antrag heißt eine Herabstufung
                <strong>Degradierung</strong>, unter <em>Dienstgrade</em> steht <em>Zurückgestuft zum</em> neuen
                Grad.</p>
                <p>Die Seite prüft <strong>nicht</strong>, ob der Zielgrad der nächsthöhere ist. Sie lässt auch einen
                Sprung oder eine Herabstufung zu. Das ist Absicht, denn die Behördenleitung darf einen Agenten auch außer
                der Reihe einstufen. Ein Section Chief oder Deputy Section Chief darf das nur innerhalb der Grenze von
                oben.</p>
                <p>Welche Voraussetzungen für einen Dienstgrad gelten, regelt die <em>Dienstverordnung</em> (unten
                unter <em>Hilfe</em>). Diese Voraussetzungen prüft ein Mensch, nicht die Seite; die Begründung des
                Antrags ist der Ort, an dem sie belegt werden.</p>
                """,
                DiagramKey: "befoerderung"),

            new Article("art-ehrungen", "ehrungen-und-urkunden", "Ehrungen und Urkunden",
                "Ehrenzeichen verleihen, bekanntgeben, aberkennen und als Urkunde drucken.",
                """
                <p>Die Führung und die Administration Division können einem Agenten ein <strong>Ehrenzeichen</strong>
                verleihen, etwa eine Verdienst- oder Tapferkeitsmedaille. Jeder Agent kann einen Kollegen dafür
                vorschlagen, mit <em>Für eine Ehrung vorschlagen</em> in seiner Personalakte. Welche es gibt, legt die
                Führung in den <em>Einstellungen</em> unter <em>Ehrenzeichen</em> fest. Dort steht zu jedem auch ein Standardtext, der
                beim Verleihen schon eingetragen ist.</p>
                <p>Verliehen wird in der Personalakte unter <em>Ehrenzeichen</em> über <em>Ehrenzeichen
                verleihen</em>: Ehrenzeichen wählen, Tag der Verleihung und Verleihungstext
                eintragen. Drei Schalter entscheiden über die Bekanntgabe: ein Eintrag am Schwarzen Brett, ein
                Beitrag im Discord-Kanal für Ehrungen, der den Geehrten erwähnt, und eine Meldung in seiner Glocke.
                Genannt wird immer nur der Codename. Dasselbe Ehrenzeichen kann ein Agent mehrfach bekommen; sich
                selbst kann niemand etwas verleihen.</p>
                <p>Verliehene Ehrenzeichen stehen in der Personalakte unter <em>Ehrenzeichen</em> und im eigenen Profil
                unter <em>Ehrungen</em>. Zeigst du in der Personalliste, im Organigramm oder in der Bestenliste auf einen
                Agenten, stehen sie ebenfalls dabei. Nach außen gehen sie nicht.</p>
                <p>Unter <em>Mehr</em> an der Ehrung änderst du sie mit <em>Korrigieren</em>, der Eintrag am Schwarzen Brett ändert sich
                dann mit. Mit <em>Aberkennen</em> nimmst du sie zurück. Sie bleibt danach in der Personalakte als
                <em>Aberkannt</em> mit dem Grund stehen, verschwindet aber aus Profil, Organigramm und Bestenliste, und
                ihr Eintrag am Schwarzen Brett wandert in den Papierkorb. Über die eigenen Ehrungen entscheidet immer
                jemand anderes.</p>
                <p>Zu jeder Ehrung gibt es eine <strong>Urkunde</strong> im Querformat, ebenso zu jeder Ernennung und
                Beförderung unter <em>Dienstgrade</em>. Drucken dürfen die Führung und der Geehrte selbst. Vor dem Druck
                wählst du, ob der Codename oder der Klarname darauf steht. Unterschrieben ist sie von dem Unterzeichner,
                den die Führung in den <em>Einstellungen</em> unter <em>Ehrenzeichen</em> einträgt: einen für die ganze Behörde und auf
                Wunsch je einen für ID und HRT. Die Urkunde eines Agenten trägt die Unterschrift seiner Division, und wo
                dort keiner steht, die der Behörde. Unterzeichner kann das Board sein oder in der eigenen Division ein
                Section Chief oder Deputy Section Chief. Eine Ehrungs-Urkunde behält die Unterschrift vom Tag der
                Verleihung.</p>
                """,
                RoleplayHtml: """
                <p>Eine Ehrung ist ein feierlicher Moment. Trag sie hier ein, mit dem Tag der Übergabe als Datum, druck
                die Urkunde aus und übergib Medaille und Urkunde dann im Spiel, bei einem Antreten oder einer
                Besprechung.</p>
                """),

            new Article("art-ausbildung", "ausbildungsmodule", "Ausbildungsmodule",
                "Die Abhak-Liste der Einarbeitung.",
                """
                <p>In der Personalakte steht unter <em>Module</em> eine Liste von <strong>Ausbildungsmodulen</strong>:
                Schulungen, Unterweisungen und Nachweise, die jeder Agent durchlaufen soll. Jedes Modul wird einzeln mit
                <em>Geschafft</em> abgehakt, mit Datum und dem Namen dessen, der es abgenommen hat.</p>
                <p>Abhaken dürfen die <strong>Administration Division</strong>, das <strong>Board</strong> und jeder Agent
                ab <strong>Assistant Special Agent in Charge</strong> (im HRT Assistant Leading Operator). Die
                Administration Division braucht dafür keinen Rang, ein Special Agent mit ihrem Kennzeichen darf es also
                auch. Die eigenen Module trägt nur die Administration Division ein. Wer ein Modul irrtümlich abgehakt hat,
                nimmt das mit <em>Zurücksetzen</em> zurück; der Vorgang steht im Protokoll.</p>
                <p>Die <strong>Liste der Module</strong> selbst ist etwas anderes: sie anzulegen, zu ändern oder
                zu löschen bleibt der Führung vorbehalten. Ein gelöschtes Modul nimmt die Haken aller Agenten mit.</p>
                <p>Die Führung kann an ein Modul <strong>Dokumente</strong> aus der Bibliothek hängen, etwa
                Ausbildungsunterlagen oder Prüfbögen, in den <em>Einstellungen</em> unter
                <em>Ausbildungsmodule</em>: neben dem Modul auf <em>Mehr</em> und dann auf <em>Dokumente</em>. In der Personalakte erscheinen sie beim Modul als Link,
                jeweils nur für Agenten, die das Dokument lesen dürfen.</p>
                <p>Die Liste wird <strong>leer ausgeliefert</strong>. Welche Module es gibt, entscheidet die
                Führung, damit sie zur geltenden Fassung der <em>Dienstverordnung</em> passt (unten unter
                <em>Hilfe</em>). Dort steht auch, welche Ausbildung Voraussetzung wofür ist.</p>
                <p>Für den Agenten selbst ist die Liste vor allem eine Orientierung: sie sagt, was von ihm
                erwartet wird, bevor ihn jemand danach fragt.</p>
                """),

            new Article("art-einarbeitung", "einarbeitung-und-probezeit", "Einarbeitung und Probezeit",
                "Pate, Pflichtmodule und Probezeit-Ende für neue Agenten.",
                """
                <p>Wird ein neuer Agent freigegeben oder ein Bewerber hochgestuft, beginnt für ihn von selbst eine
                <strong>Einarbeitung</strong>. Sie besteht aus drei Dingen: den <strong>Pflichtmodulen</strong>,
                einem <strong>Paten</strong> und dem Ende der <strong>Probezeit</strong>.</p>
                <p>Welche Ausbildungsmodule Pflicht sind, legt die Führung in den Einstellungen unter
                <em>Ausbildungsmodule</em> fest; dort steht auch, wie viele Tage die Probezeit dauert (vorgegeben sind 14).
                Den Paten wählst du gleich bei der Freigabe aus, du kannst das Feld aber auch leer lassen und ihn
                später eintragen. Der Pate bekommt eine Benachrichtigung.</p>
                <p>In der Personalakte sagt dir der Abschnitt <em>Module</em> in einem Satz, wie es steht: wie viele
                Module geschafft sind und ob die Probezeit im Plan liegt, im Verzug oder abgelaufen ist. Darunter stehen
                Pate, Ende der Probezeit und Pflichtmodule. Pate und Frist ändern die Administration Division und das
                Board.</p>
                <p>Drei Tage vor dem Ende und noch einmal am Ende erinnert die Glocke den Paten, die Section Chiefs und
                Deputy Section Chiefs der Division und das Board. Abschließen darf nur die Führung: <em>Bestanden</em>
                oder <em>Nicht bestanden</em>, auf Wunsch mit einem Satz dazu. Das Ergebnis steht danach als Vermerk in
                der Personalakte.</p>
                <p>Agenten, die vor dieser Funktion freigegeben wurden, haben keine Einarbeitung. Für sie startest
                du sie bei Bedarf in der Personalakte von Hand.</p>
                """,
                RoleplayHtml: """
                <p>Der Pate ist der erste Ansprechpartner des Neuen: er nimmt ihn auf Streife mit, zeigt ihm die
                Abläufe und sagt der Führung vor dem Ende der Probezeit, wie er sich macht.</p>
                """),

            new Article("art-interne-tests", "interne-tests", "Interne Tests",
                "Tests für Agenten: zuweisen, ablegen, korrigieren.",
                """
                <p>Unter <em>Interne Tests</em> findest du die Tests, die dir die <strong>Administration Division</strong>
                oder die <strong>Führung</strong> zugewiesen hat. Es ist derselbe Baukasten wie beim Eignungstest der
                Bewerber: Auswahlfragen, Ja/Nein und Freitext, auf Wunsch mit Bearbeitungszeit. Deine eigenen Tests stehen
                unter <em>Meine Tests</em>. Administration Division und Board sehen links außerdem <em>Zuweisungen &
                Korrektur</em> und den <em>Katalog</em>.</p>
                <p>Hat ein Test eine Bearbeitungszeit, startet die Uhr erst, wenn du auf <em>Test jetzt
                starten</em> klickst. Sie läuft dann durch, auch wenn du das Fenster schließt; bei Ablauf wird
                abgegeben, was du eingetragen hast. Deine Antworten werden laufend gespeichert. Steht eine
                <strong>Frist</strong> dabei, wirst du einen Tag vorher und bei Überschreitung erinnert.</p>
                <p>Ein Test kann <strong>Seiten sperren</strong>, etwa die Dienstverordnung bei einem Test über
                sie. Vom Start bis zur Abgabe zeigt jede gesperrte Seite nur einen Hinweis, auch in einem zweiten
                Tab. Die Suche findet dort nichts, der Discord-Bot antwortet nicht dazu, und FIBI ist in dieser Zeit
                ganz gesperrt. Welche Seiten betroffen sind, steht vor dem Start auf der Testseite.</p>
                <p>Manche Tests sind ein <strong>Fragenpool</strong>, etwa die interne Aufstiegsprüfung. Dann
                bekommst du nicht alle Fragen, sondern eine feste Zahl zufällig gezogener, auf Wunsch je Kategorie. Fragen, die
                du in einem früheren Versuch schon hattest, kommen deutlich seltener wieder. Bei Fragen mit Kästchen
                sind mehrere Antworten richtig: Jede richtig angekreuzte bringt Punkte, jede falsch angekreuzte
                zieht welche ab, nie unter null.</p>
                <p>Nach der Korrektur siehst du deine <strong>Punkte</strong>, den Prozentwert und ob du bestanden hast,
                aber nicht, welche Frage falsch war. Das Ergebnis steht als Vermerk in deiner Personalakte. Ist mit dem
                Test ein <strong>Ausbildungsmodul</strong> verknüpft, wird es beim Bestehen automatisch abgehakt.</p>
                <p>Administration Division und Board weisen Tests einzelnen Agenten oder einer Gruppe zu (HRT,
                Administration Division, eine Taskforce oder ab einem Dienstgrad). Wer den Test schon offen hat, wird
                übersprungen. Nach einem nicht bestandenen Test kannst du ihn mit <em>Erneut zuweisen</em> noch einmal
                vergeben; der alte Versuch bleibt sichtbar. Den Katalog teilen sich interne Tests und Eignungstests. Die
                <em>Verwendung</em> am Test legt fest, wohin er vergeben werden darf.</p>
                <p>Im <strong>Test-Editor</strong> stehen links die Fragen, richtige Antworten sind als <em>Richtig</em>
                gekennzeichnet. Mit <em>Bearbeiten</em> öffnest du eine Frage; erst <em>Frage speichern</em> übernimmt die
                Änderungen, <em>Abbrechen</em> verwirft sie. Mit <em>Speichern und nächste</em> legst du viele Fragen
                hintereinander an. Auswahl- und Ja/Nein-Fragen ohne Lösung tragen <em>Unvollständig</em>: sie müssen von
                Hand korrigiert werden. Rechts stehen die <em>Einstellungen</em> des Tests, du änderst sie dort mit
                <em>Einstellungen ändern</em>.</p>
                <p>Unter <em>Fragen je Versuch</em> legst du fest, ob jeder Versuch alle Fragen bekommt, eine feste
                Zahl zufälliger Fragen oder je Kategorie eine feste Zahl. Das geht nur bei Tests, die ausschließlich
                intern verwendet werden.</p>
                <p>In der <strong>Korrektur</strong> steht oben das Ergebnis, darunter jede Frage mit den angekreuzten und
                den richtigen Antworten. Mit <em>Richtig</em> und <em>Falsch</em> bewertest du eine Frage von Hand, bei
                mehreren Punkten auch mit einer Zahl. Unter <em>Zeigen</em> beschränkst du die Liste zum Beispiel auf die
                offenen Fragen. <em>Korrektur abschließen</em> geht, sobald keine Frage mehr offen ist.</p>
                """,
                NavKey: "tests"),

            new Article("art-agenten-verwalten", "agenten-verwalten", "Konten freigeben und verwalten",
                "Wer hereinkommt, mit welchem Dienstgrad und welchen Kennzeichen.",
                """
                <p>Neue Konten gibst du unter <em>Eingang</em> bei den <em>Freigaben</em> mit <em>Freischalten</em> frei.
                Ein frisch angemeldetes Konto steht auf <strong>ausstehend</strong> und sieht nichts, bis jemand es
                freigibt und dabei Dienstgrad und Division setzt. Geben die Administration Division oder das Board frei,
                fragt die Seite von Special Agent bis Special Agent in Charge auch nach dem Department; sonst bleibt es
                offen.</p>
                <p>Wer freigeben darf, hängt vom Dienstgrad ab: das Board und Admins geben jeden Dienstgrad in
                jede Division frei, ein Section Chief oder Deputy Section Chief nur in die eigene Division und
                nur unterhalb von Deputy Section Chief.</p>
                <p>In der <em>Agenten-Verwaltung</em> öffnest du ein Konto und änderst mit <em>Rechte ändern</em>
                Dienstgrad, <strong>Division</strong>, <strong>Department</strong> und <strong>Kennzeichen</strong>. Die
                Division heißt auf der Seite <em>Abteilung</em>. Unter <em>Mehr</em> sperrst du ein Konto oder änderst den
                Namen. Die Division (ID oder HRT) ändern bei einem bestehenden Agenten nur das Board und Admins; das Board
                selbst ergibt sich aus dem Dienstgrad. Das Department (DOA, GIU oder CIU) setzen die Administration
                Division und das Board, hier oder im Personal-Board. Unter <em>Zeigen</em> findest du mit <em>Department
                offen</em>, wer noch keines hat. Kennzeichen sind <em>Admin-Rechte</em>, <em>Administration Division</em>
                und <em>Teamleitung</em>, das ist die Nur-Lese-Aufsicht. Sie sind keine Dienstgrade: Ein Deputy Director
                muss nicht in der Administration Division sein, und ein Special Agent kann es sein.</p>
                <p>Für das <strong>HRT</strong> und ein <strong>Department</strong> gilt dabei eine Schwelle: beides lässt
                sich erst ab dem Dienstgrad <strong>Special Agent</strong> setzen. Bei einem Trainee ist das HRT deshalb
                nicht wählbar, und die Frage nach dem Department fehlt. Wird jemand unter diese Schwelle herabgestuft,
                wechselt er aus dem HRT in die ID und verliert sein Department; das kommt ins Protokoll. Ebenso endet das
                Department mit dem Aufstieg zum Deputy Section Chief: die Führung ist für alle Departments zuständig und
                hat keines. Die <strong>Administration Division</strong> steht dagegen jedem Dienstgrad offen, auch dem
                Trainee, und bleibt bei einer Herabstufung erhalten.</p>
                <p>Die Divisions haben <strong>Platzgrenzen</strong>: Board 4, ID 27, HRT 9. Die Departments haben
                keine. Ist eine Einheit voll, fragt die Seite ausdrücklich nach, bevor jemand darüber hinaus
                eingeteilt wird.</p>
                <p>Jede Änderung an Dienstgrad, Kennzeichen oder Status meldet den Betroffenen einmal ab. Das
                ist kein Fehler: die Rechte stecken in seiner Anmeldung, und sie werden erst beim nächsten
                Anmelden neu ausgestellt.</p>
                """,
                NavKey: "admin.agenten"),

            new Article("art-einzelvergabe", "aap-und-rap-vergeben", "AAP und RAP einzeln vergeben",
                "Einem Agenten eine Freigabe geben, die er nach Dienstgrad und Division nicht hätte.",
                """
                <p>Die meisten Freigaben ergeben sich von selbst: FAP hat jeder Agent mit Dienstgrad, EAP das Board, RAP
                das HRT, AAP die Administration Division, und jedes Department liest seine eigene Stufe. Für alle anderen
                Fälle lassen sich <strong>AAP</strong> und <strong>RAP</strong> einzeln vergeben. Was die Stufen öffnen,
                steht unter <em>Freigabestufen</em>.</p>
                <ul>
                <li><strong>AAP</strong> vergeben und entziehen das Board, Admins und die Administration Division ab
                Deputy Section Chief.</li>
                <li><strong>RAP</strong> vergeben und entziehen das Board, Admins und die Leitung des HRT, also
                Commanding Operator und Deputy Commanding Operator.</li>
                </ul>
                <p>Du vergibst in der Personalakte unter <em>Freigaben</em> oder in der <em>Agenten-Verwaltung</em> auf
                der Seite des Kontos unter <em>Mehr</em> mit <em>Freigabe vergeben</em>. Dabei trägst du ein Ende mit Datum und
                Uhrzeit ein oder schaltest <em>Unbefristet</em> ein. Hat der Agent die Freigabe schon einzeln, ersetzt du
                damit Ende und Begründung. Dir selbst kannst du nichts vergeben. Bei einer gemeldeten Personalbeziehung
                lehnt die Seite Vergabe und Entzug ab.</p>
                <p><strong>Sie endet</strong> mit dem eingetragenen Ende, mit <em>Entziehen</em>, mit einer Kündigung und
                beim Wechsel zu einer Partnerbehörde. Wird eine Kündigung zurückgenommen, kommt sie nicht wieder. Während
                einer Sperre ruht sie nur. Eine Degradierung oder ein Divisionswechsel ändert an ihr nichts, dann musst
                du sie selbst entziehen.</p>
                <p><strong>Lesen</strong> können den Abschnitt der Agent selbst, das Board, Admins, die Administration
                Division und die Nur-Lese-Aufsicht, die Leitung des HRT nur die Vergaben von RAP. Der Agent liest auch die
                Begründung. Eine Benachrichtigung bekommt er nicht, aber er wird nach jeder Änderung einmal
                abgemeldet.</p>
                """,
                Steps:
                [
                    new Step("Badge", "Personalakte öffnen",
                        "Abschnitt Freigaben, dann Freigabe vergeben. In der Agenten-Verwaltung steht es auf dem Konto unter Mehr."),
                    new Step("Event", "Ende festlegen",
                        "Datum und Uhrzeit eintragen oder Unbefristet einschalten. Mit dem Ende endet der Zugriff von selbst."),
                    new Step("LockOpen", "Entziehen",
                        "Im selben Abschnitt neben der Freigabe. Abgelaufene Vergaben bleiben mit dem Wort Abgelaufen stehen."),
                ]),

            new Article("art-bewerbungen", "bewerbungen", "Bewerbungen",
                "Der Weg von außen in die Behörde.",
                """
                <p>Wer zum FIB will, bewirbt sich über den öffentlichen Bereich. Die Bewerbung durchläuft
                feste Stufen: <em>Eingereicht</em>, <em>Sicherheitsüberprüfung</em>, <em>Test</em>,
                <em>Vorstellungsgespräch</em> und am Ende <em>Angenommen</em> oder <em>Abgelehnt</em>.</p>
                <p>Welche <strong>Stellen</strong> offen sind, pflegt die Administration Division auf der Seite
                <em>Bewerbungen</em> links unter <em>Stellen</em>. Eine neue Stelle ist zuerst ein Entwurf. Mit
                <em>Ausschreiben</em> steht sie auf der Karriereseite, mit <em>Schließen</em> oder am Tag nach ihrer Frist
                verschwindet sie dort. Aufgaben, Auswahlschritte, Angebot und Anforderungen schreibst du zeilenweise, eine
                Zeile mit „oder“ am Anfang ist eine Alternative zur Anforderung davor.</p>
                <p>Ist eine Stelle für <strong>Agenten im Dienst</strong> ausgeschrieben, kannst du dich selbst darauf bewerben:
                auf der Karriereseite mit einem kurzen Formular, dein Zugang bleibt dabei wie er ist. Im Eingang steht die
                Bewerbung als <em>Intern</em>, eine Ablehnung sperrt dich nicht. Deine eigene Bewerbung siehst du nur in deinem
                Bereich, auch wenn du sonst Bewerbungen bearbeitest.</p>
                <p>Daneben gibt es die <strong>mündliche Bewerbung</strong>: dasselbe Formular ohne Anschreiben und ohne
                Anhang. Ihre Stufen sind <em>Eingereicht</em>, <em>Sicherheitsüberprüfung</em>, <em>Vorstellungsgespräch</em>
                und <em>Angenommen</em>, ganz ohne Test. Wie bei der schriftlichen entsteht das Dokument zur
                Sicherheitsüberprüfung, sobald du sie übernimmst oder die Überprüfung startest; für mündliche Bewerbungen
                kannst du unter <em>Automatik</em> eine eigene, kürzere Vorlage wählen. Ist sie bestanden, geht es zum
                Gespräch, und erst dann kann sie angenommen werden. Ältere mündliche Bewerbungen, die schon im Gespräch
                ohne Überprüfung stehen, schickst du von dort in die Sicherheitsüberprüfung. Ob die Karriereseite neben
                <em>Schriftlich bewerben</em> auch <em>Mündlich bewerben</em> anbietet, schaltest du ebenfalls unter
                <em>Automatik</em>. Ist es ausgeschaltet, laufen begonnene mündliche Bewerbungen normal weiter. In der
                Übersicht trägt sie den Hinweis <em>Mündlich</em>.</p>
                <p>Im Gespräch bewertet jeder, der dabei war, den Bewerber im Abschnitt <strong>Bewertung</strong> der
                Bewerbung: je Kategorie eine Zahl von 1 bis 10. Daraus entsteht der Score, der Schnitt über alle aktiven
                Kategorien. Schnitt und die Bögen der anderen siehst du erst, wenn du selbst bewertet hast, damit sich
                niemand an fremden Noten orientiert; nach der Entscheidung sehen ihn alle. Deinen Bogen änderst du, bis
                die Bewerbung abgeschlossen ist. Die Kategorien pflegst du auf der Seite <em>Bewerbungen</em> links unter
                <em>Bewertung</em>. Der Bewerber sieht von alldem nichts.</p>
                <p>Abschicken kann eine Bewerbung nur, wer auf dem Discord-Server des FIB ist; wer es nicht ist, sieht
                im Formular den Einladungslink, den Admins in den <em>Einstellungen</em> unter
                <em>Direktnachrichten</em> pflegen. Antwortet Discord nicht, geht die Bewerbung trotzdem durch.</p>
                <p>Bearbeitet wird sie von der <strong>Administration Division</strong> und dem Board. Es gibt einen
                Schriftwechsel mit dem Bewerber; er sieht dabei nie den Namen des Agenten, der ihm schreibt: Die
                Anschreiben sind so gebaut, dass der Name automatisch geschwärzt wird.</p>
                <p>Oben auf der Bewerbung siehst du, in welchem Schritt sie steht und was bei den Schritten davor
                herauskam. Darunter steht der <strong>nächste Schritt</strong> mit genau dem Knopf dafür, alles Seltenere
                liegt unter <em>Mehr</em>. Rechts liegt das Anschreiben in Kurzform, ein Klick öffnet es ganz. Links
                findest du alles Übrige: Angaben, Sicherheitsüberprüfung, Test, Bewertung, Nachrichten und unter
                <em>Entscheidung</em> die Notiz und die Bewerbungssperre. Bei den Nachrichten wählst du, ob sie an den
                Bewerber geht oder intern bei Administration Division und Board bleibt.</p>
                <p>Gehört zu einer Bewerbung noch ein <strong>Vorgang</strong>, schließt er sich mit der Entscheidung von
                selbst. In seinem Zeitstrahl steht dann nur, dass entschieden ist, nicht wie. Nimmst du die Entscheidung
                zurück, geht auch der Vorgang wieder auf, außer jemand hat ihn inzwischen von Hand geändert.</p>
                <p>Der Bewerber sieht außerdem einen <strong>vergröberten Status</strong>: Test und Vorstellungsgespräch
                erscheinen ihm als eine Stufe, das <em>Auswahlverfahren</em>. Sonst wüsste er nach dem Weiterrücken, dass
                er den Test bestanden hat, bevor die Entscheidung gefallen ist.</p>
                <p>Eine angenommene oder abgelehnte Bewerbung holst du mit <em>Wieder öffnen</em> zurück und wählst
                dabei den Schritt, in dem sie weiterläuft. War sie abgelehnt, fällt die 14-Tage-Sperre weg. Die alte
                Entscheidung bleibt im internen Thread stehen. In der Übersicht findest du jede Bewerbung über die
                Suche nach Name, Aktenzeichen, Bearbeiter oder Arbeitgeber.</p>
                <p>Unter <em>Angaben</em> steht bei <em>Darf gestreamt werden</em>, ob der Bewerber einem
                <strong>Stream</strong> seiner Bewerbung zugestimmt hat. Steht an der Bewerbung <em>Nicht streamen</em>,
                bleibt die Bearbeitung, auch das Gespräch, aus dem Stream heraus. Ältere Bewerbungen zeigen <em>Keine
                Angabe</em>; dann fragst du im Schriftwechsel nach.</p>
                <p>Ist <em>Bewerber</em> in den <em>Einstellungen</em> unter <em>Direktnachrichten</em> eingeschaltet, schreibt der Bot
                dem Bewerber kurz in Discord: wenn seine Bewerbung eingegangen ist, ein Test freigegeben wurde oder
                abgelaufen ist, eine neue Nachricht da ist und wenn es einen neuen Stand gibt. Jede Nachricht ist ein
                fester Satz mit Link ins Portal. Sie nennt nie einen Namen, einen Dienstgrad, ein Ergebnis oder einen
                Grund, und der neue Stand sagt nicht, welcher es ist. Der Schritt vom Test zum Vorstellungsgespräch löst
                keine Nachricht aus, denn der Bewerber sieht beide als eine Stufe. Hat er Direktnachrichten gesperrt,
                bleibt ihm die Glocke im Portal; im Kanal taucht nichts dafür auf. Hat der Bewerber auf seiner Statusseite
                Benachrichtigungen fürs Handy eingeschaltet, kommt derselbe feste Satz auch dorthin, unabhängig vom
                Discord-Schalter.</p>
                """,
                DiagramKey: "bewerbung-ablauf",
                NavKey: "bewerbungen",
                Steps:
                [
                    new Step("Inbox", "Bewerbung sichten",
                        "Neue Bewerbungen stehen im Eingang. Lies zuerst, ob eine Sperre am Discord-Konto liegt."),
                    new Step("Security", "Sicherheitsüberprüfung",
                        "Gibt es eine Personenakte? Gibt es Verbindungen, die gegen eine Einstellung sprechen?"),
                    new Step("Quiz", "Test zuweisen",
                        "Der Eignungstest läuft mit Zeitlimit. Die Uhr startet, wenn der Bewerber auf „Test starten“ klickt."),
                    new Step("RecordVoice", "Gespräch führen",
                        "Termin über den Schriftwechsel abstimmen. Der Bewerber sieht weiter nur „Auswahlverfahren“."),
                    new Step("HowToReg", "Entscheiden",
                        "Annehmen legt das Konto an. Ablehnen und Schließen sperren das Discord-Konto für 14 Tage."),
                ]),

            new Article("art-eignungstest", "eignungstest", "Der Eignungstest",
                "Fragen, Zeitlimit und was beim Zurücksetzen passiert.",
                """
                <p>Der <strong>Eignungstest</strong> ist ein Fragebogen, den ein Bewerber im Rahmen seiner Bewerbung
                ausfüllt. Die Fragen pflegt die Administration Division; es gibt Auswahlfragen, Ja/Nein-Fragen und
                Freitextfragen.</p>
                <p>Eine Bewerbung kann <strong>mehrere Tests</strong> bekommen, etwa den Einstellungstest und den
                psychologischen Eignungstest, jeden aber nur einmal. Jeder Test hat eine eigene Uhr, eine eigene
                Korrektur und einen eigenen Knopf im Portal des Bewerbers. Eine Frage mit 0 Punkten, zum Beispiel
                eine Selbsteinschätzung, musst du nicht bewerten.</p>
                <p>Der Test hat eine <strong>Bearbeitungszeit</strong>. Sie beginnt in dem Moment, in dem der Bewerber die
                Fragen zum ersten Mal abruft, nicht, wenn du ihn freigibst. Braucht jemand aus gutem Grund länger, kannst
                du in der Bewerbung mit <em>Zeit verlängern</em> Minuten dazugeben, ohne den Test neu zu starten.</p>
                <p>Mit <em>Test neu freigeben</em> verwirfst du die bisherigen Antworten dieses einen Tests, und
                seine Zeit beginnt neu. Du musst dafür eine Begründung eintragen. Es gibt je Test nur einen
                laufenden Versuch, sei also sicher.</p>
                <p>Mit <em>Korrigieren</em> auf der Seite <em>Bewerbungen</em>, links auch unter <em>Korrektur</em>,
                korrigierst du abgegebene Tests, ohne zu sehen, von wem sie sind. Jede Abgabe trägt nur ein Kürzel; Name
                und Aktenzeichen erscheinen erst, wenn du die Korrektur abgeschlossen hast.</p>
                """),

            new Article("art-sperren", "bewerbungssperren", "Bewerbungssperren",
                "Wer 14 Tage draußen bleibt und warum das automatisch geht.",
                """
                <p>Drei Dinge lösen eine <strong>Sperre von 14 Tagen</strong> aus: eine abgelehnte Bewerbung,
                eine geschlossene Bewerbung und eine nicht bestandene Sicherheitsüberprüfung. Die Sperre wird
                automatisch gesetzt, niemand muss daran denken.</p>
                <p>Sie hängt am <strong>Discord-Konto</strong>, nicht am Namen. Ein neuer Name mit demselben
                Konto kommt also nicht durch.</p>
                <p>Daneben gibt es die <strong>Blacklist</strong>: eine dauerhafte Sperre, die von Hand gesetzt
                wird. Sie ist für die Fälle gedacht, in denen es nicht um Eignung geht, sondern um etwas
                Grundsätzliches.</p>
                """),

            new Article("art-partner", "partner-freigaben", "Partnerbehörden",
                "LSPD, DoJ, LSMD und Parlament und was sie sehen dürfen.",
                """
                <p>Konten von <strong>Partnerbehörden</strong> sind keine FIB-Agenten. Sie sehen standardmäßig
                <strong>nichts</strong>, und das ändert sich nur durch ausdrückliche Freigaben.</p>
                <p>Eine Akte wird auf zwei Wegen freigegeben:</p>
                <ul>
                <li>Die <strong>Einzelfreigabe</strong> gibt eine bestimmte Akte für eine Behörde oder ein
                einzelnes Konto frei.</li>
                <li>Die <strong>Regelfreigabe</strong> gibt alle passenden Akten eines Typs frei, auch die, die erst
                später angelegt werden. Beim Parlament sind das zum Beispiel alle Badfraks und deren aktuelle
                Mitglieder.</li>
                </ul>
                <p>Jedes Partnerkonto gehört zu einer <strong>Einheit</strong> seiner Behörde, bei der DoJ etwa SID, State
                Attorney Office oder Chief. Beide Freigaben gehen an eine Behörde, eine Einheit oder ein einzelnes Konto.
                Die <strong>Typ-Erlaubnis</strong> je Einheit schränkt danach nur noch ein; sie gibt nichts frei. Ein
                Partner sieht nur Akten der Freigabestufe <em>Offen</em>, auch FAP bleibt im FIB. Gibst du eine Akte auf
                FAP frei, wird sie nach einer Rückfrage auf <em>Offen</em> gestuft. Bekommt eine freigegebene Akte eine
                andere Stufe, verschwindet sie sofort für den Partner. Ein Konto kann als <strong>Leitung</strong> seiner
                Einheit markiert sein; ob eine Leitung alle Ermittlungen der beteiligten Taskforces sieht, stellt die
                Einheit ein.</p>
                <p>Eine Einzelfreigabe lässt sich <strong>befristen</strong>: beim Freigeben wählst du
                1 Tag, 7 Tage, 30 Tage, ein Datum oder unbegrenzt. Mit dem Ablauf endet der Zugriff sofort; im
                Verlauf der Akte steht, dass die Freigabe abgelaufen ist. Die Frist lässt sich später
                verlängern oder verkürzen. Wer eine Freigabe beantragt, kann ein Ende vorschlagen.</p>
                <p>In den <em>Einstellungen</em> unter <em>Partnerbehörden</em> steht außerdem, welche Inhalte eine Behörde
                <strong>nie</strong> sieht, zum Beispiel Doks und Befragungen. Das schlägt jede Freigabe, auch eine
                Einzelfreigabe mit „Ganze Akte“.</p>
                <p>Je Behörde lassen sich dort auch <strong>Funktionen</strong> freischalten: die FIBI-Rechtsauskunft,
                Beziehungsgraph, Funkplan, Lageberichte und Anfragen. Die Rechtsauskunft kennt nur die Gesetzbücher; ihr
                Wochenkontingent je Konto legt der KI-Eigner fest. Graph und Funkplan zeigen einem Partner nur, was für
                ihn freigegeben ist; Lageberichte bekommt er ohne Doks, ohne Namen von Personen und ohne Finanzen.</p>
                <p>Über <em>Freigaben anfragen</em> bittet eine Behörde in eigenen Worten um weitere Akten. Die Anfrage
                landet im <em>Eingang</em> bei den <em>Freigaben</em> unter <em>Partner fragen</em>. Wer sie genehmigt,
                wählt die passende Akte aus und gibt sie damit frei; die Behörde bekommt Bescheid.</p>
                <p>Partner dürfen wenig schreiben: Dokumente, Quellen, Beiträge im Taskforce-Chat, Anfragen und in
                <em>Ermittlungen</em>, an denen sie beteiligt sind, die Abschnitte, die sie bearbeiten dürfen. Alles
                andere ist für sie nur zu lesen.</p>
                """,
                DiagramKey: "partner-freigabe",
                NavKey: "admin.freigaben"),

            new Article("art-organigramm", "organigramm", "Organigramm",
                "Wer über wem steht und was man davon außen sieht.",
                """
                <p>Das <strong>Organigramm</strong> findest du auf der Seite <em>Personal</em> links. Es zeigt den Aufbau
                der Behörde als Baum: oben das <strong>Board of Directors</strong>, darunter die ID und das HRT, jeweils
                mit den besetzten Plätzen. Unter der ID stehen DOA, GIU, CIU und <em>Ohne Department</em>. Links wählst du
                einen Teil des Hauses, dort gibt es auch die Administration Division und die genehmigten Taskforces.
                <em>Ganzes Haus zeigen</em> bringt dich zurück. Intern zeigt es alle aktiven Agenten mit ihrem Codenamen;
                im HRT stehen die HRT-Titel wie Operator oder Commanding Operator.</p>
                <p>Nach außen gibt es stattdessen die öffentliche Seite <strong>Mitarbeiter</strong>. Dort steht
                nur die Führung ab Deputy Section Chief, nach Dienstgrad geordnet, mit Klarname, Foto und Telefonnummer,
                und nur, wer sich dafür eingeschaltet hat. Alle anderen Agenten, Teamleitungen und Partnerbehörden
                erscheinen dort nie.</p>
                <p>Telefonnummer und Foto trägt die Führung in den <em>Einstellungen</em> unter <em>Mitarbeiterliste</em>
                ein; ohne Nummer steht keine dabei, ohne Foto zeigt die Karte die Initialen. Das Foto ist eine eigene
                Kopie, dein Profilbild geht nie nach außen. Wer befördert, degradiert oder entlassen wird, wandert nach
                spätestens einer halben Minute an die richtige Stelle oder verschwindet, samt Foto.</p>
                <p>Ob du als Führung dort stehst, entscheidest du in deinem <em>Profil</em> unter
                <em>Mitarbeiterliste</em>. Anfangs ist der Schalter aus, du stehst also nicht dort, bis du ihn
                einschaltest; schaltest du ihn wieder aus, fehlst du sofort, mit Karte und Foto. Die Seite verrät
                nicht, dass jemand fehlt. So wirkt die Liste vollständig, und ein Name, der draußen die Runde macht,
                aber dort nicht steht, gilt schnell als erfunden.</p>
                """,
                NavKey: "organigramm"),

            new Article("art-kasse", "kasse", "Die Kasse",
                "Zwei Konten, drei Buchungsarten, ein Beleg.",
                """
                <p>Die <strong>Kasse</strong> führt zwei getrennte Konten: <strong>Schwarzgeld</strong> und
                <strong>Grüngeld</strong>. Jede Bewegung ist eine Buchung mit Betrag und Datum,
                auf Wunsch auch mit dem Grund.</p>
                <p>Es gibt drei Arten: <em>Einzahlung</em>, <em>Auszahlung</em> und <em>Stand setzen</em>. Die dritte
                setzt das Konto auf einen Wert. Sie ist für die Fälle da, in denen die Buchhaltung auseinandergelaufen
                ist, und steht nur der Führung offen.</p>
                <p>Einzahlen darf jeder Agent. Auszahlen darfst du ab <strong>Senior Special Agent</strong>; die
                Auszahlung steht dann immer auf deinem eigenen Namen. Nur die Führung bucht eine Auszahlung für
                jemand anderen ein.</p>
                <p>Der Kontostand ergibt sich aus den Buchungen. Jede Zahl lässt sich bis zu ihrer Buchung
                zurückverfolgen.</p>
                """,
                NavKey: "kasse"),

            new Article("art-finanzierungen", "finanzierungen", "Finanzierungen",
                "Geld für die eigene Ausrüstung beantragen.",
                """
                <p>Eine <strong>Finanzierung</strong> ist ein Antrag auf Geld aus der Kasse, für Ausrüstung, Fahrzeuge,
                einen Einsatz. Du stellst ihn selbst; die Führung entscheidet.</p>
                <p>Jeder Agent hat ein <strong>Monatsbudget</strong>. Ein genehmigter Antrag reserviert davon, die
                Auszahlung bucht es ab. Deinen Stand siehst du unter <em>Meine Anträge</em>. Wie hoch das Budget ist und
                welche Positionen du beantragen kannst, hängt an deiner Division und deinem Dienstgrad; das Board richtet
                sich nach seiner Heimatdivision.</p>
                <p>Was du beantragen kannst, steht links im <em>Katalog</em>, <em>Neuer Antrag</em> stellt den Antrag. Er
                wird nicht mitgeliefert, sondern von der Führung gepflegt, mit Preis, Zuschussanteil und Mindestdienstgrad
                je Position, getrennt für die ID und das HRT. Was die Fraktionskasse übernimmt und in welcher Menge,
                regelt die <em>Dienstverordnung</em> (unten unter <em>Hilfe</em>).</p>
                <p>Mit dem <strong>Gehalt</strong> hat das Monatsbudget nichts zu tun: Es ist ein Rahmen für
                Anträge, kein Lohn. Gehalt zahlt die Seite nicht aus.</p>
                <p>Begründe den Antrag so, dass er ohne Rückfrage entschieden werden kann. Ein Antrag ohne
                Zweck bleibt liegen.</p>
                """,
                NavKey: "finanzierungen"),

            new Article("art-verpflegung", "verpflegung", "Verpflegung",
                "Essen und Trinken aus dem Bestand anfordern.",
                """
                <p>Unter <strong>Verpflegung</strong> forderst du Essen und Getränke an, die das FIB in der
                Asservatenkammer vorrätig hat. Unter <em>Neue Anforderung</em> wählst du aus dem <em>Katalog</em> und
                gibst die Menge an; die Führung entscheidet und kann einzelne Positionen kürzen.</p>
                <p>Jeder Agent hat ein <strong>Wochenlimit</strong>, getrennt für Essen und für Trinken. Die Woche beginnt
                am Montag. Eine angenommene Anforderung zählt gegen das Limit der Woche, in der sie angenommen wurde;
                deinen Stand siehst du unter <em>Meine Anforderungen</em>. Wie hoch die Limits sind, hängt an deiner
                Division und deinem Dienstgrad, die Führung kann für einzelne Agenten eigene Werte setzen. Über das Limit
                hinaus geht eine Anforderung nur mit einer Begründung der Führung.</p>
                <p>Ausgegeben wird ab Senior Special Agent. Die Ausgabe bucht die genehmigten Mengen als
                <strong>Herausnahme aus dem FIB-Bestand</strong> der Asservatenkammer, mit dem Aktenzeichen der
                Anforderung in der Notiz. Liegt zu wenig auf Lager, lässt sich nicht ausgeben. Eine falsche
                Ausgabe storniert die Führung an der Anforderung, nicht in der Asservatenkammer; der Bestand
                stimmt danach wieder.</p>
                <p>Was im Katalog steht, pflegt die Führung: Jede Position ist ein Gegenstand der
                Asservatenkammer, als Essen oder Trinken eingeordnet und mit einer Höchstmenge je Anforderung.</p>
                """,
                NavKey: "verpflegung"),

            new Article("art-ausscheiden", "ausscheiden", "Ausscheiden aus der Behörde",
                "Kündigung, Sperrung und was mit den Akten passiert.",
                """
                <p>Wenn ein Agent die Behörde verlässt, wird sein Konto nicht gelöscht, sondern
                <strong>beendet</strong>. Der Grund und das Datum stehen in der Personalakte.</p>
                <p>Das Konto verliert damit jeden Zugriff, verschwindet aus allen Auswahllisten, bleibt aber in den
                Protokollen und an seinen Akten sichtbar. Das muss so sein: sonst wäre die Nachvollziehbarkeit von Monaten
                Arbeit weg.</p>
                <p>Kündigen und eine Kündigung zurücknehmen dürfen die Führung und die <strong>Administration
                Division</strong>. Ohne Führungsrang kündigt die Administration keine Führungskräfte, keine Admins und
                keine eigenen Mitglieder, das bleibt bei der Führung. Wer mit dem Betroffenen in einer gemeldeten
                Personalbeziehung steht, kündigt ihn nicht.</p>
                <p>Was noch an ihm hängt, übergibt die Führung oder die Administration mit <em>Arbeit übergeben</em> in
                seiner Personalakte, auf dem Überblick oder unter <em>Mehr</em>, an Nachfolger. Nach einer Kündigung
                öffnet sich das Fenster von selbst. Es listet alles Offene: seine Reminder und Aufgaben, die Vorgänge,
                Operationen, Taskforces, Fraktionen, Personengruppen und Parteien, denen er zugeteilt ist, und die
                V-Personen, die er führt. Zuerst wählst du den <strong>Nachfolger für alles</strong>. Im nächsten Schritt
                gibst du einzelne Einträge jemand anderem oder wählst sie ab. Eine Leitung oder Taskforce-Rolle geht mit
                über, außer der Nachfolger hat dort schon eine eigene.</p>
                <p>Einzeln vergebene Freigaben (<strong>AAP</strong> und <strong>RAP</strong>) enden mit der Kündigung und
                kommen auch nicht zurück, wenn sie zurückgenommen wird.</p>
                <p>Zwei Dinge gehen nicht über, sondern enden mit dem Ausscheiden: offene
                <strong>Finanzierungsanträge</strong> und <strong>Verpflegungsanforderungen</strong> werden zurückgezogen
                oder abgelehnt, weil Auszahlung und Ausgabe an den Antragsteller gingen, und seine Teilnahme an künftigen
                <strong>Terminen</strong> wird gestrichen. Einträge in Akten, die du selbst nicht öffnen darfst, zählt das
                Fenster nur mit und lässt sie, wie sie sind. Abgewählte Zeilen erscheinen beim nächsten Öffnen wieder; mit
                <em>Abbrechen</em> schiebst du die Übergabe auf und startest sie später wieder in der Personalakte. Jeder
                Nachfolger bekommt eine Meldung, was er übernommen hat.</p>
                <p>Die <strong>Dienstnummer</strong> eines Gekündigten ist sofort wieder frei. Wird die Kündigung
                zurückgenommen und trägt die Nummer inzwischen jemand anderes, wählt der Zurückgekehrte eine neue.</p>
                <p>Kommt jemand zurück, meldet er sich mit demselben Discord-Konto an und findet seine Personalakte vor.
                Eine Kündigung sperrt nicht für neue Bewerbungen, eine Wiedereinstellung bleibt also möglich. Soll jemand
                nie wieder eingestellt werden, setzen die Administration Division oder das Board im Bewerbungswesen von
                Hand eine Sperre.</p>
                """,
                Steps:
                [
                    new Step("PersonOff", "Kündigung eintragen",
                        "In der Personalakte, mit Begründung. Das Konto verliert sofort jeden Zugriff."),
                    new Step("MoveDown", "Arbeit übergeben",
                        "Das Fenster öffnet sich danach von selbst. Nachfolger wählen, dann einzelne Einträge ändern."),
                    new Step("NotificationsActive", "Nachfolger informiert",
                        "Jeder Nachfolger bekommt eine Meldung mit dem, was er übernommen hat."),
                ]),
        ]);
}
