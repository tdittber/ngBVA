# Kunden und Aufträge

Stand: am 31.12.2026 freigegeben. Die erste Auftragsnummer ist einstellbar (Vorgabe 1) und wird bei der Produktivübernahme eingetragen.

**Ziel:** Aufträge mit ihren Positionen in ngBVA führen. Morgens zeigt die Liste, was in Bearbeitung ist, damit diese Aufträge abgeschlossen werden können.

**Einordnung:** Schritt 1 der Auftrags-Verwaltung. Danach folgen Komponenteneingang, Reparatur, Prüfungen und zum Schluss Belege mit Druck. Grundlage ist das Datenmodell in `__Doc/Anforderung.md`.

## Navigation

- **Auftrag → Aufträge** (`/auftraege`, ersetzt den Platzhalter)
- **Stammdaten → Kunden** (`/stammdaten/kunden`)

## Kunden

- **Liste:** Baum wie bei den Kategorien, Standorte eingerückt unter dem Hauptkunden. Spalten: Name, Kürzel, Ansprechpartner. Die Suche findet Standorte auch über den Namen des Hauptkunden.
- **Felder:** Name (Pflicht), übergeordneter Kunde, Kürzel, Ansprechpartner, Rechnungsanschrift, Lieferanschrift, Rechnungsverfahren (Papier, E-Mail), E-Mail für Rechnungen, USt-Id, Lieferanten-Nr., Anmerkung, Aktiv.
- **Standort:** Jedes Feld außer Name und Aktiv zeigt zunächst gesperrt den Wert des übergeordneten Kunden. Mit der kleinen Checkbox vor der Beschriftung wird es beschreibbar. Ohne Häkchen bleibt das Feld in der Datenbank leer. Mit Häkchen ist ein Wert Pflicht.
- **Hauptkunde:** Kürzel und Rechnungsverfahren sind Pflicht. Bei Rechnungsverfahren E-Mail ist auch die E-Mail-Adresse Pflicht.
- **Name:** Angezeigt wird überall der ganze Name, z.B. „Muster GmbH Werk Ulm“. Gespeichert und eingegeben wird bei einem Standort nur der eigene Teil. Er ist innerhalb des übergeordneten Kunden eindeutig, eingetragene Kürzel sind insgesamt eindeutig.
- **Kreis:** Ein Kunde kann nicht unter sich selbst eingeordnet werden.

```
Kunde ändern
  Name                    [Werk Ulm            ]
  Übergeordneter Kunde    [Muster GmbH        v]
  [ ] Kürzel              MU
  [ ] Rechnungsanschrift  Muster GmbH, Hauptstr. 1, ...
  [x] Lieferanschrift     [Tor 3, Industriestr. 5, 89077 Ulm]
```

## Aufträge

```
Aufträge  [Suche] [Offen 4 | In Bearbeitung 7 | Abgeschlossen | Alle]   [Neuer Auftrag]
Nummer  Kunde              Auftrag des Kunden  Seit        Status     Erledigt
1042    Muster Werk Ulm    4500123             12.12.2026  versendet  3 von 3
1045    Beispiel GmbH      B-778               18.12.2026  in Arbeit  1 von 4
─────────────────────────────────────────────────────────────────────────────
1045 · Beispiel GmbH                                    [Aktionen v] [Speichern]
  Kunde, Auftrag des Kunden, Auftragseingang, Status, Bemerkung       [Speichern]
  Pos  Leistung           Menge  Preis     Pos. Kunde  Erledigt
  1    SMT - 8AT16 Karte  4      195,00 €  10          [ ]
  Dokumente: Bestellung.pdf                                     [Anhängen]
```

