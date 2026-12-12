# MyExtensions2 — Umbau für MediaPortal 1.39 und den neuen Extension-Server

Stand: 12. Dezember 2026 · Plugin-Version 1.6.0.0 · Ziel: MediaPortal 1.39 (x64)

## Ausgangslage

Das Plugin (Arbeitsname *MyExtensions2*, Fenster 801 „Extensions“) liest den
Extension-Server von team-mediaportal.com. Der Server wurde auf ein neues
Repository-Modul (Joomla, „modern gallery“) umgestellt. Seitdem lief das Plugin
ins Leere:

| Symptom | Ursache |
| --- | --- |
| Keine Kategorien, keine Einträge | Alte Regexe suchten nach `shadowbox.ca.`, `caption">Author`, `listing-desc` – dieses Markup gibt es nicht mehr |
| Falsche Download-Dateinamen | Download-Links zeigen jetzt auf `index.php?option=com_customtree&task=att_download…`; der Dateiname steht nur noch im `Content-Disposition`-Header (`filename*=UTF-8''…`) |
| Sortierung kaputt | `Compare()` gab für den Online-Bereich konstant `-1` zurück → MP meldete „IComparer.Compare() liefert inkonsistente Ergebnisse“ und sortierte gar nicht |
| Liste „Recently Updated“, „Featured“, „Popular“ leer | Diese Endpunkte (`/extensions/recently-updated`, `/extensions/featured-listing`, `/extensions/popular-listing-2`, `/extensions/most-favoured`, `/extensions/new-listing`) antworten mit HTTP 404 |
| Plugin wird nicht geladen | `[CompatibleVersion]` stand auf `1.1.6.27644` |

## Was umgebaut wurde

### 1. Neuer Parser (`MPSite/MPSiteUtil.cs`)

* Kategoriebaum aus `<nav class="mp-directory-nav">` mit `<ul data-level="N">`.
  Die Verschachtelung wird über einen Stack verfolgt, weil nach einem
  Unterbaum kein Tag die vorherige Ebene wiederherstellt.
* Anker werden als ganzes Tag gelesen und die Attribute danach ausgewertet –
  die Attributreihenfolge (`class` vs. `href`) ist auf der Seite nicht stabil.
* Ansichten, die es weiterhin gibt, werden als Schnellzugriffe eingeblendet:
  `Most Reviewed`, `Top Rated`, `Most Rated`, `Most Popular`,
  `Most Installed`, `Recently Updated`, `Recently Added`.
* Übersichts-Links („Add Category“, „Search by …“) werden aus dem Baum
  gefiltert, sonst landen sie als leere Kategorien in der Liste.
* Der alte Parser bleibt als Fallback erhalten, falls eine Seite (Cache,
  Mirror) noch das alte Markup liefert.

### 2. Detailseiten (`MPSite/SiteItems.cs`)

* Definitionsliste auslesen: `Submitted By`, `Version`, `Status`,
  `Last Update`, `Date Added`.
* Zähler und Bewertung: `<strong>2,379</strong><span>views</span>` bzw.
  `<strong>4.5</strong><span>12 votes>`. Die Seite bewertet 0–5, das Plugin
  rechnet auf die 10-Sterne-Skala um.
* Kurzbeschreibung aus `<p class="modern-lead">`.
* Download: `href` aus `a.repo-release-download`, Dateiname aus
  `small.repo-release-file` (Format `Name · 2.43 MB`).
* Screenshots über `data-modern-thumb`.
* `LoadFileName()` liest jetzt `filename*=UTF-8''…` vor `filename=`, weil der
  Legacy-Token nur `"download"` heißt; fehlt beides, wird der Query-Link
  erkannt und der Dateiname aus dem Pfad abgeleitet.

### 3. Sortierung (`GUIMpeiPlugin.Compare`)

Vollständig neu, mit garantiert konsistenter Ordnung:

* `null`-Behandlung, `".."` und „Alle“ bleiben unabhängig von der
  Sortierrichtung oben.
* Ordner vor Dateien.
* Danach nach Name, Typ (`DevelopmentStatus` bzw. `Status`), Datum
  (`ReleaseDate` / `DateUpdated`) oder Beliebtheit (`Hits`) und Bewertung.
* Gleiche Werte werden über den Namen stabil getrennt – damit ist die
  Vergleichsfunktion transitiv und MP kann sortieren.

### 4. Kleinere Anpassungen

