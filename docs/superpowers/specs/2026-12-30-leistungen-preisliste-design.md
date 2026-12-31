# Leistungen und Preisliste

Stand: am 30.12.2026 freigegeben. Geändert: Auswahl der Preisliste über die Kategorie statt über ein Kennzeichen.

**Ziel:** Leistungen mit Preis werden in ngBVA gepflegt, die Preisliste entsteht daraus als PDF. Damit gibt es nur noch eine Quelle für Preise. Bisher weichen Preisliste und alte Datenbank voneinander ab.

**Einordnung:** Erster Schritt der Auftrags-Verwaltung. Grundlage ist das Datenmodell in `__Doc/Anforderung.md`. Kunden, Aufträge, Belege und Reparaturen folgen später.

## Navigation

- **Auftrag → Leistungen** (`/leistungen`), neben „Aufträge“
- **Stammdaten → Leistungs-Kategorien** (`/stammdaten/leistungs-kategorien`)

## Leistungs-Kategorien

- Baum wie bei den Teile-Familien, mit Pflege im Dialog: Bezeichnung, übergeordnete Kategorie, Leistungsart, Aktiv.
- Die Leistungsart (Reparatur, Produkt, Dienstleistung) ist nur auf der obersten Ebene wählbar und dort Pflicht. Darunter zeigt der Dialog die geerbte Art an.
- Die Migration legt drei oberste Kategorien an: Reparatur, Produkt und Dienstleistung. Unterkategorien wie SMT, Metasys oder Akku legt der Benutzer an.
- Eine Kategorie kann nicht unter sich selbst eingeordnet werden. Die Bezeichnung ist innerhalb der übergeordneten Kategorie eindeutig.
- Sobald es in einer Kategorie oder darunter Leistungen gibt, lässt sich ihre Leistungsart nicht mehr ändern, auch nicht durch Verschieben unter eine andere Art.

## Leistungen

Aufbau wie bei den Stücklisten: links die Liste, rechts die gewählte Leistung zum Bearbeiten.

```
Leistungen          [Suche] [Alle Kategorien v] [Preisliste drucken] [Neue Leistung]
┌────────────────────┬────────────────┬──────────┐ ┌───────────────────────────────┐
│ Bezeichnung        │ Kategorie      │    Preis │ │ Bezeichnung  SMT - 8AT16 Karte│
├────────────────────┼────────────────┼──────────┤ │ Kategorie    Reparatur / SMT  │
│ SMT - 8AT16 Karte  │ Reparatur / SMT│ 195,00 € │ │ Preis netto  195,00           │
│ SMT - 8DI16 Karte  │ Reparatur / SMT│ 195,00 € │ │ Stückliste   ...              │
│ ...                │                │          │ │ Reparatur-Text ...            │
└────────────────────┴────────────────┴──────────┘ │ Reihenfolge  10               │
                                                   └───────────────────────────────┘
```

- **Spalten:** ID, Bezeichnung, Kategorie, Leistungsart, Preis, Reihenfolge, wählbar wie bei den Stücklisten.
- **Filter:** Suche über ID, Bezeichnung und Texte. Eine Kategorie schließt ihre Unterkategorien ein.
- **Felder:** Bezeichnung (Pflicht, eindeutig), Kategorie (Pflicht), Preis netto (Pflicht, ab 0, zwei Nachkommastellen), Rechnungstext, Lieferscheintext, Reparatur-Text, Stückliste, Reihenfolge, Aktiv.
- **Leere Texte:** Bleibt der Rechnungs- oder Lieferscheintext leer, gilt später die Bezeichnung. Der Dialog zeigt das als Hinweis im Feld.
- **Abhängig von der Leistungsart:** Reparatur-Text nur bei Reparatur, Stückliste bei Reparatur und Produkt. Beim Wechsel auf eine Kategorie, zu der ein ausgefülltes Feld nicht passt, wird das Speichern mit einer Meldung abgelehnt. So geht kein Text unbemerkt verloren.
- **Reihenfolge:** Optionale Zahl für die Preisliste. Leistungen ohne Zahl stehen am Ende, nach Bezeichnung sortiert. Zehnerschritte lassen Platz zum Einfügen.

## Preisliste

