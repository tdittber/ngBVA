# Komponenteneingang und Lebenslauf: Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Beim Auftrag werden eingehende Komponenten erfasst, erhalten Nummer und Code als PDF und einen Lebenslauf, der auf einer eigenen Seite zu finden ist.

**Architecture:** Ein neuer `LebenslaufDienst` besitzt `lblKomponente` und `lblVorgang` (Nummern, Eingang, Versand, Rücknahme). `AuftragDienst` ruft ihn beim Statuswechsel auf und sperrt Positionen mit Eingang. Der Druck nutzt das vorhandene Paar `ngBVA.Druck` und Gotenberg, die Oberfläche `StammListe` und `PflegeDialog`.

**Tech Stack:** .NET 10, EF Core mit PostgreSQL 18, Minimal API, Blazor Server, Gotenberg, xunit, bunit, Testcontainers, neu QRCoder

**Spec:** `docs/superpowers/specs/2027-01-01-komponenteneingang-lebenslauf-design.md`, Datenmodell in `__Doc/Anforderung.md`, Abschnitt Rückverfolgbarkeit

## Global Constraints

- **Keine Commits.** Git macht der Benutzer selbst. Der Arbeitsbaum enthält bereits nicht committete Arbeit (Kunden, Aufträge), sie darf nicht verworfen werden.
- Bezeichner, Kommentare und Meldungen auf Deutsch, Stil wie in den Nachbardateien (Tupel-Zuweisungen, kurze `<summary>`).
- Fachliche Fehler als `RegelverletzungException`, daraus wird 409 mit `detail`. Nicht vorhandene Datensätze liefern 404.
- Nummer: `JJJJMMTTnnn`, 11 Ziffern, laufende Nummer je Tag ab `001`, Tag in deutscher Zeit (`Zeit.Tag`).
- Kennung: `{Kürzel Kunde}-{Kürzel Leistung}-{Nummer}`, nach der Vergabe unveränderlich.
- Kürzel: nur `A–Z` und `0–9`, Kleinbuchstaben werden umgewandelt.
- Migrationen ergänzen nur. Zeitpunkte in UTC.
- Tests brauchen Docker. Einmal bauen, dann die drei Projekte gleichzeitig mit `--no-build` (siehe unten).

**Alle Tests** (Git Bash), Ausgangsstand am 01.01.2027: 58 + 38 + 67 bestanden.

```bash
dotnet build ngBVA.slnx -v q --nologo && for p in Daten Service Web; do dotnet test tests/ngBVA.$p.Tests --no-build --nologo & done; wait
```

## Review Focus

1. **Der Scanner sendet Enter:** Der Dialog darf dadurch nicht gespeichert werden, die Komponente wird nur zur Liste hinzugefügt (Task 6).
2. **Zwei Personen erfassen gleichzeitig:** Jede Komponente erhält eine eigene Nummer, niemand sieht einen Fehler (Task 2).
3. **Dieselbe Komponente zweimal gescannt:** Es entsteht nur ein Eingang (Task 3 und 6).
4. **Code klein geschrieben, mit Leerzeichen oder nur die Nummer eingegeben:** Die Komponente wird gefunden (Task 3).
5. **Menge 1,5 oder schon mehr eingegangen als bestellt:** Der Vorschlag ist eine ganze Zahl und nie negativ (Task 6).

## Festlegungen dieses Plans

- Die nächste Nummer ist die höchste des Tages plus 1. Zurückgenommene Nummern dazwischen werden nicht neu vergeben, weil ihr Etikett schon gedruckt sein kann.
- Garantie „ja“ lässt sich nicht mehr ändern, weil die ursprüngliche Position danach nicht mehr bekannt ist. Korrigiert wird über die Rücknahme des Eingangs. Die dabei übrig bleibende Position entfernt der Benutzer.
- Ein neues Fenster kann der Browser blockieren. Deshalb steht nach dem Anlegen zusätzlich ein Link auf das PDF in der Erfolgsmeldung.
- Ist der Auftrag eines Vorgangs abgeschlossen, ist keine Rücknahme möglich. Zuerst wird sein Status zurückgesetzt.

## Dateien

| Datei | Aufgabe |
|---|---|
| `src/ngBVA.Vertraege/Lebenslaeufe.cs` (neu) | Enums, Ein- und Ausgaben |
| `src/ngBVA.Daten/Entitaeten/Lebenslaeufe.cs` (neu) | `LblKomponente`, `LblVorgang` |
| `src/ngBVA.Daten/Dienste/Kuerzel.cs` (neu) | Prüfung der Kürzel |
| `src/ngBVA.Daten/Dienste/KomponenteNummer.cs` (neu) | Aufbau und Vergabe, ohne Datenbank |
| `src/ngBVA.Daten/Dienste/LebenslaufDienst.cs` (neu) | alle Zugriffe auf Lebensläufe |
| `src/ngBVA.Druck/CodesInhalt.razor`, `QrCode.cs` (neu) | Blatt mit Codes |
| `src/ngBVA.Web/Components/Dialoge/EingangDialog.razor` (neu) | Eingang erfassen |
| `src/ngBVA.Web/Components/Seiten/Lebenslaeufe.razor`, `LebenslaufAnsicht.razor` (neu) | Seite Lebenslauf |
| `tests/ngBVA.Service.Tests/LebenslaufTests.cs`, `tests/ngBVA.Web.Tests/LebenslaufTests.cs`, `tests/ngBVA.Daten.Tests/KomponenteNummerTests.cs` (neu) | Tests |

