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

## Plugin-DLL und Paket bauen (funktioniert)

`build/build.cmd` (MSBuild/VS) und `installer.cmd` (sigcheck) laufen hier nicht.
Der Ersatzweg: Roslyn `csc.dll` aus dem .NET SDK 8.0.428
(`C:\Users\49152\.dotnet`) mit `-noconfig -nostdlib+` gegen die
.NET-Framework-4.7.2-Referenzassemblys aus `%TEMP%\opencode\net472ref`
(NuGet `Microsoft.NETFramework.ReferenceAssemblies.net472`).

Antwortdatei schreiben, Quellen und Referenzen **absolut und gequotet** mit
`C:/…`-Pfaden:

```
-noconfig
-nostdlib+
-langversion:7.3
-target:library
-platform:anycpu
-optimize+
-define:TRACE
-out:"C:/…/MPEIPlugin.dll"
-reference:"C:/…/net472ref/mscorlib.dll"     (dito System, System.Core, …)
-reference:"C:/Program Files/Team MediaPortal/MediaPortal/Core.dll"
…
```

`Dialogs.dll` liegt nicht in der MP-Installation, sondern in `Externals\`.
Ergebnis ~149 KB, getestet gegen MP 1.39 (x64 und x86).

Paket: `cd Setup` und
`"C:/Program Files/Team MediaPortal/MediaPortal/MPEMaker.exe" "C:/OpenCode/mpei-plugin/Setup/mpeiplugin-1.39.xmp2" /B /V=<version> /UpdateXML`.
Ergebnis `Setup/Extensions-<version>.mpe1` (74 Eintraege, ~651 KB).

## Gebaute DLL pruefen (ohne MP-Start)

```bash
iconv -f UTF-16LE -t UTF-8 -c MPEIPlugin.dll > dll.txt
grep -ao 'MPE\.Selected\.[A-Za-z]*' dll.txt | sort -u
```

`strings -el` gibt es hier nicht; `perl -e` und `python -c` sind in Cron-Laeufen
gesperrt.

## Sprachdateien

`Setup/mpeiplugin-1.39.xmp2` fuehrt alle 31 XML aus
`MPEIPlugin/Resources/Languages` einzeln als `FileItem` auf (Ziel
`%Language%\MPEI\<sprache>.xml`) – im gebauten Paket sind sie enthalten.
Das alte `Setup/mpeiplugin.xmp2` hat in derselben Gruppe ein leeres
`<Items />`; daher fehlten die Sprachdateien im upstream
`Extensions-1.5.0.43.mpe1`. Fuer neue Pakete immer die 1.39-Variante nehmen.
