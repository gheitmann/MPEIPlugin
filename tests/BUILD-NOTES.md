# MPEI parser: Build and test without Visual Studio

There is no MSBuild for .NET Framework on this machine and no
4.7.2 targeting pack (`Reference Assemblies\Microsoft\Framework\.NETFramework`
is missing). `build/build.cmd` and `installer.cmd` therefore do not run.

## Testing the parser (works)

1. `tests/` needs `Core.dll` and `Utils.dll` from
   `C:\Program Files\Team MediaPortal\MediaPortal\` (only those two, the rest to `deps/`).
2. Copy sources: `cp ../mpei-plugin/MPEIPlugin/MPSite/*.cs src/`
3. `csc.exe @sources.rsp` (CompatProbe = MPSite sources + translation stub).
   ParserCheck.exe/ListProbe.exe run against the built MPEIPlugin.dll.

## Building the plugin DLL (works, without resx)

`csc.exe @plugin6.rsp` in the scratch folder: all 22 `.cs` from
`mpei-plugin/MPEIPlugin`, references exclusively from `Externals\`
(1.36) plus `Common.Utils.dll` (provides `CompatibleVersion`), SharpDX and
System.*. Result 152,064 bytes, runs against MP 1.39.

Important: MSYS strips directory parts from csc arguments
(`src/Category.cs` arrives as `Category.cs`) - therefore pass sources via a
response file with absolute Windows paths and quotation marks.

## Building plugin DLL and package (works)

`build/build.cmd` (MSBuild/VS) and `installer.cmd` (sigcheck) do not run here.
The replacement path: Roslyn `csc.dll` from the .NET SDK 8.0.428
(`C:\Users\49152\.dotnet`) with `-noconfig -nostdlib+` against the
.NET Framework 4.7.2 reference assemblies from `%TEMP%\opencode\net472ref`
(NuGet `Microsoft.NETFramework.ReferenceAssemblies.net472`).

Write a response file, sources and references **absolute and quoted** with
`C:/…` paths:

```
-noconfig
-nostdlib+
-langversion:7.3
-target:library
-platform:anycpu
-optimize+
-define:TRACE
-out:"C:/…/MPEIPlugin.dll"
-reference:"C:/…/net472ref/mscorlib.dll"     (ditto System, System.Core, …)
-reference:"C:/Program Files/Team MediaPortal/MediaPortal/Core.dll"
…
```

`Dialogs.dll` is not in the MP installation, but in `Externals\`.
Result ~149 KB, tested against MP 1.39 (x64 and x86).

Package: `cd Setup` and
`"C:/Program Files/Team MediaPortal/MediaPortal/MPEMaker.exe" "C:/OpenCode/mpei-plugin/Setup/mpeiplugin-1.39.xmp2" /B /V=<version> /UpdateXML`.
Result `Setup/Extensions-<version>.mpe1` (74 entries, ~651 KB).

## Checking the built DLL (without starting MP)

```bash
iconv -f UTF-16LE -t UTF-8 -c MPEIPlugin.dll > dll.txt
grep -ao 'MPE\.Selected\.[A-Za-z]*' dll.txt | sort -u
```

`strings -el` is not available here; `perl -e` and `python -c` are blocked in cron runs.

## Language files

`Setup/mpeiplugin-1.39.xmp2` lists all 31 XML from
`MPEIPlugin/Resources/Languages` individually as `FileItem` (target
`%Language%\MPEI\<language>.xml`) - they are included in the built package.
The old `Setup/mpeiplugin.xmp2` has an empty
`<Items />` in the same group; that is why the language files were missing in the upstream
`Extensions-1.5.0.43.mpe1`. For new packages always use the 1.39 variant.
