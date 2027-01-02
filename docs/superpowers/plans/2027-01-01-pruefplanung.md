# Prüfplanung: Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Unter Stammdaten → Prüfplanung lässt sich je Reparatur-Leistung festlegen, welche Prüfschritte mit welchen Grenzen und Dokumenten gelten.

**Architecture:** Ein neuer `PruefplanDienst` besitzt `lblPruefplan` und `lblPruefschritt` und wird immer über die Leistung angesprochen. Der Plan entsteht beim ersten Schreiben. Der Dienst setzt bei jeder Änderung auch Datum und Benutzer, `DokumentDienst` nutzt ihn dafür bei Dokumenten an Plan und Schritt. Die Seite besteht wie die übrigen aus `StammListe` und einer Ansicht darunter.

**Tech Stack:** .NET 10, EF Core mit PostgreSQL 18, Minimal API, Blazor Server, xunit, bunit, Testcontainers. Keine neuen Pakete.

**Spec:** `docs/superpowers/specs/2027-01-01-pruefplanung-design.md`, Datenmodell in `__Doc/Anforderung.md`, Abschnitt Rückverfolgbarkeit

## Global Constraints

- **Keine Commits.** Git macht der Benutzer selbst. Der Arbeitsbaum enthält nicht committete Arbeit, sie darf nicht verworfen werden.
- Bezeichner, Kommentare und Meldungen auf Deutsch, Stil wie in den Nachbardateien (Tupel-Zuweisungen, kurze `<summary>`).
- Fachliche Fehler als `RegelverletzungException` (409 mit `detail`). Nicht vorhandene Datensätze liefern 404.
- Ein Prüfplan gehört zu genau einer Leistung der Leistungsart Reparatur.
- messend: mindestens eine Grenze, Einheit Pflicht, untere ≤ obere. attributiv: weder Grenzen noch Einheit.
- Benutzer ist bei jeder Änderung Pflicht, auch an Dokumenten von Plan und Schritt.
- Prüfschritte werden deaktiviert, nie gelöscht.
- Die Migration ergänzt nur. Zeitpunkte in UTC.
- `dotnet ef` nur mit `--project src/ngBVA.Daten`.
- Vor dem Ausrollen die Entwicklungsdatenbank sichern. Eigene Prüfungen im Browser nur an Testleistungen („ZZ Test …“).

**Alle Tests** (Git Bash), Ausgangsstand am 01.01.2027: 65 + 64 + 90 bestanden.

```bash
dotnet build ngBVA.slnx -v q --nologo && for p in Daten Service Web; do dotnet test tests/ngBVA.$p.Tests --no-build --nologo & done; wait
```

## Review Focus

1. **Zwei Personen speichern gleichzeitig den ersten Stand einer Leistung:** Es entsteht ein Plan, beide Prüfschritte sind vorhanden, niemand sieht einen Fehler (Task 2).
2. **Grenze mit Komma, mit Punkt oder als Text eingegeben:** „23,5“ und „23.5“ sind gleich, „abc“ ergibt eine Meldung und nicht stillschweigend keine Grenze (Task 5).
3. **Ein angefangener Prüfschritt und ein Klick auf einen anderen Schritt, eine andere Leistung oder das Menü:** Es wird nachgefragt, nichts geht still verloren (Task 5).
4. **Dokument anhängen oder entfernen, ohne einen Benutzer eingegeben zu haben:** Die Meldung sagt, was fehlt. Es bleibt weder eine Datei noch eine halbe Änderung zurück (Task 3).
5. **Der Einheiten-Katalog eines Prüfschritts wurde deaktiviert:** Der Schritt zeigt seine Einheit weiter an und lässt sich speichern, ohne dass die Einheit verschwindet (Task 5).

## Festlegungen dieses Plans

- Verschieben tauscht mit dem nächsten aktiven Schritt. Am Rand passiert nichts, die Knöpfe sind dort gesperrt.
- Ein wieder aktivierter Schritt kommt ans Ende.
- Grenzen und Einheit bei einem attributiven Schritt lehnt der Service ab. Die Oberfläche leert sie beim Wechsel der Art.
- Änderungen am selben Plan laufen nacheinander (Sperre auf die Planzeile), damit Reihenfolgen eindeutig bleiben.
- Ungespeicherte Kopfdaten bleiben beim Wechsel des Prüfschritts stehen, deshalb wird dort nur nach einem begonnenen Schritt gefragt.
- Der MCP-Zugang bleibt unverändert.

## Dateien

| Datei | Aufgabe |
|---|---|
| `src/ngBVA.Vertraege/Pruefplaene.cs` (neu) | `Pruefart`, Ein- und Ausgaben |
| `src/ngBVA.Daten/Entitaeten/Pruefplaene.cs` (neu) | `LblPruefplan`, `LblPruefschritt` |
| `src/ngBVA.Daten/Dienste/PruefplanDienst.cs` (neu) | alle Zugriffe auf Prüfpläne |
| `src/ngBVA.Web/Components/Seiten/Pruefplanung.razor` (neu) | Seite mit Liste |
| `src/ngBVA.Web/Components/PruefplanAnsicht.razor` (neu) | Kopf, Liste der Schritte, Dokumente |
| `src/ngBVA.Web/Components/PruefschrittFormular.razor` (neu) | Felder eines Schritts |
| `tests/ngBVA.Service.Tests/PruefplanTests.cs`, `tests/ngBVA.Web.Tests/PruefplanTests.cs` (neu) | Tests |

---

### Task 1: Prüfplan mit Kopf

