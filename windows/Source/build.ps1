$ErrorActionPreference = "Stop"
$framework = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$wpf = Join-Path $framework WPF
Set-Location $PSScriptRoot
$out = ".."
$opts = @("/nologo","/optimize+","/codepage:65001","/target:winexe","/platform:x64","/resource:Main.xaml,Main.xaml","/reference:$wpf\WindowsBase.dll","/reference:$wpf\PresentationCore.dll","/reference:$wpf\PresentationFramework.dll","/reference:System.Xaml.dll","/reference:System.Drawing.dll","/reference:$out\Microsoft.Web.WebView2.Core.dll","/reference:$out\Microsoft.Web.WebView2.Wpf.dll","/reference:System.Web.Extensions.dll","/reference:System.Web.dll","/reference:$out\TagLibSharp.dll","/reference:$out\NAudio.dll","/reference:System.Net.Http.dll","/out:$out\Tape.exe")
if (Test-Path Tape.ico) {$opts += "/win32icon:Tape.ico"}
& "$framework\csc.exe" @opts Library.cs Import.cs Art.cs Player.cs Actions.cs Stats.cs Sound.cs Effects.cs Appearance.cs Selection.cs Sources.cs Catalog.cs Pending.cs Discovery.cs Lyrics.cs Karaoke.cs Shelf.cs
if($LASTEXITCODE -ne 0){exit 1}

