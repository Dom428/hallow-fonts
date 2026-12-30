# Builds HallowFonts.exe with the C# compiler that ships with Windows (.NET Framework 4.8, C# 5) - nothing to install.
#   .\build.ps1          the app
#   .\build.ps1 -Tests   also tests\FontsTests.exe: the OpenType reader on real font files COPIED into a temp folder, family / style
#                        grouping, classification heuristics, scripts, install / uninstall plans on a FAKE store (paths, registry values,
#                        Windows' core fonts refused, the admin step only when confirmed and re-checked by the helper), duplicates with
#                        keep-newest, collections persistence, export, pipe / status (counts only, no paths); 1.2: variable
#                        outlines (a made-up variable font + a Bahnschrift copy), axis sliders, character search, WOFF; 1.3: Preview (a folder of
#                        font copies - nothing installed or registered, files not held open), ticks, drop-to-preview, the specimen PDF written to
#                        the temp folder and read back (nothing is printed); 1.4: activation sets (loaded only in the fake store's log),
#                        history + Undo (kept copies in the temp folder), the waterfall, categories, compare; 1.5: Unicode blocks, identical files,
#                        shared PostScript names; 1.6: OpenType features, glyph names, licence summary, code pages - with
#                        damaged and hostile font tables. Nothing real is installed,
#                        removed or registered; no WM_FONTCHANGE is sent - every write goes to a fake store in %TEMP%.
param([switch]$Tests)
$ErrorActionPreference = 'Stop'
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wpf = "$fw\WPF"
$src = Join-Path $PSScriptRoot 'src'
$out = Join-Path $PSScriptRoot 'HallowFonts.exe'
$refs = "$wpf\PresentationFramework.dll", "$wpf\PresentationCore.dll", "$wpf\WindowsBase.dll", "$wpf\UIAutomationProvider.dll", "$wpf\UIAutomationTypes.dll", "$fw\System.Xaml.dll",
    "$fw\System.Drawing.dll", "$fw\System.Windows.Forms.dll", "$fw\System.Runtime.Serialization.dll", "$fw\System.Core.dll", "$fw\Microsoft.CSharp.dll",
    "$fw\Microsoft.VisualBasic.dll", "$fw\System.IO.Compression.dll", "$fw\System.IO.Compression.FileSystem.dll", "$fw\System.Web.Extensions.dll"
# app.manifest: per-monitor DPI aware v2, runs as the user (asInvoker) - only the admin step (removing a system font) asks for admin
$common = @('/nologo', '/optimize+', '/langversion:5', '/codepage:65001', "/win32icon:$src\hallow.ico", "/win32manifest:$src\app.manifest",
    "/resource:$src\Theme.xaml,HallowFonts.Theme.xaml", "/resource:$src\hallow.ico,HallowFonts.hallow.ico") + ($refs | ForEach-Object { "/reference:$_" })
$files = Get-ChildItem $src -Filter *.cs | ForEach-Object FullName
& "$fw\csc.exe" @($common + @('/target:winexe', "/out:$out", '/main:HallowFonts.Program') + $files)
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
"Built $out ($([math]::Round((Get-Item $out).Length / 1KB)) KB)"
if ($Tests) {
    $t = Join-Path $PSScriptRoot 'tests\FontsTests.exe'
    $testFiles = @(Get-ChildItem (Join-Path $PSScriptRoot 'tests') -Filter *.cs | ForEach-Object FullName)
    & "$fw\csc.exe" @($common + @('/target:exe', "/out:$t", '/main:HallowFonts.Tests.Run') + $files + $testFiles)
    if ($LASTEXITCODE -ne 0) { throw "Test build failed" }
    "Built $t"
}