---

### Task 1: Kürzel an Leistung und Kunde

**Files:**
- Create: `src/ngBVA.Daten/Dienste/Kuerzel.cs`
- Modify: `Entitaeten/Leistungen.cs`, `Dienste/LeistungDienst.cs`, `Dienste/KundeDienst.cs` (alle in `src/ngBVA.Daten`), `src/ngBVA.Vertraege/Leistungen.cs`, `src/ngBVA.Web/Components/LeistungAnsicht.razor`, `src/ngBVA.Web/Components/Dialoge/KundeDialog.razor` (Hinweistext)
- Test: `tests/ngBVA.Service.Tests/ServiceTests.cs`, `tests/ngBVA.Web.Tests/DialogTests.cs`

**Interfaces:**
- Produces: `internal static class Kuerzel { static string? Pruefen(string? wert); }`, leer wird `null`. `AufLeistung.Kuerzel` (`string?`). `LeistungEingabe` und `LeistungDto` erhalten am Ende `string? Kuerzel = null`. `LeistungRegeln.MitKuerzel(Leistungsart)`, nur bei Reparatur wahr.

- [ ] **Step 1: Tests schreiben.** In `ServiceTests`, im Kundentest das bisherige Beispiel `"A1"` durch `"Ä1"` ersetzen. Neu:

```csharp
[Fact]
public async Task Kuerzel_der_Leistung_nur_bei_Reparatur_und_nur_aus_Buchstaben_und_Ziffern()
{
    async Task<HttpResponseMessage> SendenAsync(int kategorie, string kuerzel) =>
        await _http.PostAsJsonAsync("/api/leistungen", new LeistungEingabe(Name("L"), kategorie, 10, Kuerzel: kuerzel));
    foreach (var (kategorie, kuerzel, meldung) in new[] { (1, "8ÄT", "A–Z"), (1, "8-AT", "A–Z"), (2, "AKKU", "kein Kürzel") })
    {
        var antwort = await SendenAsync(kategorie, kuerzel);
        Assert.Equal(HttpStatusCode.Conflict, antwort.StatusCode);
        Assert.Contains(meldung, (string)(await antwort.Content.ReadFromJsonAsync<JsonNode>())!["detail"]!);
    }
    var id = (await (await SendenAsync(1, " 8at16 ")).Content.ReadFromJsonAsync<NeueId>())!.Id;
    Assert.Equal("8AT16", (await _http.GetFromJsonAsync<List<LeistungDto>>("/api/leistungen"))!.Single(l => l.Id == id).Kuerzel);
    // Mehrere Leistungen für dieselbe Karte dürfen dasselbe Kürzel haben.
    Assert.Equal(HttpStatusCode.Created, (await SendenAsync(1, "8AT16")).StatusCode);
}
```

  In `DialogTests.Leistung_anlegen_filtern_aendern_und_Preisliste_waehlen`: bei Kategorie Reparatur `[name=kuerzel]` mit `8at16` füllen und nach dem Speichern `"8AT16"` prüfen. Bei einer Produkt-Kategorie ohne Inhalt ist das Feld nicht vorhanden.
- [ ] **Step 2: Tests laufen lassen.** `dotnet test tests/ngBVA.Service.Tests --nologo --filter "Kuerzel|Kunde"`, erwartet: Übersetzungsfehler, `LeistungEingabe` kennt `Kuerzel` nicht.
- [ ] **Step 3: Umsetzen.** Meldungen: „Das Kürzel darf nur aus den Buchstaben A–Z und Ziffern bestehen.“ und „Bei der Leistungsart {art} gibt es kein Kürzel. Bitte das Feld leeren oder eine andere Kategorie wählen.“ `KundeDienst` nutzt dieselbe Prüfung statt `char.IsLetter`. Im Formular steht das Feld „Kürzel für die Kennung“ und bleibt wie der Reparatur-Text sichtbar, solange es ausgefüllt ist. Die Spalte kommt mit der Migration in Task 2, deshalb hier schon `dotnet ef migrations add LeistungKuerzel --project src/ngBVA.Daten --startup-project src/ngBVA.Service`.
- [ ] **Step 4: Alle Tests laufen lassen.** Erwartet: alles bestanden.

