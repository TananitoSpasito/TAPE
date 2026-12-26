$cache=New-Item -ItemType Directory -Force "$PSScriptRoot\..\engine"
function Get-TapeDependency($name,$url,$hash){
 $f=Join-Path $cache.FullName $name
 if(!(Test-Path $f)){Invoke-WebRequest -Uri $url -OutFile $f}
 if((Get-FileHash $f).Hash -ne $hash){throw "Unexpected SHA256 for $name"}
 return $f
}
$aar=Get-TapeDependency "lib.aar" "https://repo.maven.apache.org/maven2/io/github/junkfood02/youtubedl-android/library/0.18.1/library-0.18.1.aar" "579B5FB480892B1ABC2B218C2089699D52759CC8D7BA256BF876453F0365FAEF"
$yt=Get-TapeDependency "yt-dlp" "https://github.com/yt-dlp/yt-dlp/releases/download/2026.12.12/yt-dlp" "64DC23FCD1838B1C085D20B4E60C63ADD7D8847F93348F58F28DC91DDF9A07CF"
$payload=New-Item -ItemType Directory -Force "$dest\payload"
New-Item -ItemType Directory -Force "$payload\assets" | Out-Null
Copy-Item $yt "$payload\assets\yt-dlp" -Force
$a=[IO.Compression.ZipFile]::OpenRead($aar)
try{
 foreach($e in $a.Entries){
  if($e.FullName -match '^jni/(arm64-v8a|armeabi-v7a|x86_64|x86)/(libpython.so|libpython.zip.so|libqjs.so)$'){
   $lib=New-Item -ItemType Directory -Force "$payload\lib\$($Matches[1])"
   [IO.Compression.ZipFileExtensions]::ExtractToFile($e,"$lib\$($Matches[2])",$true)
  }
 }
}finally{$a.Dispose()}
& "$jdk\bin\jar.exe" uf "$dest\base.apk" -C $payload.FullName lib -C $payload.FullName assets
Check-Step