**Files:**
- Create: `src/ngBVA.Vertraege/Pruefplaene.cs`, `src/ngBVA.Daten/Entitaeten/Pruefplaene.cs`, `src/ngBVA.Daten/Dienste/PruefplanDienst.cs`, Migration `Pruefplan`
- Modify: `src/ngBVA.Daten/BvaDbContext.cs`, `src/ngBVA.Daten/Dienste/LeistungDienst.cs`, `src/ngBVA.Service/Endpunkte.cs`, `src/ngBVA.Service/Program.cs`
- Test: `tests/ngBVA.Service.Tests/PruefplanTests.cs`

**Interfaces:**
- Produces (Verträge):

```csharp
/// <summary>Die Werte stehen in der Datenbank.</summary>
public enum Pruefart { Attributiv = 1, Messend = 2 }   // JsonStringEnumConverter wie bei Vorgangsart

public static class PruefplanRegeln { public static string Text(Pruefart art); }   // "attributiv", "messend"

public record PruefplanEingabe(bool EingangspruefungKz, string Benutzer);
/// <summary>Eine Zeile je Reparatur-Leistung. Ohne GeaendertAm gibt es noch keinen Prüfplan. Schritte zählt die aktiven.</summary>
public record PruefplanDto(int LeistungId, string Leistung, bool AktivKz, int Schritte, bool EingangspruefungKz, DateTime? GeaendertAm, string? GeaendertVon);
public record PruefschrittDto(int Id, string Bezeichnung, Pruefart Art, string? Vorgabe, decimal? UntereGrenze, decimal? ObereGrenze,
    int? EinheitId, string? Einheit, bool AktivKz, List<DokumentZeile> Dokumente);
/// <summary>Aktive Schritte in ihrer Reihenfolge, danach die inaktiven. Ohne Prüfplan sind beide Listen leer.</summary>
public record PruefplanDetail(List<PruefschrittDto> Schritte, List<DokumentZeile> Dokumente);
```

- Produces (Dienst): `PruefplanDienst(BvaDbContext db)` mit `Task<List<PruefplanDto>> AlleAsync(bool auchInaktive, CancellationToken)`, `Task<PruefplanDetail?> DetailAsync(int leistungId, CancellationToken)`, `Task<bool> KopfSpeichernAsync(int leistungId, PruefplanEingabe e, CancellationToken)`, privat `Task<LblPruefplan?> PlanAsync(int leistungId, string benutzer, CancellationToken)`.
- Produces (REST): `GET /api/pruefplaene?auchInaktive=`, `GET /api/pruefplaene/{leistungId}`, `PUT /api/pruefplaene/{leistungId}`.
- Produces (Daten): `BvaDbContext.Pruefplaene`, `BvaDbContext.Pruefschritte`. `LblPruefplan`: `Id, LeistungId, Leistung, EingangspruefungKz, GeaendertAm, GeaendertVon, Schritte`. `LblPruefschritt : IStammdatum`: `Id, PruefplanId, Pruefplan, Reihenfolge, Bezeichnung, Art, Vorgabe, UntereGrenze, ObereGrenze, EinheitId, Einheit, AktivKz`.

- [ ] **Step 1: Tests schreiben.** Hilfsmethoden `Name`, `NeuAsync`, `AbgelehntAsync` wie in `LebenslaufTests`, dazu `LeistungAsync(int kategorie = 1)`, `ZeileAsync(int leistung, bool auchInaktive = false)` (`PruefplanDto?`) und `DetailAsync(int leistung)`.

```csharp
[Fact]
public async Task Pruefplan_entsteht_beim_ersten_Speichern()
{
    var leistung = await LeistungAsync();
    var leer = (await ZeileAsync(leistung))!;
    Assert.Equal((0, false), (leer.Schritte, leer.EingangspruefungKz));
    Assert.Null(leer.GeaendertAm);
    Assert.Empty((await DetailAsync(leistung)).Schritte);

    var vorher = DateTime.UtcNow.AddSeconds(-5);
    Assert.Equal(HttpStatusCode.NoContent, (await KopfAsync(leistung, new(true, " td "))).StatusCode);
    var zeile = (await ZeileAsync(leistung))!;
    Assert.Equal((true, "td"), (zeile.EingangspruefungKz, zeile.GeaendertVon));
    Assert.InRange(zeile.GeaendertAm!.Value, vorher, DateTime.UtcNow.AddSeconds(5));
    await AbgelehntAsync(await KopfAsync(leistung, new(false, " ")), "Benutzer");
    Assert.True((await ZeileAsync(leistung))!.EingangspruefungKz);
}

[Theory]
[InlineData(2)]
[InlineData(3)]
public async Task Nur_Reparaturen_haben_einen_Pruefplan(int kategorie)
{
    var leistung = await LeistungAsync(kategorie);
    Assert.Null(await ZeileAsync(leistung));
    Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync($"{Pfad}/{leistung}")).StatusCode);
    Assert.Equal(HttpStatusCode.NotFound, (await KopfAsync(leistung, new(true, "td"))).StatusCode);
}

[Fact]
public async Task Leistung_mit_Pruefplan_bleibt_eine_Reparatur()
{
    var (mit, ohne) = (await LeistungAsync(), await LeistungAsync());
    await KopfAsync(mit, new(true, "td"));
    Task<HttpResponseMessage> AendernAsync(int id, int kategorie, bool aktiv = true) =>
        _http.PutAsJsonAsync($"/api/leistungen/{id}", new LeistungEingabe(Name("L"), kategorie, 10, AktivKz: aktiv));
    await AbgelehntAsync(await AendernAsync(mit, 2), "Prüfplan");
    Assert.Equal(HttpStatusCode.NoContent, (await AendernAsync(ohne, 2)).StatusCode);
    // Deaktiviert ist sie nur noch mit auchInaktive zu sehen, der Prüfplan bleibt.
    Assert.Equal(HttpStatusCode.NoContent, (await AendernAsync(mit, 1, aktiv: false)).StatusCode);
    Assert.Null(await ZeileAsync(mit));
    Assert.True((await ZeileAsync(mit, auchInaktive: true))!.EingangspruefungKz);
}
```

