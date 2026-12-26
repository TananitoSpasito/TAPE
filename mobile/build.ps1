$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
$jdk=(Get-ChildItem ..\android\jdk -Directory|Select-Object -First 1).FullName
$bin=(Get-ChildItem ..\android\build-tools -Directory|Select-Object -First 1).FullName
$framework=(Resolve-Path ..\android\platforms\android-35\android.jar).Path
$dest=(New-Item -ItemType Directory -Force ..\apkbuild).FullName
$classes=(New-Item -ItemType Directory -Force "$dest\classes").FullName
$keys=(New-Item -ItemType Directory -Force ..\android-signing).FullName
function Check-Step {if($LASTEXITCODE -ne 0){throw "Failed $LASTEXITCODE"}}
& "$bin\aapt2.exe" compile --dir res -o "$dest\res.zip"; Check-Step
& "$bin\aapt2.exe" link -I $framework --manifest AndroidManifest.xml -A assets --java $dest -o "$dest\base.apk" "$dest\res.zip"; Check-Step
$files=(Get-ChildItem -Filter *.java).FullName
& "$jdk\bin\javac.exe" -encoding UTF-8 --release 8 -classpath $framework -d $classes "$dest\app\tape\mobile\R.java" @files; Check-Step
& "$jdk\bin\jar.exe" cf "$dest\app.jar" -C $classes .; Check-Step
& "$jdk\bin\java.exe" -cp "$bin\lib\d8.jar" com.android.tools.r8.D8 --release --min-api 26 --lib $framework --output $dest "$dest\app.jar"; Check-Step
& "$jdk\bin\jar.exe" uf "$dest\base.apk" -C $dest classes.dex; Check-Step
. "$PSScriptRoot\runtime.ps1"
& "$bin\zipalign.exe" -f 4 "$dest\base.apk" "$dest\aligned.apk"; Check-Step
if(!(Test-Path "$keys\signing.p12")){
 $pass=[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
 Set-Content -LiteralPath "$keys\pass" -Value $pass -Encoding ascii
 & "$jdk\bin\keytool.exe" -genkeypair -keystore "$keys\signing.p12" -alias tape -keyalg RSA -keysize 3072 -validity 15000 -storepass:file "$keys\pass" -dname "CN=TAPE Android"; Check-Step
}
& "$jdk\bin\java.exe" -jar "$bin\lib\apksigner.jar" sign --ks "$keys\signing.p12" --ks-pass "file:$keys\pass" --v4-signing-enabled false --out "$dest\TAPE.apk" "$dest\aligned.apk"; Check-Step
& "$jdk\bin\java.exe" -jar "$bin\lib\apksigner.jar" verify --verbose "$dest\TAPE.apk"; Check-Step


