# Stücklisten im Bereich Teile

**Ziel:** Stücklisten werden im täglichen Arbeiten genutzt: finden, pflegen, auf Verfügbarkeit prüfen und ausbuchen.

**Seite:** Gruppe Teile, Adresse `/stuecklisten`. Die Liste zeigt ID, Bezeichnung, Beschreibung, Kategorie und letzte Änderung. ID und Bezeichnung sind immer sichtbar. Gefiltert wird nach Kategorie. Gepflegt wird unterhalb der Liste, einen Dialog zum Bearbeiten gibt es nicht. Kopfdaten haben einen Speichern-Knopf, Positionen werden sofort gespeichert.

**Kategorie:** Eigenes Stammdatum `teiStuecklisteKategorie` mit Pflegeseite. Eine Stückliste hat höchstens eine.

**Variante:** Text an der Position, z.B. ein Fehlerbild. Leer heißt immer benötigt. Eine vorhandene Schreibweise wird unabhängig von Groß- und Kleinschreibung übernommen.

**Letzte Änderung:** `GeaendertAm` an `teiStueckliste`, gesetzt von Triggern bei Änderungen an der Stückliste oder ihren Positionen. Ausbuchen zählt nicht. Bei vorhandenen Stücklisten bleibt sie bis zur nächsten Änderung leer.

**Prüfen:** Bedarf für eine Anzahl, immer mit den Teilen ohne Variante, auf Wunsch zusätzlich mit genau einer Variante.

**Ausbuchen:** Je Teil ist der kleinste Lagerbestand vorgeschlagen, der allein reicht, sonst mehrere Lagerorte ab dem größten Bestand. Die Mengen sind änderbar, müssen in Summe aber den Bedarf ergeben. Alles wird in einer Transaktion gebucht oder nichts. Die Bemerkung jeder Buchung nennt die Stückliste. Gesperrt werden erst alle Teile, dann alle Lagerorte, jeweils nach Id, damit sich gleichzeitige Buchungen nicht blockieren.

**Nicht enthalten:** Ausbuchen über MCP, Rückgängig.

**Ansätze:** Varianten als eigene Tabelle könnten das Fehlerbild beschreiben und ließen sich an einer Stelle umbenennen. Zurückgestellt, bis der Reparatur-Ablauf darauf aufbaut.