- [ ] **Step 2: Rot sehen.** `dotnet test tests/ngBVA.Service.Tests --nologo --filter PruefplanTests`. Erwartet: zuerst Übersetzungsfehler, nach dem Anlegen von Verträgen und Gerüst 404 statt der erwarteten Antworten.
- [ ] **Step 3: Entitäten und Migration.** Eindeutiger Index auf `LeistungId`, Index `(PruefplanId, Reihenfolge)` nicht eindeutig. Check-Constraint auf `lblPruefschritt`:

```sql
CK_lblPruefschritt_Art:
("Art" = 1 AND num_nonnulls("UntereGrenze", "ObereGrenze", "EinheitId") = 0)
OR ("Art" = 2 AND "EinheitId" IS NOT NULL AND num_nonnulls("UntereGrenze", "ObereGrenze") > 0 AND ("UntereGrenze" <= "ObereGrenze") IS NOT FALSE)
```

  `dotnet ef migrations add Pruefplan --project src/ngBVA.Daten`. Erwartet: `Up` enthält nur zwei `CreateTable` und Indizes.
- [ ] **Step 4: Dienst.** `PlanAsync` läuft innerhalb einer Transaktion des Aufrufers: Benutzer mit `Pflichtfeld.Pruefen(…, "Benutzer")` prüfen, Leistung suchen (null, wenn nicht vorhanden oder keine Reparatur, Art über `LeistungDienst.Art`), dann

```sql
INSERT INTO "lblPruefplan" ("LeistungId", "EingangspruefungKz", "GeaendertAm", "GeaendertVon") VALUES (…, false, now(), …) ON CONFLICT ("LeistungId") DO NOTHING
SELECT * FROM "lblPruefplan" WHERE "LeistungId" = … FOR UPDATE
```

  und `GeaendertAm`, `GeaendertVon` setzen. `AlleAsync` sortiert nach Leistung wie `LeistungenAsync`.
- [ ] **Step 5: Leistung sperren.** In `LeistungSpeichernAsync`: Hat die Leistung einen Plan und ist die neue Art nicht Reparatur, `RegelverletzungException("Die Leistung hat einen Prüfplan und muss deshalb eine Reparatur bleiben.")`.
- [ ] **Step 6: Endpunkte und Registrierung**, Gruppe `/pruefplaene`, Tag „Prüfpläne“.
- [ ] **Step 7: Grün sehen.** Filter wie in Step 2, erwartet: alle bestanden. Danach alle Tests.

### Task 2: Prüfschritte

**Files:**
- Modify: `Pruefplaene.cs` (Verträge), `PruefplanDienst.cs`, `Endpunkte.cs`
- Test: `tests/ngBVA.Service.Tests/PruefplanTests.cs`

**Interfaces:**
- Consumes: `PlanAsync`, `LblPruefschritt` aus Task 1.
- Produces (Verträge):

```csharp
public record PruefschrittEingabe(string Bezeichnung, Pruefart Art, string Benutzer, string? Vorgabe = null,
    decimal? UntereGrenze = null, decimal? ObereGrenze = null, int? EinheitId = null, bool? AktivKz = null);
public record VerschiebenEingabe(bool NachOben, string Benutzer);
/// <summary>Einheit eines aktiven Katalogs zur Auswahl.</summary>
public record EinheitAuswahl(int Id, string Bezeichnung, string Katalog);
```

- Produces (Dienst): `Task<int?> SchrittSpeichernAsync(int leistungId, int? schrittId, PruefschrittEingabe e, CancellationToken)`, `Task<bool> VerschiebenAsync(int leistungId, int schrittId, VerschiebenEingabe e, CancellationToken)`.
- Produces (REST): `POST /api/pruefplaene/{leistungId}/schritte`, `PUT …/schritte/{schrittId}`, `PUT …/schritte/{schrittId}/position`, `GET /api/einheitkataloge/einheiten` (sortiert nach Katalog, dann Faktor).

- [ ] **Step 1: Tests schreiben.** Helfer `SchrittAsync(int leistung, PruefschrittEingabe e)` liefert die Id, `SendenAsync` die Antwort. `EinheitAsync()` legt Katalog und Einheit „V“ an und liefert beide Ids.

