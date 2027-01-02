# Komponenteneingang und Lebenslauf

Stand: am 01.01.2027 freigegeben.

**Ziel:** Ein Paket kommt an. Danach hat jede Komponente eine Nummer mit Code zum Aufkleben, einen Lebenslauf und einen Bezug zum Auftrag.

**Einordnung:** Schritt 2 der Auftrags-Verwaltung, nach Kunden und Aufträgen. Danach folgen die Seiten Prüfung und Reparatur. Grundlage ist das Datenmodell in `__Doc/Anforderung.md`.

Mit **(Vorschlag)** markierte Punkte stammen von Claude und sind mit freigegeben.

## Navigation

- **Auftrag → Aufträge:** hier wird der Eingang erfasst, eine eigene Eingangsseite gibt es nicht.
- **Neuer Abschnitt Reparatur → Lebenslauf** (`/lebenslaeufe`), zwischen Auftrag und Stammdaten. Prüfung und Reparatur kommen als eigene Seiten dazu, sobald es sie gibt.

## Eingang im Auftrag

Passt der Inhalt des Pakets nicht zum Auftrag, werden zuerst die Positionen wie bisher geändert. Danach öffnet „Aktionen → Eingang erfassen“ den Dialog:

```
Eingang zu Auftrag 1045 · Beispiel GmbH
  Leistung           Bestellt  Eingegangen  Neue Nummern
  SMT - 8AT16 Karte  4         0            [3]
  SMT - 8DI16 Karte  2         0            [2]

  Neue Nummern   [20270101001] 8AT16   [20270101002] 8AT16   [20270101003] 8AT16
                 [20270101004] 8DI16   [20270101005] 8DI16

  Schon mit Nummer  [Code scannen oder eingeben      ] [Hinzufügen]
    BE-8AT16-20260714002   letzter Versand 02.08.2026
    Position [SMT - 8AT16 Karte v]   Garantie [ja v]

  Benutzer [            ]              [Anlegen und Codes drucken]
```

- **Neue Nummern:** Vorgeschlagen wird die noch fehlende Menge je Position, nur bei Reparatur-Leistungen. Jede Nummer ist änderbar, z.B. auf das Datum eines alten Etiketts. Geprüft werden Aufbau und Eindeutigkeit. Ist ein unveränderter Vorschlag inzwischen vergeben, nimmt ngBVA die nächste freie Nummer.
- **Anlegen:** Je Komponente entstehen Lebenslauf und Vorgang Eingang. Vorgang und Kopf verweisen auf Auftrag und Position. Alles wird gemeinsam gespeichert oder gar nicht.
- **Mehr als bestellt:** Es erscheint ein Hinweis, gesperrt wird nichts. (Vorschlag)
- **Schon mit Nummer:** Der vorhandene Lebenslauf erhält einen neuen Eingang, ein neuer Code wird nicht gedruckt. Ist die Komponente laut Kopf noch bei uns, wird sie mit einer Meldung abgelehnt. Gehört sie einem anderen Hauptkunden, erscheint direkt beim Scannen ein Hinweis, der Eingang ist trotzdem möglich. Kennung und Kunde der Komponente bleiben dabei unverändert.
- **Garantie:** Auswahl nein, offen oder ja. Bei „ja“ entsteht je Komponente eine eigene Position mit derselben Leistung, Menge 1 und Preis 0,00 €, der Eingang verweist darauf. Die Menge der ursprünglichen Position bleibt unverändert. Wird „offen“ später im Lebenslauf auf „ja“ gesetzt, entsteht die Position dann. (Vorschlag)
- **Kürzel fehlt:** Ohne Kürzel bei Kunde oder Leistung wird nichts angelegt, die Meldung nennt, wo es fehlt.
- **Status:** Aus „angeboten“, „beauftragt“ oder „versendet“ wird beim Eingang „in Arbeit“. Bei abgeschlossenen Aufträgen ist kein Eingang möglich. (Vorschlag)
- **Danach gesperrt:** Eine Position mit Eingang kann nicht entfernt werden, auch ihre Leistung und der Kunde des Auftrags sind fest, weil beides in der Kennung steht. (Vorschlag)

Die Positionen im Auftrag erhalten die Spalte „Eingegangen“.

## Codes drucken

```
┌──────────────────────┐
│ ▓▓▓▓  BE-8AT16-      │
│ ▓▓▓▓  20270101001    │
└──────────────────────┘
```

- PDF im Format A4 für den Standard-Drucker, 3 × 8 Felder zu 70 × 37 mm. Das passt zum Ausschneiden und für gängige Etikettenbögen mit 24 Feldern. (Vorschlag)
- Der QR-Code enthält die Kennung und ist 15 mm groß, daneben steht die Kennung im Klartext.
- Nach dem Anlegen öffnet sich das PDF mit den neuen Codes. „Codes drucken“ im Auftrag gibt alle Codes des Auftrags erneut aus, im Lebenslauf einen einzelnen.
- Ist der Druckdienst nicht erreichbar, sind die Lebensläufe trotzdem angelegt und die Codes können nachgedruckt werden.
- Ein Label-Drucker kommt später nur als weiteres Seitenformat dazu.

## Seite Lebenslauf

