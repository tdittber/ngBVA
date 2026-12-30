# Letzte Buchung, Sortierung und Spaltenauswahl

**Ziel:** Listen lassen sich nach jeder Spalte sortieren. Teile und Lagerorte zeigen ihre letzte Buchung, ohne dafür die Buchungen zu durchsuchen.

**Speicherung:** `teiTeil` hat `LetzteBuchungAm`, `LetzterLagerortId` und `LetzteBuchungsart`, `teiLagerort` hat `LetzteBuchungAm` und `LetztesTeilId`. Die Daten sind absichtlich doppelt gehalten. Gespeichert ist die Id, damit Umbenennungen sofort stimmen.

**Trigger:** Nach jeder neuen Zeile in `teiBuchung` aktualisiert er Teil und Lagerort, außer dort steht schon eine spätere Buchung. Zugang und Abgang zählen gleich, bei einer Umbuchung ist der Ziel-Lagerort der letzte. Die Migration füllt vorhandene Daten nach. Ändern und Löschen von Buchungen sind nicht vorgesehen und werden vom Trigger nicht behandelt.

**Symbol:** Hinter dem letzten Lagerort eines Teils steht ein grüner Kreis mit Plus (Zugang) oder ein roter mit Minus (Abgang). So ist erkennbar, dass an einem zuletzt ausgebuchten Lagerort womöglich nichts mehr liegt.

**Sperren:** Umbuchungen sperren beide Lagerorte in der Reihenfolge ihrer Id, damit sich gegenläufige Umbuchungen nicht blockieren.

**Sortieren:** Ein Klick auf den Spaltenkopf sortiert, ein weiterer kehrt die Richtung um. Leere Werte stehen immer am Ende. Die Teile-Liste kommt seitenweise und wird deshalb in der Datenbank sortiert, alle anderen Tabellen in der Oberfläche. Teile-Familien behalten ihren Baum und werden je Ebene sortiert. Ausgenommen sind Eingabetabellen in Dialogen und die Dokumente am Teil, die keine Spaltenköpfe haben.

**Spalten:** Bei Teile und Lagerorte lassen sich alle Spalten außer der Bezeichnung ausblenden. Der Browser merkt sich die ausgeblendeten Spalten. Der Knopf dafür steht als Symbol in der Kopfzeile über „Bearbeiten“, weil er zur Tabelle gehört und nicht zum Anlegen. Diese letzte Spalte bleibt beim seitlichen Rollen stehen.

**Uhrzeit:** Gespeichert in UTC, angezeigt in deutscher Zeit.

**Nicht enthalten:** Der Bestand wird weiter aus den Buchungen summiert.

**Ansätze:** Gewählt ist die Erweiterung der vorhandenen Tabellen. QuickGrid kann sortieren, aber keine Spaltenauswahl speichern, und alle Tabellen müssten umgebaut werden.