```csharp
[Fact]
public async Task Schritte_werden_geprueft()
{
    var (leistung, (_, volt)) = (await LeistungAsync(), await EinheitAsync());
    PruefschrittEingabe Messend(decimal? von, decimal? bis, int? einheit) => new("Spannung", Pruefart.Messend, "td", null, von, bis, einheit);
    foreach (var (eingabe, meldung) in new[]
    {
        (Messend(null, null, volt), "Grenze"), (Messend(1, 2, null), "Einheit"), (Messend(2, 1, volt), "nicht größer"),
        (new("Sicht", Pruefart.Attributiv, "td", UntereGrenze: 1), "messenden"), (new("Sicht", Pruefart.Attributiv, "td", EinheitId: volt), "messenden"),
        (new(" ", Pruefart.Attributiv, "td"), "Bezeichnung"), (new("Sicht", Pruefart.Attributiv, ""), "Benutzer"), (new("Sicht", (Pruefart)9, "td"), "Art"),
    })
        await AbgelehntAsync(await SendenAsync(leistung, eingabe), meldung);
    // Ein abgelehnter Schritt legt auch keinen Plan an.
    Assert.Null((await ZeileAsync(leistung))!.GeaendertAm);

    foreach (var gueltig in new[] { Messend(23.5m, null, volt), Messend(null, -5, volt), Messend(5, 5, volt) })
        await SchrittAsync(leistung, gueltig);
    var schritte = (await DetailAsync(leistung)).Schritte;
    Assert.Equal([(23.5m, null), (null, -5m), (5m, 5m)], schritte.Select(s => (s.UntereGrenze, s.ObereGrenze)));
    Assert.All(schritte, s => Assert.Equal("V", s.Einheit));
    Assert.Equal(3, (await ZeileAsync(leistung))!.Schritte);
}

[Fact]
public async Task Schritte_lassen_sich_aendern_verschieben_und_deaktivieren()
{
    var (leistung, (_, volt)) = (await LeistungAsync(), await EinheitAsync());
    var ids = new List<int>();
    foreach (var name in new[] { "A", "B", "C" })
        ids.Add(await SchrittAsync(leistung, new(name, Pruefart.Messend, "td", "Klemme 1", 1, 2, volt)));
    async Task<string> FolgeAsync() => string.Concat((await DetailAsync(leistung)).Schritte.Select(s => s.AktivKz ? s.Bezeichnung : s.Bezeichnung.ToLowerInvariant()));
    Task<HttpResponseMessage> SchiebenAsync(int id, bool hoch) => _http.PutAsJsonAsync($"{Pfad}/{leistung}/schritte/{id}/position", new VerschiebenEingabe(hoch, "schieber"));
    Task<HttpResponseMessage> AktivAsync(int id, string name, bool aktiv) =>
        _http.PutAsJsonAsync($"{Pfad}/{leistung}/schritte/{id}", new PruefschrittEingabe(name, Pruefart.Attributiv, "td", AktivKz: aktiv));

    Assert.Equal(HttpStatusCode.NoContent, (await SchiebenAsync(ids[2], true)).StatusCode);
    Assert.Equal("ACB", await FolgeAsync());
    Assert.Equal("schieber", (await ZeileAsync(leistung))!.GeaendertVon);
    Assert.Equal(HttpStatusCode.NoContent, (await SchiebenAsync(ids[0], true)).StatusCode);
    Assert.Equal("ACB", await FolgeAsync());

    // Inaktive stehen am Ende und werden beim Verschieben übersprungen.
    Assert.Equal(HttpStatusCode.NoContent, (await AktivAsync(ids[2], "C", false)).StatusCode);
    Assert.Equal("ABc", await FolgeAsync());
    await SchiebenAsync(ids[1], true);
    Assert.Equal("BAc", await FolgeAsync());
    await AktivAsync(ids[2], "C", true);
    Assert.Equal("BAC", await FolgeAsync());
    Assert.Null((await DetailAsync(leistung)).Schritte[2].EinheitId);

    Assert.Equal(HttpStatusCode.NotFound, (await SchiebenAsync(0, true)).StatusCode);
    var andere = await LeistungAsync();
    Assert.Equal(HttpStatusCode.NotFound, (await _http.PutAsJsonAsync($"{Pfad}/{andere}/schritte/{ids[0]}", new PruefschrittEingabe("A", Pruefart.Attributiv, "td"))).StatusCode);
    Assert.Null((await ZeileAsync(andere))!.GeaendertAm);
}

[Fact]
public async Task Gleichzeitiges_erstes_Speichern_ergibt_einen_Plan()
{
    var leistung = await LeistungAsync();
    await Task.WhenAll(Enumerable.Range(1, 8).Select(i => SchrittAsync(leistung, new($"S{i}", Pruefart.Attributiv, "td"))));
    Assert.Equal(8, (await DetailAsync(leistung)).Schritte.Select(s => s.Bezeichnung).Distinct().Count());
}

[Fact]
public async Task Verwendete_Einheit_kann_nicht_geloescht_werden()
{
    var (leistung, (katalog, volt)) = (await LeistungAsync(), await EinheitAsync());
    await SchrittAsync(leistung, new("Spannung", Pruefart.Messend, "td", null, 1, null, volt));
    await AbgelehntAsync(await _http.DeleteAsync($"/api/einheitkataloge/{katalog}/einheiten/{volt}"), "Prüfschritt");
}
```

- [ ] **Step 2: Rot sehen**, Filter `PruefplanTests`. Erwartet: die vier neuen Tests scheitern, Task 1 bleibt grün.
- [ ] **Step 3: Umsetzen.** Prüfungen vor dem Anlegen des Plans, alles in einer Transaktion. Meldungen: „Bitte mindestens eine Grenze eingeben.“, „Bitte eine Einheit wählen.“, „Die untere Grenze darf nicht größer als die obere sein.“, „Grenzen und Einheit gibt es nur bei messenden Prüfschritten.“, „Bitte die Art des Prüfschritts wählen.“ Leere Vorgabe wird `null`. Neue und wieder aktivierte Schritte erhalten die höchste Reihenfolge plus 1. Nicht vorhandener Schritt: Transaktion verwerfen, damit kein Plan entsteht. Löschen einer Einheit wie bei `TeilMerkmale` prüfen: „Die Einheit wird in einem Prüfschritt verwendet und kann nicht gelöscht werden.“
- [ ] **Step 4: Grün sehen**, danach alle Tests.

### Task 3: Dokumente und letzte Änderung

**Files:**
- Modify: `src/ngBVA.Daten/Entitaeten/Dokumente.cs`, `src/ngBVA.Daten/Dienste/DokumentDienst.cs`, `PruefplanDienst.cs`, `Endpunkte.cs`
- Test: `tests/ngBVA.Service.Tests/PruefplanTests.cs`