### Task 2: Datenmodell, Nummern und Eingang neuer Komponenten

**Files:**
- Create: `src/ngBVA.Vertraege/Lebenslaeufe.cs`, `src/ngBVA.Daten/Entitaeten/Lebenslaeufe.cs`, `src/ngBVA.Daten/Dienste/KomponenteNummer.cs`, `src/ngBVA.Daten/Dienste/LebenslaufDienst.cs`, Migration `Lebenslauf`
- Modify: `src/ngBVA.Daten/BvaDbContext.cs`, `src/ngBVA.Daten/Dienste/KundeDienst.cs`, `src/ngBVA.Daten/Dienste/LeistungDienst.cs` (`Art` intern zugänglich), `src/ngBVA.Service/Program.cs`, `src/ngBVA.Service/Endpunkte.cs`
- Test: `tests/ngBVA.Daten.Tests/KomponenteNummerTests.cs`, `tests/ngBVA.Service.Tests/LebenslaufTests.cs`

**Interfaces:**
- Consumes: `Kuerzel.Pruefen`, `AufLeistung.Kuerzel`
- Produces (Verträge):

```csharp
public enum Vorgangsart { Eingang = 1, Reparatur = 2, Pruefung = 3, Versand = 4 }
public enum Garantie { Offen = 1, Ja = 2, Nein = 3 }
/// <summary>Ohne Nummer vergibt ngBVA die nächste freie.</summary>
public record EingangNeu(int PosId, string? Nummer = null);
public record EingangBekannt(int KomponenteId, int PosId, Garantie Garantie = Garantie.Nein);
public record EingangEingabe(List<EingangNeu> Neue, List<EingangBekannt> Bekannte, string Benutzer);
public record EingangErgebnis(List<int> NeueIds);
/// <summary>Auftrag ist nur gesetzt, solange die Komponente bei uns ist. Leistung ist die des letzten Eingangs.</summary>
public record LebenslaufDto(int Id, string Nummer, string Kennung, int KundeId, string Kunde, string? Seriennummer, bool KlaerungKz, string Leistung,
    int? AuftragId, int? AuftragNummer, Vorgangsart LetzterVorgang, DateTime LetzterZeitpunkt, DateTime? LetzterVersand);
public record VorgangDto(int Id, Vorgangsart Art, DateTime Zeitpunkt, string Benutzer, int? AuftragId, int? AuftragNummer, string? Leistung,
    string? Fehlerbeschreibung, Garantie? Garantie, string? Beschreibung, List<DokumentZeile> Dokumente);
public record LebenslaufDetail(List<VorgangDto> Vorgaenge); // neuester zuerst
```

- Produces (Dienste): `KomponenteNummer.Pruefen(string) : string`, `KomponenteNummer.Naechste(DateOnly tag, IReadOnlyCollection<string> vergeben, int anzahl) : List<string>`, `LebenslaufDienst.NummernAsync(int anzahl, ct) : List<string>`, `.EingangAsync(int auftragId, EingangEingabe e, ct) : EingangErgebnis?`, `.AlleAsync(ct) : List<LebenslaufDto>`, `.DetailAsync(int id, ct) : LebenslaufDetail?`, `KundeDienst.Wirksam(Baum<AufKunde>, int)` als `internal static`.
- Produces (REST): `POST /api/auftraege/{id}/eingang` (200), `GET /api/lebenslaeufe`, `GET /api/lebenslaeufe/{id}`, `GET /api/lebenslaeufe/nummern?anzahl=`

- [ ] **Step 1: Nummerntest schreiben.**

```csharp
public class KomponenteNummerTests
{
    private static readonly DateOnly _tag = new(2027, 1, 1);

    [Fact]
    public void Zaehlt_je_Tag_ab_eins_und_nach_der_hoechsten_weiter()
    {
        Assert.Equal(["20270101001", "20270101002"], KomponenteNummer.Naechste(_tag, ["20261231007"], 2));
        Assert.Equal(["20270101006"], KomponenteNummer.Naechste(_tag, ["20270101002", "20270101005"], 1));
        Assert.Contains("keine Nummer", Assert.Throws<RegelverletzungException>(() => KomponenteNummer.Naechste(_tag, ["20270101998"], 2)).Message);
    }

    [Theory]
    [InlineData("2027010101")] [InlineData("20271301001")] [InlineData("20270101000")] [InlineData("2027010100A")]
    public void Falscher_Aufbau_wird_abgelehnt(string nummer) => Assert.Throws<RegelverletzungException>(() => KomponenteNummer.Pruefen(nummer));

    [Fact]
    public void Nummer_wird_ohne_Leerzeichen_uebernommen() => Assert.Equal("20240315001", KomponenteNummer.Pruefen(" 20240315001 "));
}
```

