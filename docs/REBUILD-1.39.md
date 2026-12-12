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
* `%Base%\MPEIHelper.exe` (x64 – der x86-Eintrag wurde entfernt, MP 1.39 ist
  ausschließlich x64)
* `%Base%\extension_settings.xml`
* Skin-Dateien für `DefaultWideHD` (MP-1.39-Standardskin), `DefaultWide` und
  `Default` – 1280×720, damit das Fenster auf einer frischen Installation
  sofort bedienbar ist

Ergebnis: `Setup/Extensions-1.6.0.0.mpe1` (14 Einträge).

## Prüfungen

| Prüfung | Ergebnis |
| --- | --- |
| Kompilieren gegen MP 1.39 (`Core/Utils/Common.Utils/Dialogs/MpeCore/Databases/SharpDX`) | fehlerfrei |
| Parser gegen die Live-Seite (`tests/ParserCheck.exe`) | 48 Kategorien, 6 Wurzelknoten + 7 Schnellzugriffe |
| Eintragsliste `Most Reviewed` | 20 Einträge |
| Eintragsliste `Movies & Videos` | 20 Einträge |
| Detailseite | Autor `High_Five`, Version `1.1`, Status `Stable`, Datum, Hits, Bewertung, Dateiname, 3 Screenshots |
| Download-Link | HTTP 200, 2.548.159 Bytes, gültiges ZIP/MPE1, `filename*=…mpe1` |
| MPE1-Installationstest | `platform=True`, `installable=14`, Skins `Default`, `DefaultWide`, `DefaultWideHD` |
| Lauf im Test-Client (MP 1.39, x64) | `Loaded 48 repository categories`, `Most Reviewed Extensions: 20 entries`, Detailseite öffnet, keine Sortierfehler |

## Bekannte Grenzen

* **Download-Zähler**: Die neue Seite zeigt nur Aufrufe (`views`), keinen
  Downloadzähler. `#MPE.Selected.Downloads` bleibt daher leer; die Sortierung
  „Downloads“ nutzt die Aufrufe.
* **Kompatibilitätsangaben**: Das neue Repository führt keine
  MediaPortal-Versionsmarken mehr, deshalb ist `CompatibleVersions` leer.
* **Featured/Developer-Pick**: Gibt es nur noch als Badge auf der Karte, nicht
  mehr als eigene Liste. Das Kennzeichen wird weiterhin gelesen und im Skin
  angezeigt.
* **x86-Helper**: Für 32-Bit-Installationen (MP ≤ 1.2x) wird kein eigener
  Helper mehr mitgeliefert. MP 1.39 ist reines x64.
* Das Plugin bringt nur die Skins `Default`, `DefaultWide`, `DefaultWideHD`
  mit. Fremdskins (Titan, Backdrop, PureVisionHD …) liefern ihre
  `myextensions2.xml` selbst; sie funktionieren unverändert, weil sich die
  Skin-Properties nicht geändert haben.