**Interfaces:**
- Produces: `DokumentKlasse.Pruefschritt = 4`, `DokumentKlasse.Pruefplan = 6`. `DokumentDienst.FuerPruefplanAnlegenAsync(int leistungId, int? schrittId, string name, DokumentArt art, Stream daten, string? benutzer, CancellationToken)` → `int?`, null ohne Plan oder Schritt. `UmbenennenAsync(int id, string name, string? benutzer = null, …)` und `DeaktivierenAsync(int id, string? benutzer = null, …)`.
- Produces (REST): `POST /api/pruefplaene/{leistungId}/dokumente`, `POST …/schritte/{schrittId}/dokumente`, `PUT` und `DELETE /api/dokumente/{id}` mit optionalem `?benutzer=`.

- [ ] **Step 1: Tests schreiben.**

```csharp
[Fact]
public async Task Dokumente_an_Plan_und_Schritt_zaehlen_als_Aenderung()
{
    var leistung = await LeistungAsync();
    Task<HttpResponseMessage> AnhaengenAsync(string ziel, string? benutzer) =>
        _http.PostAsync($"{Pfad}/{leistung}{ziel}/dokumente?art=Pdf&name=Anweisung{(benutzer is null ? null : $"&benutzer={benutzer}")}", new ByteArrayContent([.. "%PDF-1.7"u8]));
    async Task<string?> VonAsync() => (await ZeileAsync(leistung))!.GeaendertVon;

    // Ohne Prüfplan gibt es noch kein Ziel.
    Assert.Equal(HttpStatusCode.NotFound, (await AnhaengenAsync("", "a")).StatusCode);
    var schritt = await SchrittAsync(leistung, new("Sicht", Pruefart.Attributiv, "td"));
    await AbgelehntAsync(await AnhaengenAsync("", null), "Benutzer");
    Assert.Empty((await DetailAsync(leistung)).Dokumente);

    Assert.Equal(HttpStatusCode.Created, (await AnhaengenAsync("", "a")).StatusCode);
    Assert.Equal("a", await VonAsync());
    Assert.Equal(HttpStatusCode.Created, (await AnhaengenAsync($"/schritte/{schritt}", "b")).StatusCode);
    Assert.Equal("b", await VonAsync());
    var detail = await DetailAsync(leistung);
    var (amPlan, amSchritt) = (Assert.Single(detail.Dokumente).Id, Assert.Single(Assert.Single(detail.Schritte).Dokumente).Id);

    await AbgelehntAsync(await _http.PutAsJsonAsync($"/api/dokumente/{amPlan}", new DokumentAenderung("Neu")), "Benutzer");
    Assert.Equal("Anweisung", (await DetailAsync(leistung)).Dokumente[0].Name);
    Assert.Equal(HttpStatusCode.NoContent, (await _http.PutAsJsonAsync($"/api/dokumente/{amPlan}?benutzer=c", new DokumentAenderung("Neu"))).StatusCode);
    Assert.Equal("c", await VonAsync());
    await AbgelehntAsync(await _http.DeleteAsync($"/api/dokumente/{amSchritt}"), "Benutzer");
    Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync($"/api/dokumente/{amSchritt}?benutzer=d")).StatusCode);
    Assert.Equal("d", await VonAsync());
    Assert.Empty((await DetailAsync(leistung)).Schritte[0].Dokumente);
}
```

- [ ] **Step 2: Rot sehen.** Erwartet: 404 beim ersten erfolgreichen Anhängen.
- [ ] **Step 3: Umsetzen.** Beim Umbenennen und Entfernen zuerst über `dokDok2Tab` feststellen, ob das Dokument an Plan oder Schritt hängt. Dann ist der Benutzer Pflicht, und Dokument und Plan werden in einer Transaktion geändert. Bei allen anderen Klassen bleibt das Verhalten unverändert. Beim Anhängen den Benutzer prüfen, bevor die Datei geschrieben wird.
- [ ] **Step 4: Grün sehen**, danach alle Tests. Die vorhandenen Dokumenttests ohne `benutzer` müssen unverändert bestehen.

### Task 4: Seite mit Liste und Kopf

**Files:**
- Create: `src/ngBVA.Web/Components/Seiten/Pruefplanung.razor`, `src/ngBVA.Web/Components/PruefplanAnsicht.razor`
- Modify: `src/ngBVA.Web/Components/Layout/Register.razor` (nach „Leistungs-Kategorien“), `src/ngBVA.Web/wwwroot/app.css` (`.app-pruefplan` in die vorhandenen Selektoren für die stehende Titelzeile)
- Test: `tests/ngBVA.Web.Tests/PruefplanTests.cs`, `DialogTests.cs` (Zahl der Stammdaten-Links 9 → 10)

**Interfaces:**
- Consumes: REST aus Task 1, `StammListe`, `SpeichernKnopf`, `Aenderung`, `Sitzung`.
- Produces: Seite `/stammdaten/pruefplanung`. `PruefplanAnsicht` mit Parametern `PruefplanDto Satz`, `EventCallback Geaendert`. Selektoren: `[name=eingangspruefung]`, `[name=benutzer]`, `[data-bereich=kopf]`.

- [ ] **Step 1: Tests schreiben.** Aufbau und Fixture wie `LebenslaufTests`, Helfer `SeiteAsync(string leistung)` rendert die Seite, wählt die Zeile und wartet auf `[data-bereich=schritte]`.

