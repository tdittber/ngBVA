# Druckbare Dokumente

Stand: am 30.12.2026 freigegeben, mit Lagerort je Position.

**Ziel:** ngBVA erzeugt Dokumente zum Drucken als PDF. Kopf und Fuß sind für alle Dokumente einheitlich und in der Oberfläche pflegbar. Das erste Dokument ist die Stückliste, weitere sollen mit wenig Aufwand folgen.

**Rahmen:** ngBVA wird nur intern eingesetzt. Alles läuft in Docker, ohne Zugriff auf Dienste im Internet.

## Stückliste

- **Aufruf:** Knopf „Drucken“ an der gewählten Stückliste, neben „Prüfen“ und „Ausbuchen“. Das PDF öffnet sich in einem neuen Tab, gedruckt oder gespeichert wird von dort. Gedruckt wird der gespeicherte Stand.
- **Daten der Stückliste, nur auf der ersten Seite:** Bezeichnung, Beschreibung, Kategorie und letzte Änderung. Leere Angaben entfallen.
- **Positionen:** Position, Teil, Beschreibung, Lagerort, Menge, Variante. Zuerst die immer benötigten Teile, dann nach Variante, darin nach Position. Der Tabellenkopf wiederholt sich auf jeder Seite, eine Zeile wird nicht über zwei Seiten geteilt.
- **Lagerort:** Alle Orte, an denen das Teil beim Drucken Bestand hat, je Ort eine Zeile, der größte Bestand zuerst. Ohne Bestand steht dort „–“.
- **Ohne Positionen:** Der Knopf ist gesperrt, wie bei „Prüfen“.
- **Format:** A4 hoch.

```
[Logo]              Stückliste              30.12.2026
──────────────────────────────────────────────────────
Reparatur AO Karte
Kategorie: Reparatur      Letzte Änderung: 30.12.2026 14:20

Position   Teil      Beschreibung   Lagerort     Menge  Variante
IC1,IC2    TLC2264                  B_W_(C/20)       2
                                    B_W_(C/19)
──────────────────────────────────────────────────────
E&S GmbH                                 Seite 1 von 1
```

## Kopf und Fuß

- **Pflege:** Neue Seite „Drucklayouts“ unter Stammdaten. Ein Layout hat je drei Textfelder (links, Mitte, rechts) für Kopf und Fuß und ein optionales Logo. Es steht im Kopf links über dem Text.
- **Text:** Mehrzeilig, ohne Formatierung. HTML wird als normaler Text gedruckt.
- **Platzhalter:** `{Titel}` (z.B. Stückliste), `{Bezeichnung}` (z.B. Reparatur AO Karte), `{Datum}`, `{Uhrzeit}`, `{Seite}`, `{Seiten}`. Datum und Uhrzeit gelten in deutscher Zeit. Ein unbekannter Platzhalter wird beim Speichern abgelehnt.
- **Gültigkeit:** Ein Standardlayout gilt für alle Dokumente. Für eine Dokumentart kann es genau ein abweichendes geben, das den Standard ganz ersetzt.
- **Vorschau:** Ein Knopf im Dialog öffnet ein Beispiel-PDF mit den gespeicherten Angaben.
- **Auslieferung:** Die Migration legt den Standard an: Kopf Mitte `{Titel}`, Kopf rechts `{Datum}`, Fuß rechts `Seite {Seite} von {Seiten}`. Firmentext und Logo trägt der Benutzer ein.

`{Benutzer}` gibt es vorerst nicht. Ohne Anmeldung ist der Name nur nach einer Buchung bekannt und wäre meist leer.

## Technik

- **Ablauf:** Browser → Web (`/druck/stuecklisten/{id}`) → Service (`GET /api/druck/stuecklisten/{id}`) → Gotenberg → PDF zurück. Die Oberfläche reicht das PDF durch wie heute die Dokumente, aber ohne Zwischenspeichern im Browser.
- **Vorlagen:** Neues Projekt `ngBVA.Druck` mit Razor-Komponenten und eigenem Druck-CSS in den E&S-Farben. Ein gemeinsamer Rahmen setzt Kopf, Fuß und Format, je Dokumentart kommt nur eine Komponente für den Inhalt dazu. Der Service erzeugt daraus das HTML. So kann er Dokumente später auch ohne Oberfläche erstellen, z.B. zum Ablegen.
- **Gotenberg:** Eigener Container `druck` mit fester Version, Stand heute 9.19.1. Er hat keinen Port nach außen, nur der Service spricht ihn an. Logo und CSS stehen direkt im HTML, damit nichts nachgeladen wird.
- **Datenmodell:** `drkLayout` mit Bezeichnung, Dokumentart (leer = Standard, sonst eindeutig), sechs Textfeldern und AktivKz. Der Standard lässt sich nicht deaktivieren. Das Logo liegt als Bild in der Dokumentenablage und wird über `dokDok2Tab` zugeordnet, mit einer neuen KlasseId für `drkLayout`. Beim Umsetzen wird `__Doc/Anforderung.md` ergänzt.
- **Fehler:** Ist Gotenberg nicht erreichbar, zeigt der Tab „Der Druckdienst ist nicht erreichbar.“ Der Rest der Anwendung läuft weiter.

**Zuerst zu klären:** Ein kurzer Versuch zeigt, ob Logo, Seitenzahlen und Umlaute in Kopf und Fuß mit der gewählten Gotenberg-Version richtig erscheinen. Erst danach entstehen Datenmodell und Pflegeseite.

**Tests:** Platzhalter und Layout-Auswahl ohne Container. Service und Gotenberg zusammen in echten Containern: gültiges PDF, erwarteter Text, richtige Seitenzahl bei einer langen Stückliste. Knopf und Pflegeseite wie die übrige Oberfläche.

## Nicht enthalten

- Bestandsmengen auf der Stückliste
- Freier Layout-Editor, Schriftwahl oder Farben je Layout
- Automatisches Ablegen oder Versenden der PDFs
- Etiketten, Druck direkt auf einen Drucker, Aufruf über MCP

## Ansätze

- **Gewählt: HTML-Vorlagen mit Gotenberg.** Das PDF ist immer gleich, vorhandenes Wissen zu Blazor und CSS reicht aus, MIT-Lizenz. Nachteil ist ein weiterer Container mit Chromium.
- **Druckansicht im Browser:** Keine zusätzliche Software, aber abhängig von Browser und Druckdialog und ohne PDF im Service.
- **QuestPDF:** Kein Container, aber Layout in C# und nur unter 1 Mio. USD Jahresumsatz kostenlos.
- **MigraDoc:** Kein Container, aber Layout in C#, und Schriften müssen in den Service-Container.
