# ngBVA - Teileverwaltung

## Technische Anforderung
Für die Datenhaltung soll PostgresSQL zum Einsatz kommen. Es soll ein Service mit Rest und MCP Schnittstelle für den Zugriff auf die Datenbank erstellt werden. Dafür soll C# und das Entity Framework zum Einsatz kommen. Die Oberfläche soll mit Blazor umgesetzt werden. Jede Schicht läuft in einem Docker Container. Für die Gestaltung soll das E&S GmbH Design zum Einsatz kommen, falls es nicht ausreichend ist. Soll es weiter entwickelt werden [Design](..\__esDesign..\).

## Fachliche Anforderung
Die Software soll bei der Reparatur und Fertigung von elektronischen Komponenten unterstützen, in dem es die Verwaltung von Teilen und die Bestandsführung übernimmt. Weiter soll eine Workflow-geführter Reparatur Prozess entstehen.

### Teile-Verwaltung
Es kann zu Bauteilen mit bestimmten Merkmalen ein Bestand verwaltet werden. An einem Lagerort können verschiedenartige Teile gelagert werden. Ein Teil gehört zu einer Teile-Familie. Die Teile-Familie Einträge bilden eine Hierarchie. Bsp. unterhalb der Teile-Familie elektrisches Bauteil gibt es die Teile-Familie Widerstand. Eine Teile-Familie definiert die Merkmale der zugeordnenten Teile. Eine untergeordnete Teile-Familie erbt die Merkmal der übergeordneten Teile-Familie. Es können Teile zu einer Stückliste zusammengefasst werden. In einer Stückliste können Teile zusammengefasst werden, die für einen bestimmten Reparatur Vorgang benötigt werden. Dabei kann angegeben werden, ob die Bauteile immer benötigt werden (Bauteile wie Elkos, die immer getauscht werden), oder ob sie nur für ein bestimmtes Fehlerbild benötigt werden.

![Screenshot alte Version Teile](screenshot_bva_teile.jpg)
Die Software soll sich an den Masken der alten Version orientieren, um einen Umstieg möglist einfach zu gestalten. Die Teile-Suche soll aber zukünftig verstärkt über die Merkmale der Teile-Familie gesteuert werden. Ist die Teile-Familie ausgewählt, gibt es Filtermöglichkeiten für die einzelnen Merkmale. Es soll Shortcuts (Buttons) für häufig verwendete Teile-Familen geben z.b. Elko, Schraube.


**Ziel:**: Finden von Bauteilen für eine Reparatur und Bestandsführung. Prüfung, ob für einen Auftrag ausreichend Bauteile vorhanden sind. 
### Auftrag-Verwaltung
Der betriebswirtschaftliche Ablauf eines Auftrages ist für alle Arten von Leistungen der gleiche.

1.) (optional) Angebot Erstellung 
2.) (optional) Auftrag Eingang 
3.) Rechnung erstellen (optional Versand)
4.) Zahlungseingang

Es werden unterschiedliche Arten von Leistungen angeboten. Aktuell sind das Reparatur, Produkte wie Akkus und Dienstleistungen. Die Arten von Leistungen sollten in einer hierarchischen Baumstruktur strukturiert werden können. (z.B. Reparatur.SMT oder Produkt.Akku)

Notwendige Stammdaten:

aufKunde - enthält die Kundenstammdaten, dazu gehören Rechnungs- und Lieferanschrift, Verfahren der Rechnungserstellung, Lieferanten-Nr.,  Umsatzsteuerident und eine Kundenname
aufLeistung - enthält Name und Art der Leistung, einen Rechnungs- und Lieferschein-Text. Bei einer Reparatur gibt es auch einen Reparatur-Text. Bei einer Reparatur- bzw. Produkt kann eine Stückliste hinterlegt werden.
aufLeistungKategorie - dies dient zur Strukturierung der Leistungen in einer Baumstruktur. An der LeistungsKategorie wird konfiguriert, ob es eine Reparatur, Produkt oder Dienstleistung handelt.

**Ziel** : Erstellung eines Angebotes, einer Rechnung, eines Lieferscheines und den Etiketten für den Versand. Exportierung einer Preisliste für die Web-Site.

Der Auftrags-Worklfow für eine Reparatur läuft wie folgt ab:

