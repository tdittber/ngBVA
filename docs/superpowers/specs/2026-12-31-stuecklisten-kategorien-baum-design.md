# Stücklisten-Kategorien als Baum

Stand: am 31.12.2026 freigegeben.

**Ziel:** Stücklisten-Kategorien können Unterkategorien haben, einheitlich mit Teile-Familien und Leistungs-Kategorien.

- **Pflege:** Liste eingerückt als Baum, im Dialog das Feld „Übergeordnete Kategorie“. Die Tiefe ist beliebig.
- **Filter der Stücklisten:** Eine Kategorie schließt ihre Unterkategorien ein. „Ohne Kategorie“ bleibt.
- **Anzeige:** Spalte und gedruckte Stückliste zeigen den ganzen Pfad, z.B. „Reparatur / SMT“.
- **Regeln:** Eine Kategorie kann nicht unter sich selbst eingeordnet werden. Die Bezeichnung ist innerhalb der übergeordneten Kategorie eindeutig, auch auf der obersten Ebene.
- **Datenbank:** `teiStuecklisteKategorie` bekommt eine optionale `ParentId`. Vorhandene Kategorien bleiben auf der obersten Ebene.
- **Tests:** Regeln, Filter und Druck.

**Nicht enthalten:** Leistungsart, vorgegebene Kategorien, Verbindung zu den Leistungs-Kategorien.

## Ansätze

- **Gewählt: eigener Baum** nach dem Muster der Leistungs-Kategorien. Frei gliederbar, ähnliche Kategorien werden aber zweimal gepflegt.
- **Gemeinsamer Baum mit den Leistungs-Kategorien:** verworfen, die Stückliste behält ihre eigene Kategorie.
- **Feste zweite Ebene:** kaum einfacher und abweichend von den anderen Bäumen.