```csharp
[Fact]
public async Task Liste_zeigt_auch_Leistungen_ohne_Pruefplan()
{
    var (mit, ohne) = (Name("Mit"), Name("Ohne"));
    await _client.AendernAsync($"api/pruefplaene/{await LeistungAsync(mit)}", new PruefplanEingabe(true, "td"));
    await LeistungAsync(ohne);
    var cut = Render<Pruefplanung>();
    cut.WaitForElement(".app-teile tbody tr");
    string[] Zellen(string name) => [.. cut.FindAll(".app-teile tbody tr").Single(z => z.TextContent.Contains(name)).Children.Take(4).Select(c => c.TextContent.Trim())];
    Assert.Equal([mit, "0", "ja"], Zellen(mit)[..3]);
    Assert.EndsWith(", td", Zellen(mit)[3]);
    Assert.Equal([ohne, "–", "", ""], Zellen(ohne));
    Assert.Empty(cut.FindAll("[data-aktion=neu]"));
}

[Fact]
public async Task Kopf_wird_mit_Benutzer_gespeichert()
{
    var name = Name("L");
    var id = await LeistungAsync(name);
    var cut = await SeiteAsync(name);
    bool Gesperrt() => cut.Find("[data-aktion=speichern]").HasAttribute("disabled");
    // Nur der Name ist keine Änderung am Prüfplan.
    await cut.Find("[name=benutzer]").ChangeAsync("td");
    Assert.True(Gesperrt());
    await cut.Find("[name=eingangspruefung]").ChangeAsync(true);
    Assert.False(Gesperrt());
    await cut.Find("[data-bereich=kopf]").SubmitAsync();
    cut.WaitForAssertion(() => Assert.Contains(", td", cut.Find(".app-pruefplan > .app-detail-kopf").TextContent));
    Assert.True(Gesperrt());
    Assert.Equal("td", Services.GetRequiredService<Sitzung>().Benutzer);
    Assert.True((await _client.HolenAsync<List<PruefplanDto>>("api/pruefplaene")).Single(p => p.LeistungId == id).EingangspruefungKz);
}
```

- [ ] **Step 2: Rot sehen.** `dotnet test tests/ngBVA.Web.Tests --nologo --filter "PruefplanTests|Navigation_fuehrt"`.
- [ ] **Step 3: Umsetzen.** Spalten: Leistung (erste), Prüfschritte (Zahl, „–“ ohne Plan), Eingangsprüfung („ja“ oder leer), Geändert (`{Tag}, {Benutzer}`, sortiert nach Zeitpunkt). `SpaltenSpeicher="pruefplanung"`, ohne `NeuText`. Titel der Ansicht ist die Leistung, daneben „geändert {Zeitpunkt}, {Benutzer}“ oder „noch kein Prüfplan“. Das Benutzerfeld steht im Formular mit `required`, schreibt beim Verlassen in `Sitzung.Benutzer` und gehört nicht zu `Stand`. Die Ereignisse für `_aenderung.Getippt` liegen deshalb nicht am Benutzerfeld.
- [ ] **Step 4: Grün sehen**, danach alle Tests.

### Task 5: Prüfschritte in der Oberfläche

**Files:**
- Create: `src/ngBVA.Web/Components/PruefschrittFormular.razor`
- Modify: `PruefplanAnsicht.razor`, `SpeichernKnopf.razor`, `UngespeichertSchutz.razor`, `app.css`
- Test: `tests/ngBVA.Web.Tests/PruefplanTests.cs`

**Interfaces:**
- Consumes: REST aus Task 2, `ZahlEingabe.Lesen` und `Anzeigen`, `UngespeichertSchutz.FragenAsync(Func<Task>)`.
- Produces: `SpeichernKnopf` erhält `[Parameter] bool AuchOffen` (meldet dem Schutz eine weitere ungespeicherte Eingabe, schaltet den Knopf nicht frei). `UngespeichertSchutz.FragenAsync(Func<Task> aktion, bool? offen = null)`: mit `offen` zählt dieser Wert statt des gesamten Zustands.
- Produces: `PruefschrittFormular` mit Parametern `int LeistungId`, `PruefschrittDto? Satz`, `List<EinheitAuswahl> Einheiten`, `bool Erster`, `bool Letzter`, `EventCallback<bool> OffenGeaendert`, `EventCallback Gespeichert`, `EventCallback Abgebrochen`. Selektoren: `[data-bereich=schritt]`, Felder `bezeichnung`, `art`, `vorgabe`, `untere-grenze`, `obere-grenze`, `einheit`, Aktionen `schritt-speichern`, `schritt-hoch`, `schritt-runter`, `schritt-aktiv`, `schritt-abbrechen`.

- [ ] **Step 1: Tests schreiben.** Helfer: `NeuerPlanAsync(params string[] schritte)` legt eine Leistung und die genannten attributiven Schritte an, setzt `Sitzung.Benutzer` auf „td“, wählt die Zeile und liefert `(cut, leistungId)`. `_volt` ist die Id einer im Test angelegten Einheit „V“. `SchrittFelderAsync(cut, params (string Feld, object Wert)[])` setzt die Felder mit `ChangeAsync`, `SchritteAsync(id)` liest die Schritte über den Client, `SchrittZeile(cut, name)` liefert die Zeile, `GeladenAsync(cut)` wartet, bis die Knöpfe nach dem Laden frei sind.