1. (optional) schriftlicher Auftrags-Eingang - Anlage Auftrag, Prüfung der Bauteil Verfügbarkeit. 
2. zu reparierende Komponenten gehen ein - Abgleich, ob versendete Komponenten mit Auftrag übereinstimmen (wenn vorhanden). Jede Komponente erhält über einen Label-Drucker eine eindeutige Kennung. Im Klartext ist Buchstabenkennung für Kunde, Buchstabenkennung für Typ und eine eindeutige Nummer. Im QR Code ist zusätzlich das Datum festgehalten. Eine Karte, die bereits von uns repariert wurde, enthält bereits eine Code und muss gepürft werden, ob Garantie-Leistung
3. (optional) bei manchen Teilen wird zunächst eine Eingangsprüfung vorgenommen, dies ist nicht bei allen Teilen notwendig. Bei Rückläufern, also Teile die innerhalb einer gewissen Zeit zurückkommen, ist diese Prüfung immer notwendig.
4.) Reparatur der Komponenten (erste Iteration erstmal Pflicht-Bauteile tauschen)
5.) Prüfung im Testfeld nach Vorgabe (falls es noch nicht funktioniert - ggf. mit KI Unterstützung bereits durchgeführte Reparatur Lebensläufe auf ähnliche Fehler und ggf. Lösung vorschlagen)

Notwendige Stammdaten:

Stückliste pro Leistung/Komponente
Prüfungplanung pro Komponente

**Ziel**: Workflow-geführter Reparatur-Prozess, mit Dokumentation des Vorgangs, ggf. Information von Kunden über Fortschritt, Fehlerbehebungs-Vorschlag mit KI aus bereits durchgeführten Reparaturen.


### Druckbare Dokumente
Dokumente wie die Stückliste werden als PDF erzeugt. Kopf und Fuß sind über Drucklayouts konfigurierbar.

### Dokumentenverwaltung
Es können Dokumente an unterschiedliche Entiäten angehängt werden, z.B. ein Datenblatt für ein Tei oder ein Screenshot für ein Reparatur-Lebenslauf oder eine Arbeitsanweisung bei einem Prüfschritt.

## Datenmodell

### Entitäten Teile-Verwaltung

Die Bestände ergeben sich aus der Summe der Buchungen zu einem Teil und Lagerort. Stammdaten haben ein Aktiv-Kennzeichen. Ein Stammdatensatz kann nicht gelöscht werden, er kann nur deaktiviert werden. Ein deaktivierter Stammdatensatz wir nicht angezeigt.

Ausnahmen und Regeln:

- Abhängige Entitäten (teiFamilieMerkmal, teiTeilMerkmal, teiStuecklistePos, teiLieferantTeil) haben kein AktivKz und können direkt gelöscht werden.
- teiMerkmalWert hat kein AktivKz und kann nicht gelöscht werden. Ein Katalogwert wird nicht angezeigt, wenn er nur noch inaktiven Teilen zugeordnet ist.
- teiEinheit hat kein AktivKz. Eine Einheit kann gelöscht werden, solange sie bei keinem Teil verwendet wird und keine Standardeinheit ist.
- Die Einheit wird beim Teil zusammen mit der Zahl aus dem Einheiten-Katalog gewählt. Am Merkmal kann eine Standardeinheit hinterlegt werden, die beim Teil vorausgewählt ist. Die Suche rechnet über den Faktor um, 1000 nF und 1 µF sind also gleich.
- Die Bezeichnungen von teiTeil, teiLagerort und teiStueckliste sind eindeutig.
- Ein Teil oder Lagerort mit Restbestand kann nicht deaktiviert werden.
- Eine Umbuchung wird als Abgang und Zugang gebucht.
- Der Bestand eines Teils an einem Lagerort darf nicht negativ werden.
- Eine Buchung kann nicht gelöscht werden. Korrekturen erfolgen über eine Gegenbuchung.
- Dokumente sind immer PDF, Bilder JPG, PNG oder WebP, höchstens 20 MB. Die Dateien liegen in der Dokumentenablage, die Datenbank enthält den Pfad. Beim Entfernen wird nur das AktivKz zurückgesetzt.