- [ ] **Step 2: Servicetests schreiben.** `LebenslaufTests` mit `IClassFixture<ServiceFixture>` und den Helfern `NeuAsync`, `AbgelehntAsync` wie in `ServiceTests`. Dazu `AuftragAsync(decimal menge, string kuerzel = "8AT16")`, das Kunde, Reparatur-Leistung (Kategorie 1), Auftrag und Position anlegt und `(Auftrag, Pos, KundeKuerzel)` liefert, sowie `EingangAsync(int auftrag, EingangEingabe e) : EingangErgebnis`. Tests mit diesen Prüfungen:
  - `Eingang_legt_Lebenslaeufe_mit_Nummer_und_Bezug_an`: zwei neue ohne Nummer und eine mit `20240315` plus zufälligen drei Stellen ab 001. Alle drei haben Kennung `{KundeKuerzel}-8AT16-{Nummer}`, `AuftragId` des Auftrags, `LetzterVorgang == Eingang`. Detail enthält genau einen Vorgang mit Benutzer und Auftrag. Auftragsstatus wechselt von `Beauftragt` auf `InArbeit`, `StatusSeit` ist neuer.
  - `Eingang_wird_ganz_oder_gar_nicht_gespeichert`: eine neue ohne Nummer und eine mit bereits vergebener Nummer, Meldung enthält „bereits vergeben“, danach kein Lebenslauf zum Auftrag. Ebenso zweimal dieselbe Nummer in einer Anfrage.
  - `Eingang_prueft_Auftrag_Position_und_Kuerzel`: leere Anfrage „mindestens eine Komponente“, leerer Benutzer „Benutzer“, Position eines anderen Auftrags „gehört nicht zu diesem Auftrag“, Produkt-Leistung „Reparatur“, Leistung ohne Kürzel (Meldung enthält ihre Bezeichnung), Auftrag `Abgerechnet` „abgeschlossen“, Auftrag 999999 liefert 404.
  - `Standort_nutzt_das_Kuerzel_des_Hauptkunden`: Auftrag für einen Standort ohne eigenes Kürzel, die Kennung beginnt mit dem des Hauptkunden.
  - `Gleichzeitige_Eingaenge_erhalten_verschiedene_Nummern`: acht parallele Anfragen mit je zwei neuen Komponenten ohne Nummer, alle erfolgreich, 16 verschiedene Nummern.
- [ ] **Step 3: Tests laufen lassen.** `dotnet test tests/ngBVA.Daten.Tests --nologo --filter KomponenteNummer`, erwartet: Übersetzungsfehler.
- [ ] **Step 4: Entitäten und Migration.** Felder wie in der Anforderung, aber ohne `Variante`, `Pruefungsart`, `Pruefstatus` und `Fehlerbild`. Eindeutige Indizes auf `Nummer` und `Kennung`. Prüfbedingungen: `CK_lblVorgang_Auftrag` (`"Vorgangsart" IN (2, 3) OR "AuftragPosId" IS NOT NULL`), `CK_lblVorgang_Eingang` (`"Vorgangsart" = 1 OR ("Garantie" IS NULL AND "Fehlerbeschreibung" IS NULL)`). `DbSet`: `Komponenten`, `Vorgaenge`. `dotnet ef migrations add Lebenslauf --project src/ngBVA.Daten --startup-project src/ngBVA.Service`, die Datei darf kein `Drop` oder `Alter` in `Up` enthalten.
- [ ] **Step 5: Dienst und Endpunkte.** Ablauf von `EingangAsync` in einer Transaktion: `LOCK TABLE "lblKomponente" IN SHARE ROW EXCLUSIVE MODE`, prüfen, zuerst Nummern von Hand, danach die übrigen über `Naechste` einschließlich der gerade von Hand vergebenen. Status `Angeboten`, `Beauftragt` oder `Versendet` wird `InArbeit` mit neuem `StatusSeit`. `Garantie` bleibt bei neuen Komponenten leer. Bekannte Komponenten behandelt Task 3, bis dahin wirft eine nicht leere Liste eine `RegelverletzungException`.
- [ ] **Step 6: Alle Tests laufen lassen.** Erwartet: alles bestanden.

### Task 3: Eingang bekannter Komponenten und Garantie

**Files:**
- Modify: `src/ngBVA.Daten/Dienste/LebenslaufDienst.cs`, `src/ngBVA.Vertraege/Lebenslaeufe.cs`, `src/ngBVA.Service/Endpunkte.cs`
- Test: `tests/ngBVA.Service.Tests/LebenslaufTests.cs`

**Interfaces:**
- Consumes: `EingangBekannt`, `EingangAsync`, `Baum<T>.Oberster`
- Produces: `LebenslaufDienst.MitCodeAsync(string code, ct) : LebenslaufDto` mit `GET /api/lebenslaeufe/code/{code}`, `.EingangAendernAsync(int id, int vorgangId, VorgangEingabe e, ct) : bool` mit `PUT /api/lebenslaeufe/{id}/vorgaenge/{vorgangId}`, `record VorgangEingabe(string? Fehlerbeschreibung = null, Garantie? Garantie = null)`, privat `Task<AufAuftragPos> GarantiePositionAsync(AufAuftragPos vorlage, ct)`

