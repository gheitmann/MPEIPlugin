# MPEI-Parser: Build und Test ohne Visual Studio

Auf diesem Rechner gibt es kein MSBuild fuer .NET Framework und kein
4.7.2-Targeting-Pack (`Reference Assemblies\Microsoft\Framework\.NETFramework`
fehlt). `build/build.cmd` und `installer.cmd` laufen deshalb nicht.

## Parser testen (funktioniert)

1. `tests/` braucht `Core.dll` und `Utils.dll` aus
   `C:\Program Files\Team MediaPortal\MediaPortal\` (nur die beiden, Rest nach `deps/`).
2. Quellen kopieren: `cp ../mpei-plugin/MPEIPlugin/MPSite/*.cs src/`
3. `csc.exe @sources.rsp` (CompatProbe = MPSite-Quellen + Translation-Stub).
   ParserCheck.exe/ListProbe.exe laufen gegen die gebaute MPEIPlugin.dll.

## Plugin-DLL bauen (funktioniert, ohne resx)

`csc.exe @plugin6.rsp` im Scratch-Ordner: alle 22 `.cs` aus
`mpei-plugin/MPEIPlugin`, Referenzen ausschliesslich aus `Externals\`
(1.36) plus `Common.Utils.dll` (liefert `CompatibleVersion`), SharpDX und
System.*. Ergebnis 152.064 Bytes, laeuft gegen MP 1.39.

Wichtig: MSYS schneidet Verzeichnisteile aus csc-Argumenten weg
(`src/Category.cs` kommt als `Category.cs` an) - Quellen deshalb ueber eine
Antwortdatei mit absoluten Windows-Pfaden und Anfuehrungszeichen uebergeben.

## Was lokal NICHT geht

- Offizielles `.mpe1`: `MPEIHelper.exe` (x86/x64) fehlt im Repo, das Projekt
  hat `.resx` und braucht `resgen`. Entweder Helper-Binary aus einer
  installierten Version nehmen oder auf der Build-Maschine mit VS bauen.

## Sprachdateien

`Setup/mpeiplugin.xmp2` hat in der Gruppe `Languages` ein leeres
`<Items />`; im Repo liegen 31 XML unter `MPEIPlugin/Resources/Languages`.
Deshalb enthaelt das ausgelieferte `Extensions-1.5.0.43.mpe1` keine
Sprachdateien, obwohl `%Language%\MPEI` als Ziel korrekt ist.