| Entität | Stammdaten | Beschreibung | Wichtige Attribute | Beziehungen |
|---|:---:|---|---|---|
| **teiTeil** | Ja | Bauteil, zu dem ein Bestand geführt wird | Bezeichnung, Beschreibung, min. Bestand, max. Bestand, AktivKz | gehört zu einer teiFamilie;  |
| **teiFamilie** | Ja | Hierarchische Gruppierung von Teilen, z.B. elektrisches Bauteil → Widerstand | Bezeichnung, AktivKz | hat optional eine übergeordnete Teile-Familie; definiert Merkmale und erbt die der übergeordneten Familien |
| **teiMerkmal** | Ja | Eigenschaft, die alle Teile einer Teile-Familie haben, z.B. Kapazität. Merkmale können Attributiv (feste Werte Katalog) oder Variabel sein (nummerischen Wert) | Bezeichnung, Typ (variabel/attributiv), je nach Typ Verweis auf Einheiten-Katalog mit optionaler Standardeinheit oder auf Merkmal-Katalog, AktivKz | kann über teiFamilieMerkmal in mehreren teiFamilie genutzt werden |
| **teiFamilieMerkmal** | Ja | Zuordnung, welche Merkmale eine Teile-Familie definiert |  | gehört zu einer teiFamilie und einem teiMerkmal (Kombination eindeutig) |
| **teiTeilMerkmal** | Ja | Konkreter Wert eines Merkmals bei einem Teil, z.B. Kapazität = 100 µF | je nach Typ des Merkmals Zahlenwert mit gewählter Einheit, Text oder Verweis auf Katalogwert | gehört zu einem teiTeil und einem teiMerkmal (Kombination eindeutig); optional Verweis auf teiMerkmalWert oder teiEinheit |
| **teiMerkmalKatalog** | Ja | Katalog für attributive Beschreibung | Bezeichnung, AktivKz | kann in mehrere teiMerkmal Tabellen genutzt werden |
| **teiMerkmalWert** | Ja | Katalogwerte | Wert | bezieht sich immer auf einen teiMerkmalKatalog |
| **teiEinheitKatalog** | Ja | Einheiten einer Größe, z.B. für die Kapazität pF, nF, µF, mF, F | Bezeichnung, AktivKz | kann in mehreren teiMerkmal genutzt werden |
| **teiEinheit** | Ja | Einzelne Einheit mit Umrechnung in die Basiseinheit, z.B. µF = 0,000001 F | Bezeichnung, Faktor | bezieht sich immer auf einen teiEinheitKatalog (Bezeichnung je Katalog eindeutig) |
| **teiLagerort** | Ja | Platz, an dem (verschiedenartige) Teile gelagert werden, z.B. A_O_(B/8) | Bezeichnung, AktivKz |  |
| **teiBuchung** | Nein | Zu- oder Abgang, der einen Bestand verändert | Buchungsart, Menge, Zeitpunkt, Benutzer, Bemerkung | bezieht sich immer auf teiTeil und teiLagerort |
| **teiStueckliste** | Ja | Zusammenfassung der Teile für einen bestimmten Reparatur-Vorgang | Bezeichnung, Beschreibung, GeaendertAm (letzte Änderung an Stückliste oder Positionen, per Trigger gesetzt), AktivKz | hat Stücklisten-Positionen, optional eine teiStuecklisteKategorie |
| **teiStuecklisteKategorie** | Ja | Kategorie zum Filtern der Stücklisten, z.B. Reparatur | Bezeichnung (eindeutig), AktivKz | wird Stücklisten zugeordnet |
| **teiStuecklistePos** | Ja | Einzelnes Teil innerhalb einer Stückliste | Menge, Position, Variante (z.B. Fehlerbild, leer = immer benötigt) | gehört zu einer teiStueckliste und einem teiTeil |
| **teiLieferant** | Ja | Bezugsquelle für Teile, z.B. SCHUKAT | Name, Kontaktdaten, AktivKz | hat Lieferanten-Artikel |
| **teiLieferantTeil** | Ja | Angebot eines Lieferanten für ein Teil | Artikelnummer, Einzelpreis | gehört zu einem Lieferanten und einem Teil |
| **dokArt** | Ja | Art eines Dokuments, z.B. Datenblatt oder Bild | Bezeichnung, IstBild, AktivKz |  |
| **dokDokument** | Ja | Bild oder PDF-Dokument in der Dokumentenablage | Bezeichnung, DokPfad, Zeitstempel, Benutzer, AktivKz | hat eine dokArt |
| **dokDok2Tab** | Ja | Zuordnung eines Dokuments zu einem Datensatz einer beliebigen Tabelle | KlasseId (Tabelle, 0 = teiTeil, 1 = drkLayout), KlasseKey (Id des Datensatzes) | gehört zu einem dokDokument |
| **drkLayout** | Ja | Kopf und Fuß gedruckter Dokumente, z.B. mit Logo und Seitenzahl | Bezeichnung (eindeutig), Dokument (leer = Standard für alle, sonst eindeutig), je drei Textfelder für Kopf und Fuß, KopfErsteSeiteKz (Kopf als Briefkopf nur auf der ersten Seite), AktivKz | Logo über dokDok2Tab |

### ERD Teile-Verwaltung

