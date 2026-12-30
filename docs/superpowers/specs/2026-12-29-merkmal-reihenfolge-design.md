# Reihenfolge der Merkmale je Teile-Familie

**Ziel:** Wichtige Merkmale stehen vorne, z.B. die Kapazität bei Elkos.

**Speicherung:** `teiFamilieMerkmal` hat die Spalte `Reihenfolge`. Dasselbe Merkmal kann in jeder Familie an anderer Stelle stehen. Die Migration übernimmt die bisherige alphabetische Reihenfolge.

**Regeln:** Zuerst kommen die eigenen Merkmale, dann die geerbten in der Reihenfolge ihrer Familie, die nächstgelegene Familie zuerst. Ein Merkmal, das eine Familie selbst hat und zusätzlich erbt, gilt als geerbt. Werte eines Teils, deren Merkmal nicht mehr zur Familie gehört, stehen am Ende.

**Dialog:** Liste der zugeordneten Merkmale mit Pfeilen und Entfernen, geerbte fest am Ende. Weitere kommen über ein Auswahlfeld dazu. Beim Speichern ersetzt ein Aufruf die ganze Liste. Zuordnungen inaktiver Merkmale zeigt der Dialog nicht, sie bleiben dabei erhalten.

**Wirkung:** Teil bearbeiten, Filterleiste, Quicktipp und MCP.

**Ansätze:** Gewählt sind Pfeile. Ziehen mit der Maus braucht eigenes JavaScript und ist per Tastatur und Tablet schwieriger. Checkboxen mit Pfeilen würden zugeordnete und freie Merkmale mischen.
