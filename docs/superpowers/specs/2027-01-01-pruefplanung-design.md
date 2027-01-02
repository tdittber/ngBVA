# Prüfplanung

Stand: am 01.01.2027 freigegeben.

**Ziel:** Für jede Reparatur-Leistung ist festgelegt, was zu prüfen ist. Die spätere Seite „Prüfung“ gibt diese Schritte vor und ermittelt bei Messwerten IO oder NIO selbst.

**Einordnung:** Stammdaten für die Seite „Prüfung“, die danach kommt. Hier wird nur geplant, noch nichts geprüft.

Mit **(Vorschlag)** markierte Punkte stammen von Claude und sind mit freigegeben.

## Betrachtete Wege

1. **Die Liste zeigt alle Reparatur-Leistungen (gewählt).** Der Prüfplan entsteht beim ersten Speichern. Fehlende Prüfpläne sind sofort sichtbar.
2. Die Liste zeigt nur vorhandene Prüfpläne, „Neuer Prüfplan“ fragt zuerst nach der Leistung. Wie auf den anderen Seiten, aber fehlende Prüfpläne fallen nicht auf.

Für Eingangsprüfung und Testfeld gelten immer dieselben Prüfschritte. Getrennte Listen oder ein Kennzeichen je Schritt sind deshalb nicht nötig.

## Seite

**Stammdaten → Prüfplanung** (`/stammdaten/pruefplanung`), nach den Leistungs-Kategorien.

```
Prüfplanung
[Suchen            ]                                   [ ] Auch inaktive
Leistung               Prüfschritte  Eingangsprüfung  Geändert
Reparatur 8AT16 Karte  2             ja               02.01.2027, td      <
REPARATUR 8AO KARTE    –

Reparatur 8AT16 Karte   geändert 02.01.2027 10:15, td        [Speichern]
[x] Eingangsprüfung notwendig        Benutzer [td      ]

Prüfschritte
Nr  Prüfschritt       Art         Untere  Obere  Einheit  Dokumente
1   Sichtprüfung      attributiv                          2
2   Versorgung 24 V   messend     23,5    24,5   V        1           <

Prüfschritt [Versorgung 24 V   ]   Art [messend v]
Vorgabe     [An Klemme 1 und 2 messen                             ]
Untere Grenze [23,5]  Obere Grenze [24,5]  Einheit [V v]
[Übernehmen] [Nach oben] [Nach unten] [Deaktivieren] [Abbrechen]
  Dokumente zum Prüfschritt        [PDF anhängen] [Bild anhängen]

Dokumente zum Prüfplan             [PDF anhängen] [Bild anhängen]
```

- **Liste:** alle Leistungen der Leistungsart Reparatur. Gezählt werden aktive Prüfschritte. „–“ bedeutet, dass es noch keinen Prüfplan gibt. Hier lässt sich nichts neu anlegen oder löschen, Leistungen werden weiter unter Auftrag → Leistungen gepflegt.
- **Prüfplan entsteht** beim ersten Speichern des Kopfes oder beim ersten Prüfschritt. Dokumente am Prüfplan sind möglich, sobald es ihn gibt, Dokumente am Prüfschritt, sobald dieser angelegt ist. (Vorschlag)
- **Benutzer:** Pflicht bei jeder Änderung, auch an Dokumenten. Das Feld ist mit dem zuletzt eingegebenen Namen vorbelegt. Nur den Namen zu ändern, gilt nicht als Änderung am Prüfplan. Mit einer Anmeldung entfällt das Feld.
- **Letzte Änderung:** Datum und Benutzer am Kopf. Sie ändern sich auch, wenn ein Prüfschritt geändert oder verschoben wird oder ein Dokument angehängt, umbenannt oder entfernt wird.
- **Ungespeicherte Änderungen:** Die Rückfrage gilt auch für einen begonnenen Prüfschritt, auch beim Wechsel zu einem anderen Schritt. (Vorschlag)

## Prüfschritt

| Feld | attributiv | messend |
|---|---|---|
| Bezeichnung | Pflicht | Pflicht |
| Vorgabe (mehrzeiliger Text, was und wie zu prüfen ist) | optional | optional |
| Untere und obere Grenze | – | mindestens eine |
| Einheit | – | Pflicht |