```mermaid
erDiagram
    teiFamilie |o--o{ teiFamilie : "ist übergeordnet"
    teiFamilie ||--o{ teiTeil : "ist ein"
    teiFamilie ||--o{ teiFamilieMerkmal : "hat"
    teiMerkmal ||--o{ teiFamilieMerkmal : "wird zugeordnet"
    teiTeil ||--o{ teiTeilMerkmal : "hat"
    teiMerkmal ||--o{ teiTeilMerkmal : "Wert für"
    teiMerkmalWert |o--o{ teiTeilMerkmal : "ist Katalogwert für"
    teiMerkmalKatalog |o--o{ teiMerkmal : "wird genutzt von"
    teiMerkmalKatalog ||--o{ teiMerkmalWert : "enthält"
    teiEinheitKatalog |o--o{ teiMerkmal : "wird genutzt von"
    teiEinheitKatalog ||--o{ teiEinheit : "enthält"
    teiEinheit |o--o{ teiTeilMerkmal : "ist Einheit für"
    teiEinheit |o--o{ teiMerkmal : "ist Standardeinheit für"
    teiTeil ||--o{ teiBuchung : "wird gebucht"
    teiLagerort ||--o{ teiBuchung : "wird bebucht"
    teiStuecklisteKategorie |o--o{ teiStueckliste : "ist Kategorie von"
    teiStueckliste ||--o{ teiStuecklistePos : "hat"
    teiTeil ||--o{ teiStuecklistePos : "wird verwendet in"
    teiLieferant ||--o{ teiLieferantTeil : "bietet an"
    teiTeil ||--o{ teiLieferantTeil : "wird angeboten als"
    dokArt ||--o{ dokDokument : "ist Art von"
    dokDokument ||--o{ dokDok2Tab : "wird zugeordnet"
    teiTeil |o--o{ dokDok2Tab : "hat (KlasseId 0)"
    drkLayout |o--o{ dokDok2Tab : "hat als Logo (KlasseId 1)"

    teiTeil {
        int Id PK
        int FamilieId FK
        string Bezeichnung
        string Beschreibung
        decimal MinBestand
        decimal MaxBestand
        bool AktivKz
    }
    teiFamilie {
        int Id PK
        int ParentId FK "optional, übergeordnete Familie"
        string Bezeichnung
        bool AktivKz
    }
    teiMerkmal {
        int Id PK
        string Bezeichnung
        int Typ "variabel oder attributiv"
        int EinheitKatalogId FK "optional, nur variabel"
        int StandardEinheitId FK "optional, aus dem Einheiten-Katalog"
        int KatalogId FK "nur attributiv"
        bool AktivKz
    }
    teiFamilieMerkmal {
        int FamilieId PK, FK
        int MerkmalId PK, FK
    }
    teiTeilMerkmal {
        int TeilId PK, FK
        int MerkmalId PK, FK
        decimal WertZahl "optional, variabel"
        int EinheitId FK "optional, zu WertZahl"
        string WertText "optional, freier Text"
        int MerkmalWertId FK "optional, attributiv"
    }
    teiMerkmalKatalog {
        int Id PK
        string Bezeichnung
        bool AktivKz
    }
    teiMerkmalWert {
        int Id PK
        int KatalogId FK
        string Wert
    }
    teiEinheitKatalog {
        int Id PK
        string Bezeichnung
        bool AktivKz
    }
    teiEinheit {
        int Id PK
        int KatalogId FK
        string Bezeichnung
        decimal Faktor "Umrechnung in die Basiseinheit"
    }
    teiLagerort {
        int Id PK
        string Bezeichnung
        bool AktivKz
    }
    teiBuchung {
        int Id PK
        int TeilId FK
        int LagerortId FK
        string Buchungsart
        decimal Menge
        datetime Zeitpunkt
        string Benutzer
        string Bemerkung
    }
    teiStueckliste {
        int Id PK
        int KategorieId FK "optional"
        string Bezeichnung
        string Beschreibung
        datetime GeaendertAm "optional, per Trigger gesetzt"
        bool AktivKz
    }
    teiStuecklisteKategorie {
        int Id PK
        string Bezeichnung
        bool AktivKz
    }
    teiStuecklistePos {
        int Id PK
        int StuecklisteId FK
        int TeilId FK
        decimal Menge
        string Position
        string Variante "optional, leer = immer benötigt"
    }
    teiLieferant {
        int Id PK
        string Name
        string Kontaktdaten
        bool AktivKz
    }
    teiLieferantTeil {
        int Id PK
        int LieferantId FK
        int TeilId FK
        string Artikelnummer
        decimal Einzelpreis
    }
    dokDokument {
        int Id PK
        int ArtId FK
        string Bezeichnung
        string DokPfad "relativ zur Dokumentenablage"
        datetime Zeitstempel
        string Benutzer "optional"
        bool AktivKz
    }
    dokArt {
        int Id PK
        string Bezeichnung
        bool IstBild
        bool AktivKz
    }
    drkLayout {
        int Id PK
        string Bezeichnung
        int Dokument "optional, leer = Standard, 1 = Stückliste, 2 = Preisliste"
        bool KopfErsteSeiteKz "Kopf nur auf der ersten Seite"
        string KopfLinks "optional, ebenso KopfMitte und KopfRechts"
        string FussLinks "optional, ebenso FussMitte und FussRechts"
        bool AktivKz
    }
    dokDok2Tab {
        int DokumentId PK, FK
        int KlasseId PK "Tabelle, 0 = teiTeil, 1 = drkLayout"
        int KlasseKey PK "Id des Datensatzes"
    }
```

### Entitäten Auftrags-Verwaltung