```csharp
[Fact]
public async Task Messender_Schritt_mit_Komma_oder_Punkt()
{
    var (cut, id) = await NeuerPlanAsync();
    Assert.Empty(cut.FindAll("[name=untere-grenze]"));
    await SchrittFelderAsync(cut, ("bezeichnung", "Versorgung"), ("art", "Messend"), ("untere-grenze", "abc"), ("einheit", _volt.ToString()));
    await cut.Find("[data-bereich=schritt]").SubmitAsync();
    cut.WaitForAssertion(() => Assert.Contains("keine Zahl", cut.Find("[role=alert]").TextContent));
    Assert.Empty(await SchritteAsync(id));

    await SchrittFelderAsync(cut, ("untere-grenze", "23,5"), ("obere-grenze", "24.5"));
    await cut.Find("[data-bereich=schritt]").SubmitAsync();
    cut.WaitForAssertion(() => Assert.Contains("23,5", SchrittZeile(cut, "Versorgung").TextContent));
    var schritt = Assert.Single(await SchritteAsync(id));
    Assert.Equal((23.5m, 24.5m, _volt), (schritt.UntereGrenze!.Value, schritt.ObereGrenze!.Value, schritt.EinheitId!.Value));
    // Danach ist das Formular leer für den nächsten Schritt.
    Assert.Equal("", cut.Find("[name=bezeichnung]").GetAttribute("value") ?? "");

    // Der Wechsel zu attributiv leert Grenzen und Einheit.
    await SchrittZeile(cut, "Versorgung").ClickAsync();
    await SchrittFelderAsync(cut, ("art", "Attributiv"));
    await cut.Find("[data-bereich=schritt]").SubmitAsync();
    cut.WaitForAssertion(() => Assert.DoesNotContain("23,5", cut.Find("[data-bereich=schritte]").TextContent));
    Assert.Null((await SchritteAsync(id))[0].EinheitId);
}

[Fact]
public async Task Begonnener_Schritt_geht_nicht_ohne_Rueckfrage_verloren()
{
    var (cut, id) = await NeuerPlanAsync("A", "B");
    await SchrittZeile(cut, "A").ClickAsync();
    await SchrittFelderAsync(cut, ("bezeichnung", "Geändert"));
    // Der begonnene Schritt schaltet das Speichern des Kopfes nicht frei.
    Assert.True(cut.Find("[data-aktion=speichern]").HasAttribute("disabled"));
    await SchrittZeile(cut, "B").ClickAsync();
    await cut.WaitForElement("dialog [data-aktion=abbrechen]").ClickAsync();
    Assert.Equal("Geändert", cut.Find("[name=bezeichnung]").GetAttribute("value"));
    Services.GetRequiredService<NavigationManager>().NavigateTo("leistungen");
    await cut.WaitForElement("dialog [data-aktion=abbrechen]").ClickAsync();
    await SchrittZeile(cut, "B").ClickAsync();
    await cut.WaitForElement("dialog form").SubmitAsync();
    cut.WaitForAssertion(() => Assert.Equal("B", cut.Find("[name=bezeichnung]").GetAttribute("value")));
    Assert.Equal(["A", "B"], (await SchritteAsync(id)).Select(s => s.Bezeichnung));

    // Geänderte Kopfdaten bleiben beim Wechsel stehen, also keine Frage.
    await cut.Find("[name=eingangspruefung]").ChangeAsync(true);
    await SchrittZeile(cut, "A").ClickAsync();
    Assert.Empty(cut.FindAll("dialog"));
    Assert.True(cut.Find("[name=eingangspruefung]").HasAttribute("checked"));
}

[Fact]
public async Task Schritt_verschieben_deaktivieren_und_wieder_aktivieren()
{
    var (cut, id) = await NeuerPlanAsync("A", "B");
    string Folge() => string.Concat(cut.FindAll("[data-bereich=schritte] tbody tr").Select(z => z.Children[1].TextContent.Trim()));
    await SchrittZeile(cut, "B").ClickAsync();
    Assert.True(cut.Find("[data-aktion=schritt-runter]").HasAttribute("disabled"));
    await cut.Find("[data-aktion=schritt-hoch]").ClickAsync();
    cut.WaitForAssertion(() => Assert.Equal("BA", Folge()));
    Assert.True(cut.Find("[data-aktion=schritt-hoch]").HasAttribute("disabled"));
    await cut.Find("[data-aktion=schritt-aktiv]").ClickAsync();
    cut.WaitForAssertion(() => Assert.Equal("A", Folge()));
    await cut.Find("[name=auch-inaktive-schritte]").ChangeAsync(true);
    Assert.Equal("AB", Folge());
    await SchrittZeile(cut, "B").ClickAsync();
    await cut.Find("[data-aktion=schritt-aktiv]").ClickAsync();
    cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[name=auch-inaktive-schritte]")));
    Assert.All(await SchritteAsync(id), s => Assert.True(s.AktivKz));
}

[Fact]
public async Task Einheit_eines_inaktiven_Katalogs_bleibt_erhalten()
{
    var (katalog, name) = (await _client.AnlegenAsync("api/einheitkataloge", new StammEingabe(Name("K"))), Name("L"));
    var einheit = await _client.AnlegenAsync($"api/einheitkataloge/{katalog}/einheiten", new EinheitEingabe("bar", 1));
    var id = await LeistungAsync(name);
    await _client.AnlegenAsync($"api/pruefplaene/{id}/schritte", new PruefschrittEingabe("Druck", Pruefart.Messend, "td", null, 1, 2, einheit));
    await _client.AendernAsync($"api/einheitkataloge/{katalog}", new StammEingabe((await _client.HolenAsync<List<StammDto>>("api/einheitkataloge")).Single(k => k.Id == katalog).Bezeichnung, false));
    Services.GetRequiredService<Sitzung>().Benutzer = "td";
    var cut = await SeiteAsync(name);
    await SchrittZeile(cut, "Druck").ClickAsync();
    Assert.Equal(einheit.ToString(), cut.Find("[name=einheit] option[selected]").GetAttribute("value"));
    await SchrittFelderAsync(cut, ("bezeichnung", "Druck 2"));
    await cut.Find("[data-bereich=schritt]").SubmitAsync();
    cut.WaitForAssertion(() => SchrittZeile(cut, "Druck 2"));
    Assert.Equal(einheit, (await SchritteAsync(id))[0].EinheitId);
}
```

