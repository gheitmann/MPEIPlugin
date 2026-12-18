# MyExtensions2 — Rebuild for MediaPortal 1.39 and the new extension server

As of: December 12, 2026 · Plugin version 1.6.0.0 · Target: MediaPortal 1.39 (x64)

## Starting point

The plugin (working name *MyExtensions2*, window 801 "Extensions") reads the
extension server of team-mediaportal.com. The server was moved to a new
repository module (Joomla, "modern gallery"). Since then the plugin ran
into nothing:

| Symptom | Cause |
| --- | --- |
| No categories, no entries | Old regexes looked for `shadowbox.ca.`, `caption">Author`, `listing-desc` – this markup no longer exists |
| Wrong download file names | Download links now point to `index.php?option=com_customtree&task=att_download…`; the file name is now only in the `Content-Disposition` header (`filename*=UTF-8''…`) |
| Sorting broken | `Compare()` always returned `-1` for the online section → MP reported "IComparer.Compare() returns inconsistent results" and did not sort at all |
| "Recently Updated", "Featured", "Popular" lists empty | These endpoints (`/extensions/recently-updated`, `/extensions/featured-listing`, `/extensions/popular-listing-2`, `/extensions/most-favoured`, `/extensions/new-listing`) respond with HTTP 404 |
| Plugin is not loaded | `[CompatibleVersion]` was set to `1.1.6.27644` |

## What was rebuilt

### 1. New parser (`MPSite/MPSiteUtil.cs`)

* Category tree from `<nav class="mp-directory-nav">` with `<ul data-level="N">`.
  The nesting is tracked via a stack because after a
  subtree no tag restores the previous level.
* Anchors are read as a whole tag and the attributes are evaluated afterwards –
  the attribute order (`class` vs. `href`) is not stable on the page.
* Views that still exist are shown as quick links:
  `Most Reviewed`, `Top Rated`, `Most Rated`, `Most Popular`,
  `Most Installed`, `Recently Updated`, `Recently Added`.
* Overview links ("Add Category", "Search by …") are filtered out of the tree,
  otherwise they end up as empty categories in the list.
* The old parser is kept as a fallback in case a page (cache,
  mirror) still serves the old markup.

### 2. Detail pages (`MPSite/SiteItems.cs`)

* Parse the definition list: `Submitted By`, `Version`, `Status`,
  `Last Update`, `Date Added`.
* Counters and rating: `<strong>2,379</strong><span>views</span>` and
  `<strong>4.5</strong><span>12 votes>`. The page rates 0–5, the plugin
  converts to the 10-star scale.
* Short description from `<p class="modern-lead">`.
* Download: `href` from `a.repo-release-download`, file name from
  `small.repo-release-file` (format `Name · 2.43 MB`).
* Screenshots via `data-modern-thumb`.
* `LoadFileName()` now reads `filename*=UTF-8''…` before `filename=`, because the
  legacy token is only `"download"`; if both are missing, the query link is
  detected and the file name is derived from the path.

### 3. Sorting (`GUIMpeiPlugin.Compare`)

Completely new, with a guaranteed consistent order:

* `null` handling; `".."` and "All" stay at the top regardless of the
  sort direction.
* Folders before files.
* Then by name, type (`DevelopmentStatus` or `Status`), date
  (`ReleaseDate` / `DateUpdated`) or popularity (`Hits`) and rating.
* Equal values are stably separated by name – this makes the
  compare function transitive and MP can sort.

### 4. Minor adjustments