Der Auftrag ist die Klammer für jeden Vorgang, unabhängig von der Leistungsart. Er wird auch angelegt, wenn kein schriftlicher Auftrag vorliegt, z.B. beim Angebot oder beim Eingang einer Komponente. Ein Auftrag besteht aus Positionen, jede Position verweist auf eine Leistung. Angebot, Lieferschein und Rechnung sind Belege zum Auftrag.

Zu einer Reparatur-Position gehören die einzelnen Komponenten, die der Kunde einschickt. Eine Komponente ist das Gerät selbst und behält ihre Kennung dauerhaft. Jeder Durchlauf durch die Werkstatt ist eine eigene Reparatur mit ihren Schritten. Daraus entsteht der Reparatur-Lebenslauf der Komponente.

Regeln:

- Für Stammdaten gilt das AktivKz wie in der Teile-Verwaltung. Abhängige Entitäten (aufAuftragPos, aufBelegPos, aufPruefergebnis) haben kein AktivKz.
- Die Bezeichnungen von aufLeistung und aufKomponenteTyp sowie die Kürzel von Kunde und Komponenten-Typ sind eindeutig. Der Name eines Kunden ist innerhalb des übergeordneten Kunden eindeutig. Die Bezeichnung einer aufLeistungKategorie ist innerhalb der übergeordneten Kategorie eindeutig.
- Die Leistungsart ist fest vorgegeben: Reparatur, Produkt oder Dienstleistung. Sie wird an der obersten Leistungs-Kategorie festgelegt, untergeordnete Kategorien erben sie (z.B. Reparatur.SMT oder Produkt.Akku).
- Eine Stückliste gibt es bei Reparatur und Produkt, Komponenten-Typ und Reparatur-Text nur bei Reparatur.
- Beim Erstellen der Preisliste wird eine Leistungs-Kategorie ausgewählt. Auf der Preisliste stehen alle aktiven Leistungen dieser Kategorie und ihrer Unterkategorien. Die Spalte Art ist die Bezeichnung der Kategorie.
- Kunden bilden eine Hierarchie, z.B. für mehrere Standorte mit unterschiedlichen Ansprechpartnern. Dem Namen eines untergeordneten Kunden wird der Name des übergeordneten Kunden vorangestellt. Gespeichert wird nur der eigene Teil des Namens.
- Ein untergeordneter Kunde übernimmt zunächst alle Attribute des übergeordneten Kunden, außer Name und AktivKz. Soll ein Attribut abweichen, wird das in der Oberfläche je Attribut über eine Checkbox gewählt. Ein leeres Attribut in der Datenbank bedeutet, dass der Wert vom übergeordneten Kunden übernommen wird. Änderungen am übergeordneten Kunden wirken dadurch auch auf die untergeordneten.
- Beim obersten Kunden bedeutet ein leeres Attribut, dass es keine Angabe gibt. Kürzel und Rechnungsverfahren sind dort Pflicht. Ergibt sich auch über die Hierarchie keine Lieferanschrift, gilt die Rechnungsanschrift.
- Der Preis wird beim Anlegen einer Auftrags-Position aus der Leistung übernommen und kann dort geändert werden. Spätere Preisänderungen an der Leistung wirken nicht auf bestehende Aufträge.
- Die Prüfung der Bauteil-Verfügbarkeit vergleicht den Bestand mit dem Bedarf aus Menge der Position und Stückliste der Leistung. Es zählen die immer benötigten Teile (Stücklisten-Position ohne Variante). Es wird nichts reserviert.
- Die Kennung einer Komponente setzt sich aus Kürzel des Kunden, Kürzel des Typs und einer eindeutigen Nummer zusammen. Sie wird beim ersten Eingang vergeben und danach nicht mehr geändert. Der QR-Code enthält zusätzlich das Datum. Hat eine Komponente bereits eine Kennung von uns, wird sie darüber gefunden und erhält kein neues Etikett.
- Passt eine eingegangene Komponente zu keiner Auftrags-Position, bleibt die Position an der Reparatur zunächst leer. Ist eine Rückfrage beim Kunden notwendig, erhält die Reparatur den Status "in Klärung".
- Die Garantie auf eine Reparatur beträgt ein halbes Jahr ab Abschluss der Reparatur. Die Frist ist eine Einstellung und gilt für alle Kunden.
- Kommt eine Komponente innerhalb der Garantiefrist zurück, ist die Reparatur ein Rückläufer. Die Eingangsprüfung ist dann immer notwendig, sonst nur, wenn es der Komponenten-Typ vorgibt.
- Bei einem Rückläufer wird geprüft und festgehalten, ob es eine Garantie-Leistung ist (offen, ja, nein). Eine Garantie-Leistung wird nicht berechnet.
- Nach nicht bestandener Prüfung im Testfeld folgt ein weiterer Reparatur-Schritt. Die Anzahl der Durchgänge ist nicht begrenzt.
- Schritte einer Reparatur können nicht gelöscht werden, sie bilden den Lebenslauf.
- Der Reparatur-Text der Leistung beschreibt allgemein, was bei der Reparatur gemacht wird, und erscheint als Beschreibung auf der Preisliste. Was an einer einzelnen Komponente tatsächlich gemacht wurde, ergibt sich aus den Schritten der Reparatur.
- Verbrauchte Bauteile werden als Abgang in teiBuchung gebucht. teiBuchung erhält dafür einen optionalen Verweis auf aufReparaturSchritt.
- Dokumente werden über dokDok2Tab angehängt. Neue KlasseId: 2 = aufAuftrag (z.B. schriftlicher Auftrag), 3 = aufReparaturSchritt (z.B. Screenshot), 4 = aufPruefschritt (z.B. Arbeitsanweisung), 5 = aufBeleg (ausgestelltes PDF).
- Belege übernehmen Anschrift, Texte und Preise als Kopie. Ein ausgestellter Beleg wird nicht mehr geändert, eine Rechnung wird über eine Stornorechnung korrigiert. Teillieferungen und Teilrechnungen sind möglich.
- Belegnummern sind je Belegart eindeutig. Eigene Rechnungen und Stornorechnungen werden fortlaufend nummeriert.
- Rechnungen können in ngBVA oder in Lexware erstellt werden. Bei einer Rechnung aus Lexware wird nur ein Beleg mit ExternKz, Nummer und Datum ohne Positionen erfasst, dies ist optional. Der Zahlungseingang wird dann in Lexware geführt. Ein Auftrag kann auch ohne Rechnung in ngBVA abgeschlossen werden.
- Verfahren der Rechnungserstellung sind Papier und E-Mail. Die E-Rechnung ist für später vorgesehen und kommt dann als weiteres Verfahren hinzu.
- Versandetiketten werden aus Lieferschein und Lieferanschrift erzeugt und nicht gespeichert.

