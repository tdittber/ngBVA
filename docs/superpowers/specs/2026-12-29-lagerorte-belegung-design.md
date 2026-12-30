# Lagerorte mit Belegung

**Ziel:** Die Seite Lagerorte gehört zum Bereich Teile. Sie zeigt, welche Teile an einem Lagerort eingebucht sind, und findet leere, belegte und mehrfach belegte Lagerorte.

**Aufbau:**

- Navigation: Gruppe Teile, Adresse `/lagerorte`. `/stammdaten/lagerorte` entfällt.
- Liste: Bezeichnung und Anzahl verschiedener Teile mit Bestand. Suche, „Auch inaktive“ und Pflegedialog bleiben.
- Filter: Checkboxen „Nur leere“, „Nur belegte“, „Nur mehrfach belegte“, höchstens eine ist aktiv. Ohne Haken erscheinen alle Lagerorte.
- Auswahl: Unter der Liste stehen die eingebuchten Teile des gewählten Lagerorts mit Beschreibung, Teile-Familie und Bestand an diesem Ort.

**Regeln:** Belegt ist ein Lagerort, wenn mindestens ein Teil dort einen Bestand ungleich 0 hat, mehrfach belegt ab zwei verschiedenen Teilen. Vollständig ausgebuchte Teile zählen nicht. Inaktive Teile kommen nicht vor, weil sich ein Teil mit Bestand nicht deaktivieren lässt.

**Technik:** Der Service liefert die Anzahl je Lagerort mit, eine weitere Abfrage liefert die Teile eines Lagerorts. `StammListe` bekommt eine optionale Zeilenauswahl, die anderen Stammdaten-Seiten bleiben unverändert.

**Nicht enthalten:** Buchen und Umbuchen von dieser Seite.

**Ansätze:** Gewählt ist die erweiterte `StammListe`. Eine eigenständige Seite wie bei Teile würde Suche, Dialog und Fehlerbehandlung doppeln. Ein Lagerort-Filter auf der Teile-Seite könnte keine leeren Lagerorte zeigen.