* `UpgradeAdvisor`: `out string strMessageId` (C# 7) replaced by a classic
  declaration, so the code also builds with the bundled
  .NET Framework compiler (C# 5).
* `[CompatibleVersion("1.39.0.0")]`, version 1.6.0.0, AnyCPU.
* Logging: `[MPEI] Loaded N repository categories`, `[MPEI] <view>: N
  entries from <URL>`, `[MPEI] OnClick(...)` – this allows checking a run without a
  screenshot.

### 5. Packaging

`Setup/mpeiplugin-1.39.xmp2` (generated from the checked-in manifest) is built with
`MPEMaker.exe` (from the MP 1.39 installation):

* `%Plugins%\Windows\MPEIPlugin.dll` (AnyCPU)
* `%Base%\MPEIHelper.exe` – both architectures in the same package
  (`Condition="PlatformTarget_x86"` or `"PlatformTarget_x64"`); MP 1.39
  ships as an x64 **and** x86 installer, MpeCore chooses during installation
  based on the running bitness.
* `%Base%\extension_settings.xml`
* Language files (`%Language%\MPEI`, 22 languages)
* Skin files for `DefaultWideHD` (MP 1.39 default skin), `DefaultWide` and
  `Default` – 1280×720, so the window is immediately usable on a fresh installation.

### 6. Repository values for installed extensions (1.6.0.3)

Hits, rating, votes, "compatible with" and the badges exist only on the
website; an installed package only knows its own manifest. Therefore
`MPSite/RepoIndex.cs` builds a name index in the background over
`/extensions/all` when the window opens (16 pages, 20 entries per page, 150 ms pause) and
keeps it for 24 h in `%Cache%\mpei-repoindex.txt` (312 entries, ~55 KB). The
selection of an installed package looks up the name and sets
`#MPE.Selected.Hits/.Rating/.Votes/.Downloads/.CompatibleVersions/.DateAdded`
as well as `JustAded`/`New`/`Featured`/`DeveloperPick`; arriving values are pushed
by `OnAction` on the GUI thread, so no properties are set from the worker.

Name matching in four stages: exact, without spaces ("WorldWeather" →
"World Weather"), then prefix with a suffix that is only decoration
("ShowTimes Plugin Suite V3", "Extensions 1.6.0"), then plural ("BingImage" →
"Bing Images"). Suffixes like "Extended" or ".Fm" deliberately do not count as
decoration, otherwise "Titan" ends up on "Titan Extended" and "YouTube" on "Youtube.Fm".

Measurement (`tests/RepoProbe.exe` against the live directory): 312 entries in
9.5 s, cache read 30 ms, 28 of 35 test names matched — the seven
failures are extensions that do not (or no longer) exist in the directory:
Backdrop, Backdrop (MP 1.39), Titan, GUIWikipedia, Wikipedia, YouTube and a
made-up name as a control.

### Skins: the mechanism in the manifest

The package does not copy the skin folders directly to `%Skin%`, but to
`%Config%\Extensions\Skin\<variant>` (`ProjectSettings/FolderGroups`), and an
install script (`ActionItem` with `ConditionGroup=<group>`) distributes them into the
active skin. There were two errors in the checked-in manifest:

1. The `<Folder>` paths were `..\MPEIPlugin\Resources\…` – relative to the
   `.xmp2` in `Setup\` this points to `C:\OpenCode\mpei-plugin\MPEIPlugin`,
   but the directory is named `mpei-plugin\MPEIPlugin`. MPEMaker silently skips
   missing folders, so the package therefore contained **no** skin and
   language files.
2. The scripts looked for `Skin\DefaultWide_MP1.3` for MP ≥ 1.3, while the
   package copies to `Skin\DefaultWide`. Result: `Directory.GetFiles` throws,
   `catch {}` swallows it, nothing happens.

Both are fixed; the scripts now read the folder the package
actually creates, and `DefaultWideHD` has its own resource folder,
-entry and installation step.

Since 1.6.0.15 the package also ships Titan (1920x1080) skin files for
windows 801 to 804, installed directly to `%Skin%\Titan` (group `TitanSkin`).
The Titan files use only Titan fonts, textures and includes
(`common.time.xml`, `common.facade.music.xml`) and the plugin's own media
files; `OnPageLoad` now logs an error instead of throwing when a skin has no
`myextensions2.xml` or no control id 50.

Result: `Setup/Extensions-1.6.0.1.mpe1` (74 entries, 651,304 bytes, SHA256
`bc5c1bdc394cf915fdaadd2a0e5127f10e04f5a23e1f711b5721548b2c38cfb4`: 3 skins ×
4 XML, 22 language files, skin media, both helpers, plugin DLL).


## Tools on this machine

| Purpose | Tool |
| --- | --- |
| Compiler | Roslyn `csc.dll` from the .NET SDK 8.0.428, user-local under `C:\Users\49152\.dotnet` (`dotnet-install.ps1 -Channel 8.0 -InstallDir %USERPROFILE%\.dotnet`, without admin rights) |
| Target platform | .NET Framework 4.7.2 reference assemblies from `Microsoft.NETFramework.ReferenceAssemblies.net472` 1.0.3 (NuGet, unpacked to `%TEMP%\opencode\net472ref`) |
| Package build | `MPEMaker.exe` from the MP 1.39 installation |
| Test client | `runtime-test` (MP 1.39 x64) with `MpeInstallTest2.exe` |

Invocation (plugin example):

```bash
dotnet exec %USERPROFILE%\.dotnet\sdk\8.0.428\Roslyn\bincore\csc.dll \
  -noconfig -nostdlib+ -langversion:7.3 -target:library -platform:anycpu \
  -out:MPEIPlugin.dll \
  -reference:net472ref\mscorlib.dll -reference:net472ref\System.dll ... \
  -reference:"C:\Program Files\Team MediaPortal\MediaPortal\Core.dll" ...
```

`-nostdlib+` with explicit 4.7.2 references replaces the missing targeting pack
in the MSBuild sense: the compiler then uses exactly the 4.7.2 reference assemblies instead
of its own. The helpers are built with the same sources once with `-platform:x64` and
once with `-platform:x86`.

The earlier C# 5 workaround (`out string` rewritten) remains in the code because it
also runs with the framework compiler; with Roslyn it is no longer needed.

## Checks

| Check | Result |
| --- | --- |
| Compiling against MP 1.39 (`Core/Utils/Common.Utils/Dialogs/MpeCore/Databases/SharpDX`) | error-free |
| Parser against the live page (`tests/ParserCheck.exe`) | 48 categories, 6 root nodes + 7 quick links |
| `Most Reviewed` entry list | 20 entries |
| `Movies & Videos` entry list | 20 entries |
| Detail page | author `High_Five`, version `1.1`, status `Stable`, date, hits, rating, file name, 3 screenshots |
| Download link | HTTP 200, 2,548,159 bytes, valid ZIP/MPE1, `filename*=…mpe1` |
| MPE1 installation test (x64 **and** x86 test EXE) | `platform=True`, `installable=70`, x86 chooses `MPEIHelper.exe` = 0x14c, skins `Default`, `DefaultWide`, `DefaultWideHD` under `%Config%\Extensions\Skin`, 22 language files |
| Run in the test client (MP 1.39, x64) | `Loaded 48 repository categories`, `Most Reviewed Extensions: 20 entries`, detail page opens, no sorting errors |
| Run in the 32-bit client (`runtime-test-x86`, MP 1.39 x86) | `[MPEI] Loaded 48 repository categories`, window 801 renders the category list, no load errors |

## Known limits

* **Download counter**: The new page only shows views (`views`), not a
  download counter. `#MPE.Selected.Downloads` therefore remains empty; the "Downloads"
  sorting uses the views.
* **Compatibility information**: The new repository no longer carries
  MediaPortal version tags, so `CompatibleVersions` is empty.
* **Featured/Developer pick**: Now only exists as a badge on the card, no longer
  as its own list. The flag is still read and shown in the skin.
* **Helper bitness**: Both helpers are built from the same sources; the
  selection is made by MpeCore via `Condition="PlatformTarget_*"`. Tested with an
  x86 test EXE against an x86 installation (installs 0x14c) and in the running
  32-bit client. The helper itself has not yet been clicked through to the completion of a
  download.
* The plugin only ships the skins `Default`, `DefaultWide`, `DefaultWideHD`.
  Third-party skins (Titan, Backdrop, PureVisionHD …) provide their own
  `myextensions2.xml`; they work unchanged because the
  skin properties have not changed.