- **Liste:** Beim Öffnen steht der Filter auf „In Bearbeitung“. „Offen“ und „In Bearbeitung“ zeigen ihre Anzahl. Der am längsten im Status stehende Auftrag steht oben. „Seit“ ist das Datum des letzten Statuswechsels, „Erledigt“ zählt die erledigten Positionen.
- **Suche:** Nummer, Kunde, Auftragsnummer des Kunden, Bemerkung.
- **Anlegen:** Pflicht ist nur der Kunde. Status ist zuerst „beauftragt“, für ein Angebot wählt man „angeboten“. Die Nummer vergibt ngBVA fortlaufend. Der Auftragseingang ist mit dem heutigen Datum vorbelegt, bei einem Angebot bleibt er leer.
- **Positionen:** Leistung (Pflicht), Menge (über 0), Preis netto (ab 0, zwei Nachkommastellen), Position des Kunden, Erledigt. Der Preis wird aus der Leistung übernommen und kann geändert werden. Unter der Liste steht die Netto-Summe.
- **Löschen:** Positionen können entfernt werden. Aufträge werden nicht gelöscht, sondern storniert.
- **Dokumente:** PDF und Bilder wie bei den Teilen, z.B. der schriftliche Auftrag.

### Status

| Übergeordnet | Status | Bedeutung |
|---|---|---|
| Offen | angeboten | Angebot erstellt, noch kein Auftrag |
| | beauftragt | Auftrag da, Komponenten noch nicht eingegangen |
| In Bearbeitung | in Arbeit | Komponenten eingegangen, noch nicht versendet |
| | versendet | Ware ist raus, Rechnung fehlt noch |
| Abgeschlossen | abgerechnet | Rechnung gestellt, auch in Lexware |
| | storniert | Angebot abgelehnt oder Auftrag zurückgezogen |

- Der Status wird von Hand gesetzt. Ein Knopf führt zum jeweils nächsten Status, über das Auswahlfeld ist jeder Status erreichbar, auch zurück.
- Der übergeordnete Status wird nicht gespeichert, er ergibt sich aus dem Status.
- Bei abgeschlossenen Aufträgen sind die Positionen gesperrt. Zum Ändern setzt man den Status zurück.

### Bauteile prüfen

- Der Bedarf ist Menge × Stückliste der Leistung, zusammengefasst über alle noch nicht erledigten Positionen. Es zählen nur die immer benötigten Teile.
- Angezeigt werden je Teil Bedarf, Bestand und Fehlmenge. Es wird nichts reserviert, andere Aufträge werden nicht berücksichtigt.
- Positionen ohne Stückliste werden genannt, damit sie nicht als geprüft gelten.

## Technik

- **Datenmodell:** `aufKunde`, `aufAuftrag` und `aufAuftragPos` wie in der Anforderung. `aufAuftrag` erhält zusätzlich `StatusSeit`, die Statuswerte werden an die Tabelle oben angepasst. `__Doc/Anforderung.md` wird nur im Modellteil geändert. Die Migration ergänzt nur.
- **Dokumente:** KlasseId 2 = `aufAuftrag`, wie vorgesehen. Der vorhandene Dialog wird für Teile und Aufträge gemeinsam genutzt.
- **Baum:** Kunden nutzen dieselben Baumregeln wie die Kategorien.
- **REST:** `/api/kunden`, `/api/auftraege` mit Positionen, Dokumenten und Verfügbarkeit.

**Tests:** Übernahme und Abweichung der Kundenfelder über mehrere Ebenen, Statuswechsel, Preisübernahme, gemeinsamer Bedarf mehrerer Positionen, gesperrte Positionen. Seiten und Dialoge wie die übrige Oberfläche, dazu ein Durchlauf im Browser.

## Nicht enthalten

- Komponenten, Kennungen, Reparaturen und Prüfungen
- Angebot, Lieferschein, Rechnung, Etiketten und jeder Druck
- Automatische Statuswechsel, Benachrichtigung von Kunden
- Import vorhandener Kunden oder Aufträge
- Aufruf über MCP

## Ansätze für den Status

- **Gewählt: Status von Hand setzen,** der übergeordnete ergibt sich daraus. Sofort nutzbar, auch für Produkte und Dienstleistungen. Spätere Vorgänge wie Komponenteneingang und Lieferschein können ihn dann selbst setzen.
- **Status nur aus Vorgängen ableiten:** erst nutzbar, wenn Eingang und Belege umgesetzt sind.