Der Versand entsteht erst in Task 4. Bis dahin setzt ein Testhelfer `VersandVonHandAsync(int id)` den Kopf über einen eigenen `BvaDbContext` zurück. Dafür erhält `ServiceFixture` die Eigenschaft `string Verbindung`. Task 4 ersetzt den Helfer.

- [ ] **Step 1: Tests schreiben.**
  - `Code_findet_Kennung_und_Nummer_in_jeder_Schreibweise`: Kennung, Kennung klein mit Leerzeichen davor und dahinter und nur die Nummer liefern dieselbe Id. Ein unbekannter Code liefert 409 mit „keinen Lebenslauf“.
  - `Bekannte_Komponente_erhaelt_nur_einen_neuen_Eingang`: nach dem Versand im zweiten Auftrag erfassen. Id, Nummer und Kennung bleiben gleich, zwei Vorgänge, `AuftragId` ist der zweite Auftrag, `NeueIds` ist leer.
  - `Bekannte_Komponente_wird_abgelehnt`: noch bei uns „ist noch bei uns“ mit Auftragsnummer, zweimal in einer Anfrage „mehrfach“. Ein anderer Kunde ist erlaubt, bei einem anderen Hauptkunden warnt der Dialog.
  - `Garantie_erhaelt_je_Komponente_eine_eigene_Position`: zwei bekannte mit `Garantie.Ja` auf einer Position mit Menge 4. Danach drei Positionen: die ursprüngliche unverändert mit Menge 4 und altem Preis, zwei mit derselben Leistung, Menge 1, Preis 0. Jeder Eingang verweist auf seine eigene.
  - `Offene_Garantie_wird_spaeter_entschieden`: `Offen` legt keine Position an. `PUT` mit `Ja` legt sie an und setzt Vorgang und Kopf um. Danach `PUT` mit `Nein` ergibt „zurücknehmen“. Die Fehlerbeschreibung bleibt weiter änderbar. Ist der Auftrag abgeschlossen, ergibt der Wechsel auf `Ja` „abgeschlossen“.
- [ ] **Step 2: Tests laufen lassen.** `dotnet test tests/ngBVA.Service.Tests --nologo --filter LebenslaufTests`, erwartet: die neuen Tests scheitern.
- [ ] **Step 3: Umsetzen.** Der Vergleich des Codes läuft über `Trim().ToUpperInvariant()`. Die Garantie-Position steht am Ende des Auftrags (`Reihenfolge` = höchste + 1) ohne Position des Kunden. Beim Ändern der Garantie gilt dieselbe Tabellensperre wie beim Eingang.
- [ ] **Step 4: Alle Tests laufen lassen.** Erwartet: alles bestanden.

### Task 4: Versand, Rücknahme, Sperren und Pflege

**Files:**
- Modify: `src/ngBVA.Daten/Dienste/AuftragDienst.cs`, `LebenslaufDienst.cs`, `DokumentDienst.cs`, `src/ngBVA.Daten/Entitaeten/Dokumente.cs`, `src/ngBVA.Vertraege/Auftraege.cs`, `Lebenslaeufe.cs`, `src/ngBVA.Service/Endpunkte.cs`
- Test: `tests/ngBVA.Service.Tests/LebenslaufTests.cs`

**Interfaces:**
- Produces: `LebenslaufDienst.VersandBuchenAsync(int auftragId, string? benutzer, ct)` (ohne eigene Transaktion), `.VorgangZuruecknehmenAsync(int id, int vorgangId, ct) : bool` mit `DELETE /api/lebenslaeufe/{id}/vorgaenge/{vorgangId}`, `.SpeichernAsync(int id, LebenslaufEingabe e, ct) : bool` mit `PUT /api/lebenslaeufe/{id}`, `record LebenslaufEingabe(string? Seriennummer = null, bool KlaerungKz = false)`, `DokumentKlasse.Vorgang = 3`, `DokumentDienst.FuerVorgangAnlegenAsync(...)` mit `POST /api/lebenslaeufe/{id}/vorgaenge/{vorgangId}/dokumente`. `AuftragEingabe` erhält am Ende `string? Benutzer = null`, `AuftragPosDto` `int Eingegangen = 0`, `AuftragDetail` `int BeiUns = 0`.