- [ ] **Step 2: Rot sehen**, Filter `PruefplanTests`.
- [ ] **Step 3: Umsetzen.** Tabelle mit Spalten Nr, Prüfschritt, Art, Untere, Obere, Einheit, Dokumente (Anzahl). Nr zählt nur aktive, inaktive sind leer und mit `es-inactive` dargestellt. `auch-inaktive-schritte` erscheint nur, wenn es inaktive gibt. Ohne Auswahl ist das Formular leer mit Knopf „Hinzufügen“, sonst „Übernehmen“. Grenzen sind Textfelder mit `inputmode="decimal"`, eine ungültige Eingabe ergibt „Die untere Grenze ist keine Zahl.“ bzw. „Die obere …“. Einheiten als `<optgroup>` je Katalog, die Einheit des Schritts wird ergänzt, wenn sie in der Auswahl fehlt. Die Rückfrage nutzt den kaskadierten `UngespeichertSchutz`. Jede Aktion im Formular verlangt den Benutzer, sonst „Bitte den Benutzer eingeben.“. Bei begonnenen Änderungen sind Verschieben und Deaktivieren gesperrt.
- [ ] **Step 4: Grün sehen.** Danach alle Tests und die Datei `PruefplanTests` sechsmal wiederholen, erwartet: jedes Mal bestanden. Auf geladene Ansichten warten, nicht nur auf ihren Titel.

### Task 6: Dokumente in der Oberfläche, Anforderung, Gesamtprüfung

**Files:**
- Modify: `src/ngBVA.Web/Components/DokumentListe.razor`, `Dialoge/DokumentDialog.razor`, `PruefplanAnsicht.razor`, `__Doc/Anforderung.md`
- Test: `tests/ngBVA.Web.Tests/PruefplanTests.cs`

**Interfaces:**
- Consumes: REST aus Task 3.
- Produces: `DokumentListe` erhält `[Parameter] string Titel = "Dokumente"` und `[Parameter] string Bereich = "dokumente"`. Umbenennen und Entfernen senden `?benutzer=` aus `Sitzung`, wenn er gesetzt ist.

- [ ] **Step 1: Test schreiben.** `HochladenAsync(cut, bereich, name)` öffnet im Bereich „PDF anhängen“, wählt die Datei wie in den vorhandenen Dokumenttests über `InputFile` und speichert.

```csharp
[Fact]
public async Task Dokumente_an_Plan_und_Schritt()
{
    var (cut, id) = await NeuerPlanAsync("Sicht");
    Assert.Empty(cut.FindAll("[data-bereich=schritt-dokumente]"));
    await SchrittZeile(cut, "Sicht").ClickAsync();
    foreach (var (bereich, name) in new[] { ("plan-dokumente", "Übersicht"), ("schritt-dokumente", "Anweisung") })
    {
        await HochladenAsync(cut, bereich, name);
        cut.WaitForAssertion(() => Assert.Contains(name, cut.Find($"[data-bereich={bereich}]").TextContent));
    }
    Assert.Equal("1", SchrittZeile(cut, "Sicht").Children[6].TextContent.Trim());
    await cut.Find("[data-bereich=schritt-dokumente] [data-aktion=dokument-entfernen]").ClickAsync();
    await cut.Find("dialog form").SubmitAsync();
    cut.WaitForAssertion(() => Assert.DoesNotContain("Anweisung", cut.Find("[data-bereich=schritt-dokumente]").TextContent));
}

[Fact]
public async Task Ohne_Pruefplan_gibt_es_noch_keine_Dokumente()
{
    var name = Name("L");
    await LeistungAsync(name);
    Assert.Empty((await SeiteAsync(name)).FindAll("[data-bereich=plan-dokumente]"));
}
```

- [ ] **Step 2: Rot sehen, umsetzen, grün sehen.** Nach jeder Änderung an Dokumenten Detail und Liste neu laden, damit „geändert“ stimmt. Ein begonnener Schritt bleibt dabei stehen.
- [ ] **Step 3: `__Doc/Anforderung.md` anpassen.** Abschnitt Rückverfolgbarkeit:
  - lblPruefplan: `GeaendertAm`, `GeaendertVon`. lblPruefschritt: `Art`, `UntereGrenze`, `ObereGrenze`, `EinheitId`, ohne `Pruefungsart`, `Vorgabe` ist der beschreibende Text. Tabelle und Diagramm, dort auch die Beziehung zu teiEinheit.
  - Regel zum Gesamtstatus der Prüfung durch die Tabelle der Spec ersetzen: NIO bei mindestens einem NIO, IO nur wenn alle IO, sonst n.D. Kein Schritt wird erzwungen. Die Zeile zum Gesamtstatus des Lebenslaufs entsprechend ergänzen.
  - lblPruefergebnis übernimmt Bezeichnung, Grenzen und Einheit als Kopie.
  - Dokumente: KlasseId 6 = lblPruefplan.
- [ ] **Step 4: Alle Tests** und `dotnet ef migrations has-pending-model-changes --project src/ngBVA.Daten`. Erwartet: alles bestanden, keine ausstehenden Änderungen.
- [ ] **Step 5: Unabhängiger Review** des gesamten Standes mit Spec, Plan und Review Focus. Wichtige Befunde mit Test beheben, geringe melden.
- [ ] **Step 6: Ausrollen und im Browser prüfen.** Datenbank sichern, `docker compose build service web`, `docker compose up -d`, auf `http://localhost:8086/health` warten. Dann an einer Leistung „ZZ Test …“: Kopf, attributiver und messender Schritt, verschieben, deaktivieren, Rückfrage, Bild am Schritt, PDF am Plan, bei 1280 und 390 px Breite. Erwartet: keine Konsolenfehler, die Daten des Benutzers sind unverändert.