- **attributiv:** Der Prüfer wählt später IO oder NIO.
- **messend:** Der Prüfer gibt später den Messwert in der festgelegten Einheit ein. IO ist er, wenn er zwischen den Grenzen liegt. Ein Wert genau auf der Grenze ist IO. Fehlt eine Grenze, wird auf dieser Seite nicht begrenzt.
- **Grenzen:** Dezimalzahlen, auch negativ. Die untere darf nicht größer als die obere sein. Gleiche Grenzen sind erlaubt.
- **Einheit:** Auswahl aus allen aktiven Einheiten-Katalogen, nach Katalog gruppiert. Eine Einheit, die in einem Prüfschritt verwendet wird, kann nicht gelöscht werden.
- **Art wechseln** ist möglich. Beim Wechsel zu attributiv entfallen Grenzen und Einheit. (Vorschlag)
- **Reihenfolge:** Neue Schritte kommen ans Ende, „Nach oben“ und „Nach unten“ verschieben. Die Nummer ergibt sich aus der Reihenfolge der aktiven Schritte. (Vorschlag)
- **Deaktivieren** statt Löschen. Gibt es inaktive Schritte, blendet sie „Auch inaktive Prüfschritte“ ein, dort lassen sie sich wieder aktivieren. Sie stehen dann am Ende.

## Regeln für die spätere Prüfung

Sie werden jetzt in der Anforderung festgehalten und mit der Seite „Prüfung“ umgesetzt.

- Es wird nicht erzwungen, alle Schritte durchzuführen. Nicht durchgeführte Schritte sind n.D.
- Gesamtstatus der Prüfung:

| Ergebnis der Schritte | Prüfung |
|---|---|
| mindestens einer NIO, Rest beliebig | NIO |
| alle IO | IO |
| keiner NIO, aber mindestens einer n.D. | n.D. |

- Die heutige Datenbankregel verlangt bei jeder Prüfung IO oder NIO. Sie wird mit der Seite „Prüfung“ gelockert.
- Durchgeführte Prüfungen übernehmen Bezeichnung, Grenzen und Einheit als Kopie. Spätere Änderungen am Prüfplan verändern sie nicht.

## Technische Umsetzung

- **lblPruefplan:** `LeistungId` (eindeutig), `EingangspruefungKz`, `GeaendertAm` (UTC), `GeaendertVon`. Kein AktivKz, er gilt so lange wie seine Leistung.
- **lblPruefschritt:** `PruefplanId`, `Reihenfolge`, `Bezeichnung`, `Art` (1 = attributiv, 2 = messend), `Vorgabe`, `UntereGrenze`, `ObereGrenze`, `EinheitId` (teiEinheit), `AktivKz`. Die Datenbank prüft, dass Grenzen und Einheit zur Art passen.
- **Gegenüber der bisherigen Anforderung** entfällt `Pruefungsart` am Prüfschritt. Am Vorgang bleibt sie, damit erkennbar ist, ob es eine Eingangsprüfung oder eine Prüfung im Testfeld war. `__Doc/Anforderung.md` wird angepasst.
- **Dokumente:** KlasseId 4 = lblPruefschritt wie vorgesehen, neu 6 = lblPruefplan (5 ist für aufBeleg vorgesehen).
- **Leistung:** Hat sie einen Prüfplan, kann sie nicht in eine Kategorie mit anderer Leistungsart wechseln. Bei einer deaktivierten Leistung bleibt der Prüfplan erhalten.
- **Gemeinsam gespeichert:** Jede Änderung und der Eintrag der letzten Änderung, entweder beides oder nichts. Speichern zwei Benutzer gleichzeitig den ersten Stand, entsteht trotzdem nur ein Prüfplan.
- **REST** unter `/api/pruefplaene`, adressiert über die Leistung. Fehlermeldungen wie bisher (409 bei Regelverletzung, 404 wenn nicht vorhanden).
- **Migration** ergänzt nur neue Tabellen, vorhandene Daten bleiben unverändert.

## Nicht enthalten

- Seite „Prüfung“, Prüfergebnisse und Prüfprotokoll
- Prüfschritte von einer anderen Leistung kopieren
- Drucken des Prüfplans
- Umrechnen von Messwerten in eine andere Einheit
- Verlauf früherer Änderungen, gespeichert wird nur die letzte

## Tests

- Dienst und REST: Anlegen beim ersten Speichern, nur Reparatur-Leistungen, Pflichtfelder je Art, nur eine Grenze, untere größer als obere, Reihenfolge, Deaktivieren, letzte Änderung bei Kopf, Schritt und Dokument, Benutzer fehlt, verwendete Einheit löschen, Leistungsart wechseln, gleichzeitiges erstes Speichern
- Oberfläche: Liste mit und ohne Prüfplan, Felder je Art, Schritt anlegen, ändern und verschieben, Rückfrage bei begonnenem Schritt, Dokumente an Plan und Schritt
- Browser: ganzer Ablauf an einer Testleistung, auch in Handybreite