- [ ] **Step 1: Tests schreiben.** `VersandVonHandAsync` und `Verbindung` entfernen, die Tests aus Task 3 setzen stattdessen den Auftrag auf `Versendet`.
  - `Versendet_und_abgerechnet_buchen_den_Versand` (Theory mit beiden Status): zwei Komponenten bei uns, `BeiUns == 2`. Ohne Benutzer „Benutzer“, der Status bleibt. Mit Benutzer haben beide den Vorgang `Versand` mit der Position des Kopfs, `AuftragId` ist leer, `BeiUns == 0`. Erneutes Speichern ohne Statuswechsel bucht nichts.
  - `Stornieren_verlangt_dass_nichts_mehr_bei_uns_ist`: „noch bei uns“, nach dem Versand möglich.
  - `Eingang_nach_Versand_setzt_den_Auftrag_wieder_in_Arbeit`.
  - `Letzter_Vorgang_laesst_sich_zuruecknehmen`: Versand zurücknehmen stellt `AuftragId` wieder her. Der erste Eingang einer bekannten Komponente ergibt danach „letzte Vorgang“, solange weitere folgen. Der einzige Eingang entfernt den Lebenslauf (404). Dokumente des Vorgangs sind danach nicht mehr abrufbar.
  - `Ruecknahme_bei_abgeschlossenem_Auftrag_wird_abgelehnt`: „abgeschlossen“.
  - `Position_mit_Eingang_ist_gesperrt`: Entfernen, andere Leistung und anderer Kunde des Auftrags ergeben jeweils 409 mit „Eingang“. Menge und Preis bleiben änderbar. `Eingegangen` zählt die Eingänge der Position.
  - `Lebenslauf_pflegen_und_Bild_anhaengen`: Seriennummer und Klärung speichern, Bild am Vorgang hochladen, es erscheint in `VorgangDto.Dokumente`. Ein Vorgang eines anderen Lebenslaufs liefert 404.
- [ ] **Step 2: Tests laufen lassen.** Filter `LebenslaufTests`, erwartet: die neuen Tests scheitern.
- [ ] **Step 3: Umsetzen.** `AuftragDienst` erhält `LebenslaufDienst` als Abhängigkeit, nicht umgekehrt. Gebucht wird nur bei einem Wechsel des Status, in der vorhandenen Transaktion von `SpeichernAsync` und mit der Tabellensperre aus Task 2. „Letzter Vorgang“ ist der mit der höchsten Id.
- [ ] **Step 4: Alle Tests laufen lassen.** Erwartet: alles bestanden.

### Task 5: Codes als PDF

**Files:**
- Create: `src/ngBVA.Druck/QrCode.cs`, `src/ngBVA.Druck/CodesInhalt.razor`
- Modify: `src/ngBVA.Druck/ngBVA.Druck.csproj`, `Vorlagen.cs`, `druck.css`, `src/ngBVA.Service/GotenbergClient.cs`, `DruckDienst.cs`, `Endpunkte.cs`, `src/ngBVA.Daten/Dienste/LebenslaufDienst.cs`, `src/ngBVA.Web/Program.cs`
- Test: `tests/ngBVA.Service.Tests/DruckTests.cs`

**Interfaces:**
- Produces: `LebenslaufDienst.KennungenAsync(int? auftragId, int[] ids, ct) : List<string>` nach Nummer sortiert, `DruckDienst.CodesAsync(int? auftragId, int[] ids, ct) : Pdf`, `GET /api/druck/codes?auftragId=` oder `?ids=1&ids=2`, im Web dieselben Parameter unter `/druck/codes`. `QrCode.Svg(string text) : string`. `Vorlagen.OhneRahmenAsync<TInhalt>(string titel, Dictionary<string, object> parameter) : DruckHtml`. `DruckHtml.Kopf` und `.Fuss` werden `string?`, dazu am Ende `decimal RandSeiten = 15`.

- [ ] **Step 1: Test schreiben.** `SeitenAsync` prüft Kopf, Fuß und Ränder der übrigen Dokumente und passt hier nicht, deshalb das PDF direkt öffnen. Die Helfer für Kunde, Leistung und Auftrag im Test anlegen.
  - `Codes_eines_Auftrags_als_Blatt_mit_24_Feldern`: 25 neue Komponenten, ein Auftrag. Zwei Seiten in A4, jede Kennung kommt genau einmal vor (Text ohne Leerraum vergleichen, weil sie umbricht), die erste Seite enthält 24. Mit `ids` eines einzelnen Lebenslaufs eine Seite mit genau dieser Kennung. Ein Auftrag ohne Eingang ergibt 409 „noch keine Codes“.
  - `Ohne_Druckdienst_bleiben_die_Lebenslaeufe_erhalten`: Eingang anlegen, über `OhneDruckdienst` 503, danach über `Http` 200.