| Entität | Stammdaten | Beschreibung | Wichtige Attribute | Beziehungen |
|---|:---:|---|---|---|
| **aufKunde** | Ja | Auftraggeber oder Standort eines Auftraggebers | Name, Kürzel (für die Kennung), Ansprechpartner, Rechnungsanschrift, Lieferanschrift, Rechnungsverfahren (Papier, E-Mail), E-Mail für Rechnungen, USt-Id, Lieferanten-Nr. (unsere Nummer beim Kunden), Anmerkung, AktivKz | hat optional einen übergeordneten Kunden und übernimmt dessen Attribute, wenn sie leer sind; hat Aufträge und Komponenten |
| **aufLeistungKategorie** | Ja | Hierarchische Gruppierung der Leistungen, z.B. Reparatur → SMT oder Produkt → Akku | Bezeichnung, Leistungsart (Reparatur, Produkt, Dienstleistung; nur oberste Ebene), AktivKz | hat optional eine übergeordnete Leistungs-Kategorie; enthält Leistungen |
| **aufLeistung** | Ja | Angebotene Leistung mit Preis, Grundlage der Preisliste | Bezeichnung, Rechnungstext, Lieferscheintext, Reparatur-Text (Beschreibung auf der Preisliste), Preis (netto), Reihenfolge, AktivKz | gehört zu einer aufLeistungKategorie; optional ein aufKomponenteTyp und eine teiStueckliste |
| **aufKomponenteTyp** | Ja | Typ der zu reparierenden Komponenten, z.B. 8AT16 Karte | Bezeichnung, Kürzel (für die Kennung), EingangspruefungKz, AktivKz | hat Prüfschritte |
| **aufPruefschritt** | Ja | Prüfvorgabe für einen Komponenten-Typ, z.B. Spannung messen | Prüfungsart (Eingangsprüfung, Testfeld), Reihenfolge, Bezeichnung, Vorgabe (Sollwert), AktivKz | gehört zu einem aufKomponenteTyp; Arbeitsanweisung über dokDok2Tab |
| **aufAuftrag** | Nein | Vorgang eines Kunden, vom Angebot oder Auftragseingang bis zum Abschluss | Nummer (eindeutig), Anlagedatum, Auftragseingang, Auftragsnummer des Kunden, Status, Bemerkung | gehört zu einem aufKunde; hat Auftrags-Positionen und Belege |
| **aufAuftragPos** | Nein | Angebotene oder beauftragte Leistung innerhalb eines Auftrags | Reihenfolge, Menge, Preis, Position des Kunden, ErledigtKz | gehört zu einem aufAuftrag und einer aufLeistung |
| **aufBeleg** | Nein | Angebot, Lieferschein, Rechnung oder Stornorechnung zu einem Auftrag | Belegart, Nummer, Datum, Status, Anschrift (Kopie), Steuersatz, Leistungsdatum, GueltigBis (Angebot), FaelligAm (Rechnung), ExternKz (in Lexware erstellt) | gehört zu einem aufAuftrag; Stornorechnung verweist auf die Rechnung; PDF über dokDok2Tab |
| **aufBelegPos** | Nein | Position eines Belegs | Reihenfolge, Menge, Text (Kopie), Preis (Kopie, nicht beim Lieferschein) | gehört zu einem aufBeleg; optional eine aufAuftragPos |
| **aufZahlung** | Nein | Zahlungseingang zu einer eigenen Rechnung | Datum, Betrag, Bemerkung | gehört zu einem aufBeleg |
| **aufKomponente** | Nein | Einzelnes Gerät eines Kunden mit eindeutiger Kennung | Kennung (eindeutig), Seriennummer, ErfasstAm | gehört zu einem aufKunde und einem aufKomponenteTyp |
| **aufReparatur** | Nein | Ein Durchlauf einer Komponente vom Eingang bis zum Abschluss | Eingang, Status, RuecklaeuferKz, Garantie (offen, ja, nein), Fehlerbeschreibung des Kunden, Abschluss | gehört zu einer aufKomponente; optional eine aufAuftragPos |
| **aufReparaturSchritt** | Nein | Eintrag im Reparatur-Lebenslauf | Schrittart (Klärung, Eingangsprüfung, Reparatur, Testfeld), Zeitpunkt, Benutzer, Fehlerbild, Beschreibung, BestandenKz (nur bei Prüfungen) | gehört zu einer aufReparatur; hat Prüfergebnisse und Buchungen der verbrauchten Bauteile |
| **aufPruefergebnis** | Nein | Ergebnis eines Prüfschritts, Grundlage für das Prüfprotokoll | Messwert, BestandenKz, Bemerkung | gehört zu einem aufReparaturSchritt und einem aufPruefschritt (Kombination eindeutig) |

