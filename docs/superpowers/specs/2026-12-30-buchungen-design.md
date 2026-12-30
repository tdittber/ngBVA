# Buchungen einsehen

**Ziel:** Die Buchungs-Historie lässt sich in der Oberfläche nachlesen, z.B. warum der letzte Lagerort eines Teils leer ist.

**Seite:** Gruppe Teile, Adresse `/buchungen`. Die Liste zeigt Zeitpunkt, Teil, Lagerort, Art, Menge, Benutzer und Bemerkung, die neueste Buchung zuerst. Sortieren, Spaltenauswahl und Blättern wie bei Teile. Die Art erscheint als Symbol wie beim letzten Lagerort.

**Filter:** Text in Teil, Lagerort oder Bemerkung, Buchungsart und Zeitraum. Von und Bis sind Tage in deutscher Zeit, der letzte Tag zählt mit.

**Sprung vom Teil:** „Historie“ in der Kachel Lagerorte öffnet `/buchungen?teilId=…`. Die Seite nennt das Teil und kann den Filter aufheben.

**Regeln:** Nur ansehen. Korrekturen laufen über eine Gegenbuchung, gebucht wird am Teil. Eine Umbuchung erscheint als Abgang und Zugang. Buchungen inaktiver Teile und Lagerorte bleiben sichtbar.

**Technik:** `POST /api/buchungen/suche` sucht, sortiert und blättert in der Datenbank. Das Datenmodell bleibt unverändert.

**Nicht enthalten:** Buchen von dieser Seite, Suche über MCP.

**Ansätze:** Gewählt ist die seitenweise Suche im Service. Alle Buchungen im Browser zu filtern wäre einfacher, wird aber mit wachsender Historie langsam. Eine Historie nur am Teil beantwortet nicht, was an einem Tag gebucht wurde.