- [ ] **Step 2: Test laufen lassen.** `dotnet test tests/ngBVA.Service.Tests --nologo --filter DruckTests`, erwartet: 404 auf `/api/druck/codes`.
- [ ] **Step 3: Umsetzen.** `dotnet add src/ngBVA.Druck package QRCoder`, die aufgelöste Version bleibt fest eingetragen. Fehlerkorrektur M, Ausgabe über `SvgQRCode`. Blatt ohne Seitenränder, 3 Spalten und 8 Zeilen zu 70 × 37 mm, nach je 24 Feldern ein Seitenumbruch. Code 15 × 15 mm ohne Ruhezone, dazu rundum mindestens 2,5 mm frei. Kennung 9 pt, darf umbrechen. `GotenbergClient` sendet Kopf und Fuß nur, wenn sie vorhanden sind.
- [ ] **Step 4: Alle Tests laufen lassen.** Erwartet: alles bestanden. Das Blatt mit `NGBVA_PDF_ORDNER` ablegen und ansehen: kein Feld ragt über den Rand, keine leere Seite am Ende.

### Task 6: Eingang und Versand in der Auftragsansicht

**Files:**
- Create: `src/ngBVA.Web/Components/Dialoge/EingangDialog.razor`
- Modify: `src/ngBVA.Web/Components/PflegeDialog.razor`, `AuftragAnsicht.razor`, `ServiceClient.cs`, `wwwroot/app.css`
- Test: `tests/ngBVA.Web.Tests/LebenslaufTests.cs`

**Interfaces:**
- Consumes: REST aus Task 2 bis 5, `Sitzung.Benutzer`
- Produces: `EingangDialog` mit `AuftragDto Auftrag`, `List<AuftragPosDto> Positionen` (nur Reparatur), `EventCallback<List<int>> Angelegt`, `EventCallback Geschlossen`. `PflegeDialog.Abfangen` (`Func<Task<bool>>?`): liefert es wahr, galt das Enter einem Eingabefeld und es wird nicht gespeichert. `ServiceClient.EingangAsync(int auftragId, EingangEingabe e) : Task<EingangErgebnis>`.

Namen für die Tests: `anzahl-{PosId}`, `nummer-{i}`, `code`, `position-{KomponenteId}`, `garantie-{KomponenteId}`, `benutzer`, Aktionen `eingang`, `codes`, `code-hinzu`, `bekannt-weg`.

- [ ] **Step 1: Tests schreiben.** Eigene Klasse mit demselben Aufbau wie `DialogTests` (`BunitContext`, `IClassFixture<ServiceFixture>`).
  - `Eingang_schlaegt_fehlende_Mengen_und_Nummern_vor`: Positionen mit Menge 4 (davon 1 eingegangen), 1,5 und 1 (davon 2 eingegangen) ergeben 3, 1 und 0. Vier aufeinanderfolgende Nummern. Anzahl der ersten auf 5: sechs Nummern und der Hinweis „mehr als bestellt“, Speichern bleibt möglich.
  - `Geaenderte_Nummer_wird_uebernommen_die_uebrigen_vergibt_der_Service`: eine Nummer von Hand ändern, zwischendurch über `_client` einen anderen Eingang anlegen, speichern. Die geänderte ist unverändert vergeben, kein Fehler.
  - `Scan_mit_Enter_fuegt_hinzu_ohne_zu_speichern`: Code eingeben, `form` absenden. Der Dialog bleibt offen, die Komponente steht mit letztem Versand in der Liste, das Feld ist leer. Derselbe Code noch einmal: weiter genau eine Zeile. Unbekannter Code: Meldung im Dialog.
  - `Auftrag_zeigt_Eingegangen_und_bietet_die_Codes_an`: nach dem Anlegen zeigt die Spalte „Eingegangen“ 2, der Link in der Meldung enthält `druck/codes?ids=`, „Codes drucken“ enthält `druck/codes?auftragId=`. Ein Auftrag nur mit Produkten hat keinen Knopf `eingang`.
  - `Versenden_fragt_bei_Komponenten_nach`: „Als versendet markieren“ zeigt „2 Komponenten“, Abbrechen lässt den Status, Bestätigen mit Benutzer bucht ihn. Ohne Komponenten keine Rückfrage.
- [ ] **Step 2: Tests laufen lassen.** `dotnet test tests/ngBVA.Web.Tests --nologo --filter LebenslaufTests`, erwartet: Übersetzungsfehler, `EingangDialog` fehlt.
- [ ] **Step 3: Umsetzen.** Vorschlag je Position: `Math.Max(0, (int)Math.Floor(Menge) - Eingegangen)`. Ein unveränderter Vorschlag wird ohne Nummer gesendet. Beim Ändern einer Anzahl bleiben von Hand geänderte Nummern stehen. Das Feld `code` bindet mit `oninput`. Nach dem Anlegen öffnet `window.open` das PDF, der Link steht zusätzlich in der Meldung. Der Benutzer wird wie beim Buchen in `Sitzung` gemerkt. Die Rückfrage zum Versand gilt auch beim Status über das Auswahlfeld.
- [ ] **Step 4: Alle Tests laufen lassen.** Erwartet: alles bestanden, auch `Auftrag_vom_Anlegen_bis_zum_Abschluss`.