```
Lebenslauf  [Suche / Code scannen] [Bei uns 12 | Alle]
Nummer       Kennung               Kunde          Leistung           Auftrag  Letzter Vorgang
20270101001  BE-8AT16-20270101001  Beispiel GmbH  SMT - 8AT16 Karte  1045     Eingang 01.01.2027
────────────────────────────────────────────────────────────────────────────────────────────────
BE-8AT16-20270101001 · n.D.                                   [Code drucken] [Speichern]
  Beispiel GmbH, Auftrag 1045, SMT - 8AT16 Karte
  Seriennummer [          ]   [ ] Rückfrage beim Kunden
  Vorgänge
    01.01.2027 09:12  Eingang  Auftrag 1045, SMT - 8AT16 Karte     Müller
      Fehler laut Kunde [              ]  Garantie [nein v]  Bilder (2) [Anhängen]
```

- **Liste:** Beim Öffnen steht der Filter auf „Bei uns“, das sind alle Lebensläufe mit Auftrag am Kopf. Gesucht wird in Nummer, Kennung, Kunde, Leistung, Auftragsnummer und Seriennummer. Ein Scan liefert die Kennung und findet so genau einen Lebenslauf.
- **Anzeige:** Kopf und darunter alle Vorgänge, der neueste oben. Der Auftrag ist verlinkt.
- **Gesamtstatus:** steht als farbiger Kreis mit Kurztext in der Liste und am Kopf: grün IO, rot NIO, grau n.D. (nicht definiert). Nach einem Eingang ist er n.D., IO und NIO kommen immer aus einer Prüfung. Bis es die Seite Prüfung gibt, bleibt er deshalb n.D.
- **Bilder und PDF** werden am Vorgang angehängt (KlasseId 3).

## Versand

Der Versand setzt den Verweis am Kopf zurück. Ohne ihn blieben alle Komponenten dauerhaft „bei uns“, deshalb gehört er in einfacher Form schon dazu. (Vorschlag)

- Wird der Auftrag auf „versendet“ oder „abgerechnet“ gesetzt, erhält jede seiner Komponenten, die noch bei uns ist, den Vorgang Versand. Vorher zeigt eine Rückfrage die Anzahl.
- „Storniert“ ist erst möglich, wenn keine Komponente des Auftrags mehr bei uns ist.
- Teillieferungen kommen mit dem Lieferschein.

## Fehlerfassung zurücknehmen

Bisher gilt: Vorgänge können nicht gelöscht werden. Zu viel angelegte Nummern oder ein versehentlich gesetzter Status ließen sich dann nicht korrigieren. Vorschlag für eine Ausnahme:

- Ein Eingang oder Versand kann zurückgenommen werden, solange er der letzte Vorgang ist. Der Verweis am Kopf wird dabei wiederhergestellt.
- Bleibt danach kein Vorgang übrig, entfällt auch die Komponente.

Die Regel in `__Doc/Anforderung.md` ist entsprechend ergänzt.

## Technik

- **Datenmodell:** `lblKomponente` mit `AuftragPosId` am Kopf und `lblVorgang` wie in der Anforderung. `Pruefstatus` gibt es schon, weil der Gesamtstatus darauf beruht. Die übrigen Felder für Prüfung und Reparatur, `lblPruefplan`, `lblPruefschritt` und `lblPruefergebnis` kommen mit den jeweiligen Seiten. Die Migration ergänzt nur.
- **Kürzel:** `aufLeistung` erhält `Kuerzel` samt Feld in der Oberfläche, nur bei Reparatur. Für Kunde und Leistung gilt A–Z und 0–9. Beim Kunden sind bisher Umlaute erlaubt und Ziffern nicht, das wird angepasst. Vorhandene Kürzel mit Umlauten meldet ngBVA beim Eingang.
- **Nummern:** Vergabe unter Tabellensperre wie bei der Auftragsnummer. Der Tag gilt in deutscher Zeit.
- **Druck:** neue Inhaltskomponente in `ngBVA.Druck` ohne Kopf und Fuß, mit eigenen Seitenrändern. QR-Code als SVG über die Bibliothek QRCoder.
- **REST:** `/api/lebenslaeufe`, Eingang unter `/api/auftraege/{id}/eingang`, Codes unter `/api/druck/codes`.

**Tests:** Nummernvergabe über Tageswechsel, von Hand und gleichzeitig, Eingang neuer und bekannter Komponenten, Garantie-Position, Verweis am Kopf bei Eingang, Versand und Rücknahme, gesperrte Positionen, Inhalt des PDF. Seiten und Dialoge wie die übrige Oberfläche, dazu ein Durchlauf im Browser mit Lesen eines gedruckten Codes.

## Nicht enthalten

- Seiten Prüfung und Reparatur, Prüfplan, Buchung getauschter Teile
- Automatisches Erkennen von Rückläufern: Die Frist beginnt mit der letzten bestandenen Prüfung. Bis dahin hilft die Anzeige des letzten Versands.
- Lieferschein, Versandetiketten, Teillieferungen
- Nicht reparierbare Komponenten, Austausch-Komponenten, Produkte
- Label-Drucker, Aufruf über MCP

## Ansätze

- **Gewählt: Eingang im Auftrag.** Auftrag und Abgleich sind an einer Stelle, Abweichungen werden dort gleich geändert.
- **Eigene Seite Eingang:** Einstieg über den Scan, dafür eine weitere Seite. Für Pakete ohne Auftrag wird ohnehin zuerst ein Auftrag angelegt.
