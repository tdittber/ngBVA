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
Der Auftrags-Worklfow läuft folgendermaßen ab.

1. schriftlicher Auftrags-Eingang - Anlage Auftrag, Prüfung der Bauteil Verfügbarkeit. 
2. zu reparierende Komponenten gehen ein - Abgleich, ob versendete Komponenten mit Auftrag übereinstimmen, je nach Kunde ist dann eine Klärung notwendig. Jede Komponente erhält über einen Label-Drucker eine eindeutige Kennung. Im Klartext ist Buchstabenkennung für Kunde, Buchstabenkennung für Typ und eine eindeutige Nummer. Im QR Code ist zusätzlich das Datum festgehalten.
3. (optional) bei manchen Teilen wird zunächst eine Eingangsprüfung vorgenommen, dies ist nicht bei allen Teilen notwendig. Bei Rückläufern, also Teile die innerhalb einer gewissen Zeit zurückkommen, ist diese Prüfung immer notwendig.
4.) Reparatur der Komponenten (erste Iteration erstmal Pflicht-Bauteile tauschen)
5.) Prüfung im Testfeld nach Vorgabe (falls es noch nicht funktioniert - ggf. mit KI Unterstützung bereits durchgeführte Reparatur Lebensläufe auf ähnliche Fehler und ggf. Lösung vorschlagen)

**Ziel**: Workflow-geführter Reparatur-Prozess, mit Dokumentation des Vorgangs, ggf. Information von Kunden über Fortschritt, Fehlerbehebungs-Vorschlag mit KI aus bereits durchgeführten Reparaturen.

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
| **dokDok2Tab** | Ja | Zuordnung eines Dokuments zu einem Datensatz einer beliebigen Tabelle | KlasseId (Tabelle, 0 = teiTeil), KlasseKey (Id des Datensatzes) | gehört zu einem dokDokument |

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
    dokDok2Tab {
        int DokumentId PK, FK
        int KlasseId PK "Tabelle, 0 = teiTeil"
        int KlasseKey PK "Id des Datensatzes"
    }
```