### Task 7: Seite Lebenslauf und Abschnitt Reparatur

**Files:**
- Create: `src/ngBVA.Web/Components/Seiten/Lebenslaeufe.razor`, `src/ngBVA.Web/Components/LebenslaufAnsicht.razor`
- Modify: `Layout/Register.razor`, `StammListe.razor`, `Seiten/Auftraege.razor` (alle in `src/ngBVA.Web/Components`), `wwwroot/app.css`
- Rename: `AuftragDokumente.razor` zu `DokumentListe.razor`, statt `AuftragId` mit Parameter `string Ziel`, z.B. `api/auftraege/5/dokumente`
- Test: `tests/ngBVA.Web.Tests/LebenslaufTests.cs`, `DialogTests.cs`

**Interfaces:**
- Consumes: `LebenslaufDto`, `LebenslaufDetail`, `LebenslaufEingabe`, `VorgangEingabe`
- Produces: Seite `/lebenslaeufe`, Registergruppe `new("reparatur", "Reparatur", …, [new("lebenslaeufe", "Lebenslauf")])` zwischen Auftrag und Stammdaten. `StammListe.NeuText` wird optional, ohne ihn fehlt der Knopf. `/auftraege?auftrag={Id}` wählt diesen Auftrag aus.

- [ ] **Step 1: Tests schreiben.**
  - `Lebenslaeufe_zeigen_zuerst_was_bei_uns_ist`: eine Komponente bei uns, eine versendet. Zuerst nur die erste, bei „Alle“ beide. Die Kennung in der Suche lässt genau eine Zeile übrig. Kein Knopf `neu`.
  - `Lebenslauf_zeigt_Vorgaenge_und_laesst_sich_pflegen`: Kopf mit Kennung, „n.D.“ und Link `auftraege?auftrag={Id}`, Vorgänge mit dem neuesten zuerst. Seriennummer, Klärung, Fehlerbeschreibung und Garantie speichern und über `_client` prüfen. Der Link „Code drucken“ enthält `druck/codes?ids={Id}`.
  - `Fehlerfassung_zuruecknehmen`: Der Knopf steht nur am letzten Vorgang und nur bei Eingang und Versand. Nach der Rückfrage ist die Zeile aus der Liste verschwunden.
  - `Link_oeffnet_den_Auftrag_auch_ausserhalb_des_Filters`: ein abgeschlossener Auftrag wird über die Adresse gewählt und angezeigt.
  - In `DialogTests` müssen `Navigation_fuehrt_zu_allen_Seiten` und die Registertests mit der neuen Seite bestehen.
- [ ] **Step 2: Tests laufen lassen.** Filter `LebenslaufTests|Navigation|Register`, erwartet: Übersetzungsfehler.
- [ ] **Step 3: Umsetzen.** Filter „Bei uns (n)“ und „Alle“ als `es-segmented` wie bei den Aufträgen. Suche über Nummer, Kennung, Kunde, Leistung, Auftragsnummer und Seriennummer. „n.D.“ steht fest in der Ansicht, mit Kommentar, dass der Status mit den Prüfungen kommt. Start mit dem neuesten Vorgang oben, dafür erhält `StammListe` den Parameter `bool StartAbsteigend`.
- [ ] **Step 4: Alle Tests laufen lassen.** Erwartet: alles bestanden.

### Task 8: Durchlauf im Browser

**Files:** nur Korrekturen, die sich aus dem Durchlauf ergeben

- [ ] **Step 1: Sichern.** Die Migrationen laufen beim Start auf der vorhandenen Datenbank. Vorher `docker compose exec -T db pg_dump -U ngbva ngbva > <Scratchpad>/vor-lebenslauf.sql`, die Datei darf nicht leer sein.
- [ ] **Step 2: Starten.** `docker compose up -d --build`, danach antwortet `http://localhost:8086/health` mit 200.
- [ ] **Step 3: Durchspielen** mit einem Test-Kunden: Auftrag mit zwei Positionen, Eingang mit einer Nummer von Hand, PDF, Lebenslauf mit Bild, versenden, dieselbe Komponente mit Garantie „ja“ in einem neuen Auftrag erfassen, Eingang zurücknehmen. Bei 1280 und 390 Pixel Breite ansehen, die Browser-Konsole bleibt ohne Fehler.
- [ ] **Step 4: Code lesen.** Der Benutzer druckt das Blatt und liest einen Code mit Telefon oder Scanner. Erwartet: genau die Kennung. Das kann nur er prüfen und wird als offen gemeldet, bis es bestätigt ist.
- [ ] **Step 5: Abschluss.** Alle Tests noch einmal. Testdaten, die in der Entwicklungsdatenbank bleiben, nennen. Keine Commits.