- **Aufruf:** Knopf „Preisliste drucken“ auf der Seite Leistungen. Ein kleiner Dialog fragt die Kategorie ab, vorbelegt mit dem Filter der Seite. „Alle Kategorien“ ist ebenfalls möglich. Das PDF öffnet sich in einem neuen Tab und kann für die Web-Site gespeichert werden.
- **Inhalt:** Alle aktiven Leistungen der gewählten Kategorie und ihrer Unterkategorien. Gibt es keine, erscheint eine Meldung statt eines leeren PDFs.
- **Spalten:** Bezeichnung, Art (Bezeichnung der Kategorie, z.B. SMT), Beschreibung (Reparatur-Text), Preis in Euro.
- **Aussehen:** Wie die heutige Liste mit dunkelblauem Tabellenkopf, Gitterlinien und abwechselnd grauen Zeilen. Lange Texte brechen um und werden nicht abgeschnitten. Der Tabellenkopf wiederholt sich auf jeder Seite.

```
Seite 1                                          Seite 2
┌──────────────────────────────────────────┐     ┌──────────────────────────────────────────┐
│ [großes Logo]                            │     │ Bezeichnung  Art  Beschreibung    Preis  │
│ E&S GmbH                 Telefon ...     │     │ ...                                      │
│ Anschrift                Web-Adresse     │     │                                          │
│ Bezeichnung  Art  Beschreibung    Preis  │     │                                          │
│ ...                                      │     │                                          │
│ Stand März 2026, Preise zuzügl.      1/2 │     │ Stand März 2026, Preise zuzügl.      2/2 │
└──────────────────────────────────────────┘     └──────────────────────────────────────────┘
```

## Erweiterung der Drucklayouts

- **Neues Dokument „Preisliste“**, damit sie ein eigenes Layout bekommen kann. Ohne eigenes Layout gilt der Standard. Die Vorschau zeigt dann eine Beispiel-Preisliste.
- **Neue Option „Kopf nur auf der ersten Seite“:** Der Kopf steht dann als Briefkopf auf Seite 1, das Logo bis 30 mm hoch statt 12 mm. Ab Seite 2 beginnt der Inhalt oben. Die Option gilt für jedes Layout, nicht nur für die Preisliste. `{Seite}` und `{Seiten}` sind in einem solchen Kopf nicht erlaubt.
- **Neuer Platzhalter `{Monat}`**, z.B. „März 2026“, für den Fußtext „Stand {Monat}, Preise zuzüglich 19 % Mehrwertsteuer“. Es ist der Monat des Drucks.
- Firmentext, Logo und Fußtext trägt der Benutzer im Layout ein.

## Technik

- **Datenmodell:** `aufLeistungKategorie` und `aufLeistung` wie in `__Doc/Anforderung.md`, ohne `KomponenteTypId`. Der Verweis kommt mit den Reparaturen dazu. `drkLayout` erhält das neue Kennzeichen für den Kopf. Die Migration ergänzt nur, vorhandene Daten bleiben unverändert.
- **Eindeutigkeit:** Auch auf der obersten Ebene (ohne übergeordnete Kategorie) sichert die Datenbank die Bezeichnung ab.
- **REST:** `/api/leistungskategorien`, `/api/leistungen`, `/api/druck/preisliste?kategorieId=…`. Aufrufe und Fehlermeldungen wie bei den vorhandenen Stammdaten.
- **Druck:** Neue Inhaltskomponente in `ngBVA.Druck`. Der Briefkopf wird am Anfang des Inhalts ausgegeben, der wiederholte Kopf bleibt dann leer.
- **Anforderung:** `drkLayout` wird in `__Doc/Anforderung.md` um das Kennzeichen und das Dokument ergänzt. Die eigene Beschreibung des Benutzers bleibt unverändert.

**Tests:** Regeln zu Baum, Leistungsart und Feldern gegen die echte Datenbank. Preisliste mit echtem Gotenberg: Auswahl, Reihenfolge, Briefkopf nur auf Seite 1, Tabellenkopf auf Seite 2, langer Text vollständig. Seiten und Dialoge wie die übrige Oberfläche.

## Nicht enthalten

- Import aus der alten Datenbank
- Kunden, Aufträge, Angebote, Rechnungen
- Preise je Kunde, Preishistorie, gespeicherte ältere Preislisten
- Preisliste als HTML oder CSV, automatisches Hochladen auf die Web-Site
- Aufruf über MCP

## Ansätze für den Briefkopf

- **Gewählt: Briefkopf als Teil des Inhalts.** Ein Durchlauf, Seitenzahlen stimmen, für alle Dokumente nutzbar.
- **Zwei PDFs zusammenfügen** (Seite 1 mit anderem Kopf): aufwendig, weil der Umbruch zwischen den Seiten vorher bekannt sein muss.
- **Kleiner Kopf auf jeder Seite:** geht ohne Erweiterung, entspricht aber nicht der heutigen Preisliste.