* `UpgradeAdvisor`: `out string strMessageId` (C# 7) durch klassische
  Deklaration ersetzt, damit der Code auch mit dem mitgelieferten
  .NET-Framework-Compiler (C# 5) baut.
* `[CompatibleVersion("1.39.0.0")]`, Version 1.6.0.0, AnyCPU.
* Logging: `[MPEI] Loaded N repository categories`, `[MPEI] <Ansicht>: N
  Einträge von <URL>`, `[MPEI] OnClick(...)` – damit lässt sich ein Lauf ohne
  Screenshot prüfen.

### 5. Paketierung

`Setup/mpeiplugin-1.39.xmp2` (aus dem eingecheckten Manifest erzeugt) wird mit
`MPEMaker.exe` (aus der MP-1.39-Installation) gebaut:

* `%Plugins%\Windows\MPEIPlugin.dll` (AnyCPU)
* `%Base%\MPEIHelper.exe` – beide Architekturen im selben Paket
  (`Condition="PlatformTarget_x86"` bzw. `"PlatformTarget_x64"`); MP 1.39
  erscheint als x64- **und** x86-Installer, MpeCore wählt beim Installieren
  anhand der laufenden Bitness.
* `%Base%\extension_settings.xml`
* Sprachdateien (`%Language%\MPEI`, 22 Sprachen)
* Skin-Dateien für `DefaultWideHD` (MP-1.39-Standardskin), `DefaultWide` und
  `Default` – 1280×720, damit das Fenster auf einer frischen Installation
  sofort bedienbar ist.

### 6. Repository-Werte für installierte Erweiterungen (1.6.0.3)

Aufrufe, Bewertung, Stimmen, „Kompatibel mit" und die Badges stehen nur auf der
Webseite; ein installiertes Paket kennt nur sein eigenes Manifest. Deshalb baut
`MPSite/RepoIndex.cs` beim Öffnen des Fensters im Hintergrund einen Namensindex
über `/extensions/all` (16 Seiten, 20 Einträge je Seite, 150 ms Pause) und
hält ihn 24 h in `%Cache%\mpei-repoindex.txt` (312 Einträge, ~55 KB). Die
Selektion eines installierten Pakets schlägt den Namen nach und setzt
`#MPE.Selected.Hits/.Rating/.Votes/.Downloads/.CompatibleVersions/.DateAdded`
sowie `JustAded`/`New`/`Featured`/`DeveloperPick`; eingetroffen Werte schiebt
`OnAction` auf dem GUI-Thread nach, damit aus dem Worker keine Properties
gesetzt werden.

Namensabgleich in vier Stufen: exakt, ohne Leerzeichen („WorldWeather" →
„World Weather"), dann Präfix mit Zusatz, der nur Dekoration ist
(„ShowTimes Plugin Suite V3", „Extensions 1.6.0"), dann Plural („BingImage" →
„Bing Images"). Zusätze wie „Extended" oder „.Fm" gelten bewusst nicht als
Deko, sonst landet „Titan" auf „Titan Extended" und „YouTube" auf „Youtube.Fm".

Messung (`tests/RepoProbe.exe` gegen das Live-Verzeichnis): 312 Einträge in
9,5 s, Cache-Lesen 30 ms, 28 von 35 Testnamen zugeordnet — die sieben
Fehlschläge sind Erweiterungen, die es im Verzeichnis nicht (mehr) gibt:
Backdrop, Backdrop (MP 1.39), Titan, GUIWikipedia, Wikipedia, YouTube und ein
Fantasiename als Gegenprobe.

### Skins: der Mechanismus im Manifest

Das Paket kopiert die Skin-Ordner nicht direkt nach `%Skin%`, sondern nach
`%Config%\Extensions\Skin\<Variante>` (`ProjectSettings/FolderGroups`) und ein
Install-Skript (`ActionItem` mit `ConditionGroup=<Gruppe>`) verteilt sie in den
aktiven Skin. Dabei waren zwei Fehler im eingecheckten Manifest:

1. Die `<Folder>`-Pfade lauteten `..\MPEIPlugin\Resources\…` – relativ zur
   `.xmp2` in `Setup\` zeigt das auf `C:\OpenCode\mpei-plugin\MPEIPlugin`,
   das Verzeichnis heißt aber `mpei-plugin\MPEIPlugin`. MPEMaker überspringt
   fehlende Ordner still, das Paket enthielt deshalb **keine** Skin- und
   Sprachdateien.
2. Die Skripte suchten für MP ≥ 1.3 nach `Skin\DefaultWide_MP1.3`, während das
   Paket nach `Skin\DefaultWide` kopiert. Ergebnis: `Directory.GetFiles` wirft,
   `catch {}` schluckt es, es passiert nichts.

Beides ist korrigiert; die Skripte lesen jetzt den Ordner, den das Paket
wirklich anlegt, und `DefaultWideHD` hat einen eigenen Ressourcenordner,
-eintrag und -installationsschritt.

Ergebnis: `Setup/Extensions-1.6.0.1.mpe1` (74 Einträge, 651.304 Bytes, SHA256
`bc5c1bdc394cf915fdaadd2a0e5127f10e04f5a23e1f711b5721548b2c38cfb4`: 3 Skins à
4 XML, 22 Sprachdateien, Skin-Medien, beide Helper, Plugin-DLL).


## Werkzeuge auf diesem Rechner

| Zweck | Werkzeug |
| --- | --- |
| Compiler | Roslyn `csc.dll` aus dem .NET SDK 8.0.428, benutzerlokal unter `C:\Users\49152\.dotnet` (`dotnet-install.ps1 -Channel 8.0 -InstallDir %USERPROFILE%\.dotnet`, ohne Adminrechte) |
| Zielplattform | .NET Framework 4.7.2 Reference Assemblies aus `Microsoft.NETFramework.ReferenceAssemblies.net472` 1.0.3 (NuGet, entpackt nach `%TEMP%\opencode\net472ref`) |
| Paketbau | `MPEMaker.exe` aus der MP-1.39-Installation |
| Testclient | `runtime-test` (MP 1.39 x64) mit `MpeInstallTest2.exe` |

Aufruf (Beispiel Plugin):

```bash
dotnet exec %USERPROFILE%\.dotnet\sdk\8.0.428\Roslyn\bincore\csc.dll \
  -noconfig -nostdlib+ -langversion:7.3 -target:library -platform:anycpu \
  -out:MPEIPlugin.dll \
  -reference:net472ref\mscorlib.dll -reference:net472ref\System.dll ... \
  -reference:"C:\Program Files\Team MediaPortal\MediaPortal\Core.dll" ...
```

`-nostdlib+` mit expliziten 4.7.2-Referenzen ersetzt das fehlende Targeting-Pack
im MSBuild-Sinn: der Compiler nimmt dann genau die 4.7.2-Referenzassemblys statt
der eigenen. Die Helper werden mit denselben Quellen einmal `-platform:x64` und
einmal `-platform:x86` gebaut.

Der frühere C#-5-Workaround (`out string` umgeschrieben) bleibt im Code, weil er
auch mit dem Framework-Compiler läuft; mit Roslyn ist er nicht mehr nötig.

## Prüfungen

| Prüfung | Ergebnis |
| --- | --- |
| Kompilieren gegen MP 1.39 (`Core/Utils/Common.Utils/Dialogs/MpeCore/Databases/SharpDX`) | fehlerfrei |
| Parser gegen die Live-Seite (`tests/ParserCheck.exe`) | 48 Kategorien, 6 Wurzelknoten + 7 Schnellzugriffe |
| Eintragsliste `Most Reviewed` | 20 Einträge |
| Eintragsliste `Movies & Videos` | 20 Einträge |
| Detailseite | Autor `High_Five`, Version `1.1`, Status `Stable`, Datum, Hits, Bewertung, Dateiname, 3 Screenshots |
| Download-Link | HTTP 200, 2.548.159 Bytes, gültiges ZIP/MPE1, `filename*=…mpe1` |
| MPE1-Installationstest (x64 **und** x86 Prüf-EXE) | `platform=True`, `installable=70`, x86 wählt `MPEIHelper.exe` = 0x14c, Skins `Default`, `DefaultWide`, `DefaultWideHD` unter `%Config%\Extensions\Skin`, 22 Sprachdateien |
| Lauf im Test-Client (MP 1.39, x64) | `Loaded 48 repository categories`, `Most Reviewed Extensions: 20 entries`, Detailseite öffnet, keine Sortierfehler |
| Lauf im 32-Bit-Client (`runtime-test-x86`, MP 1.39 x86) | `[MPEI] Loaded 48 repository categories`, Fenster 801 rendert die Kategorienliste, keine Ladefehler |

## Bekannte Grenzen

* **Download-Zähler**: Die neue Seite zeigt nur Aufrufe (`views`), keinen
  Downloadzähler. `#MPE.Selected.Downloads` bleibt daher leer; die Sortierung
  „Downloads“ nutzt die Aufrufe.
* **Kompatibilitätsangaben**: Das neue Repository führt keine
  MediaPortal-Versionsmarken mehr, deshalb ist `CompatibleVersions` leer.
* **Featured/Developer-Pick**: Gibt es nur noch als Badge auf der Karte, nicht
  mehr als eigene Liste. Das Kennzeichen wird weiterhin gelesen und im Skin
  angezeigt.
* **Helper-Bitness**: Beide Helper werden aus denselben Quellen gebaut; die
  Auswahl trifft MpeCore über `Condition="PlatformTarget_*"`. Geprüft mit einer
  x86-Prüf-EXE gegen eine x86-Installation (installiert 0x14c) und im laufenden
  32-Bit-Client. Der Helper selbst wurde noch nicht bis zum Abschluss eines
  Downloads durchgeklickt.
* Das Plugin bringt nur die Skins `Default`, `DefaultWide`, `DefaultWideHD`
  mit. Fremdskins (Titan, Backdrop, PureVisionHD …) liefern ihre
  `myextensions2.xml` selbst; sie funktionieren unverändert, weil sich die
  Skin-Properties nicht geändert haben.