Status:

| Entität | Status |
|---|---|
| **aufAuftrag** | angeboten, angelegt, in Arbeit, abgeschlossen, storniert |
| **aufBeleg** | Entwurf, ausgestellt, storniert |
| **aufReparatur** | eingegangen, in Klärung, Eingangsprüfung, in Reparatur, im Testfeld, fertig, nicht reparierbar |

### ERD Auftrags-Verwaltung

Aus der Teile-Verwaltung sind nur die Entitäten mit Bezug zur Auftrags-Verwaltung dargestellt.

```mermaid
erDiagram
    aufKunde |o--o{ aufKunde : "ist übergeordnet"
    aufKunde ||--o{ aufAuftrag : "erteilt"
    aufKunde ||--o{ aufKomponente : "besitzt"
    aufLeistungKategorie |o--o{ aufLeistungKategorie : "ist übergeordnet"
    aufLeistungKategorie ||--o{ aufLeistung : "enthält"
    aufKomponenteTyp |o--o{ aufLeistung : "wird repariert durch"
    teiStueckliste |o--o{ aufLeistung : "ist Bedarf für"
    aufKomponenteTyp ||--o{ aufPruefschritt : "wird geprüft nach"
    aufKomponenteTyp ||--o{ aufKomponente : "ist Typ von"
    aufAuftrag ||--o{ aufAuftragPos : "hat"
    aufLeistung ||--o{ aufAuftragPos : "wird beauftragt in"
    aufAuftrag ||--o{ aufBeleg : "hat"
    aufBeleg ||--o{ aufBelegPos : "hat"
    aufBeleg |o--o{ aufBeleg : "wird storniert durch"
    aufAuftragPos |o--o{ aufBelegPos : "erscheint in"
    aufBeleg ||--o{ aufZahlung : "wird bezahlt durch"
    aufAuftragPos |o--o{ aufReparatur : "wird erfüllt durch"
    aufKomponente ||--o{ aufReparatur : "durchläuft"
    aufReparatur ||--o{ aufReparaturSchritt : "hat"
    aufReparaturSchritt ||--o{ aufPruefergebnis : "hat"
    aufPruefschritt ||--o{ aufPruefergebnis : "wird bewertet in"
    aufReparaturSchritt |o--o{ teiBuchung : "verbraucht"
    aufAuftrag |o--o{ dokDok2Tab : "hat (KlasseId 2)"
    aufReparaturSchritt |o--o{ dokDok2Tab : "hat (KlasseId 3)"
    aufPruefschritt |o--o{ dokDok2Tab : "hat (KlasseId 4)"
    aufBeleg |o--o{ dokDok2Tab : "hat (KlasseId 5)"

    aufKunde {
        int Id PK
        int ParentId FK "optional, übergeordneter Kunde"
        string Name "ohne den Namen des übergeordneten Kunden"
        string Kuerzel "Buchstabenkennung, leer = übernommen"
        string Ansprechpartner "leer = übernommen"
        string Rechnungsanschrift "leer = übernommen"
        string Lieferanschrift "leer = übernommen"
        string UstId "leer = übernommen"
        string LieferantenNr "leer = übernommen, unsere Nummer beim Kunden"
        int Rechnungsverfahren "leer = übernommen, Papier oder E-Mail"
        string RechnungEmail "leer = übernommen"
        string Anmerkung "leer = übernommen"
        bool AktivKz
    }
    aufLeistungKategorie {
        int Id PK
        int ParentId FK "optional, übergeordnete Kategorie"
        string Bezeichnung
        int Leistungsart "Reparatur, Produkt oder Dienstleistung, nur oberste Ebene"
        bool AktivKz
    }
    aufLeistung {
        int Id PK
        int KategorieId FK
        int KomponenteTypId FK "optional, nur Reparatur"
        int StuecklisteId FK "optional, nur Reparatur und Produkt"
        string Bezeichnung
        string Rechnungstext "optional, leer = Bezeichnung"
        string Lieferscheintext "optional, leer = Bezeichnung"
        string ReparaturText "optional, nur Reparatur, Beschreibung auf der Preisliste"
        decimal Preis "netto"
        int Reihenfolge "optional, Sortierung auf der Preisliste, leer = am Ende"
        bool AktivKz
    }
    aufKomponenteTyp {
        int Id PK
        string Bezeichnung
        string Kuerzel "Buchstabenkennung"
        bool EingangspruefungKz "Eingangsprüfung immer notwendig"
        bool AktivKz
    }
    aufPruefschritt {
        int Id PK
        int KomponenteTypId FK
        int Pruefungsart "Eingangsprüfung oder Testfeld"
        int Reihenfolge
        string Bezeichnung
        string Vorgabe "optional, Sollwert"
        bool AktivKz
    }
    aufAuftrag {
        int Id PK
        int KundeId FK
        int Nummer
        date Anlagedatum
        date Auftragseingang "optional"
        string KundenAuftragNr "optional"
        int Status
        string Bemerkung "optional"
    }
    aufAuftragPos {
        int Id PK
        int AuftragId FK
        int LeistungId FK
        int Reihenfolge
        decimal Menge
        decimal Preis "aus der Leistung übernommen"
        string KundenPosition "optional"
        bool ErledigtKz
    }
    aufBeleg {
        int Id PK
        int AuftragId FK
        int BezugBelegId FK "optional, stornierte Rechnung"
        int Belegart "Angebot, Lieferschein, Rechnung oder Stornorechnung"
        string Nummer "eindeutig je Belegart"
        date Datum
        int Status
        string Anschrift "Kopie, leer bei ExternKz"
        decimal Steuersatz "optional, Prozent"
        date Leistungsdatum "optional"
        date GueltigBis "optional, nur Angebot"
        date FaelligAm "optional, nur Rechnung"
        bool ExternKz "Rechnung in Lexware erstellt"
    }
    aufBelegPos {
        int Id PK
        int BelegId FK
        int AuftragPosId FK "optional"
        int Reihenfolge
        decimal Menge
        string Text "Kopie"
        decimal Preis "Kopie, leer beim Lieferschein"
    }
    aufZahlung {
        int Id PK
        int BelegId FK
        date Datum
        decimal Betrag
        string Bemerkung "optional"
    }
    aufKomponente {
        int Id PK
        int KundeId FK
        int TypId FK
        string Kennung "Kunde, Typ und eindeutige Nummer"
        string Seriennummer "optional"
        datetime ErfasstAm
    }
    aufReparatur {
        int Id PK
        int KomponenteId FK
        int AuftragPosId FK "optional, leer bis zur Klärung"
        datetime Eingang
        int Status
        bool RuecklaeuferKz "innerhalb der Garantiefrist zurück"
        int Garantie "optional, nur Rückläufer: offen, ja oder nein"
        string Fehlerbeschreibung "optional, Angabe des Kunden"
        datetime Abschluss "optional"
    }
    aufReparaturSchritt {
        int Id PK
        int ReparaturId FK
        int Schrittart "Klärung, Eingangsprüfung, Reparatur oder Testfeld"
        datetime Zeitpunkt
        string Benutzer
        string Fehlerbild "optional"
        string Beschreibung "optional"
        bool BestandenKz "optional, nur bei Prüfungen"
    }
    aufPruefergebnis {
        int SchrittId PK, FK
        int PruefschrittId PK, FK
        string Messwert "optional"
        bool BestandenKz
        string Bemerkung "optional"
    }
    teiStueckliste {
        int Id PK
    }
    teiBuchung {
        int Id PK
        int ReparaturSchrittId FK "neu, optional"
    }
    dokDok2Tab {
        int DokumentId PK, FK
        int KlasseId PK
        int KlasseKey PK
    }
```
