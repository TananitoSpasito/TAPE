$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$temp = Join-Path ([IO.Path]::GetTempPath()) ('tape-'+[Guid]::NewGuid())
New-Item -Type Directory -Path $temp | Out-Null
function Get-TapeFile($url,$dest,$sha) {
    Write-Host "Downloading $url"
    $ProgressPreference='SilentlyContinue'
    Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $dest
    if ((Get-FileHash -LiteralPath $dest -Algorithm SHA256).Hash -ne $sha) { throw 'Invalid SHA256' }
}
$tools=Join-Path $PSScriptRoot 'tools'
Get-TapeFile 'https://github.com/yt-dlp/yt-dlp/releases/download/2026.12.12/yt-dlp.exe' "$temp\yt-dlp.exe" '4ecf269cf8d492df9a1e5c8b52658a2b531bb18cb7739045229707fa3d8c76b6'
Copy-Item "$temp\yt-dlp.exe" $tools -Force
Get-TapeFile 'https://github.com/BtbN/FFmpeg-Builds/releases/download/autobuild-2026-12-25-12-42/ffmpeg-N-130772-g8f210b5753-win64-lgpl-shared.zip' "$temp\media.zip" 'f9e42d2432040ad050c1eb565795d9cba1d263a0a523c2ab7e1b394cd6ed102a'
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::ExtractToDirectory("$temp\media.zip","$temp\ffmpeg")
$ff=(Get-ChildItem "$temp\ffmpeg" -Filter ffmpeg.exe -Recurse|Select-Object -First 1).Directory
if (!$ff) {throw 'ffmpeg.exe not found'}
New-Item -Type Directory -Path "$tools\media" -Force|Out-Null
Copy-Item "$($ff.FullName)\*" "$tools\media" -Force
Copy-Item "$($ff.Parent.FullName)\LICENSE.txt" "$tools\media" -Force
Write-Host 'TAPE tools installed. Restart TAPE.'
