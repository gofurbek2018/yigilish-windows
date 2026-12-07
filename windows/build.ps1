param(
    [string]$SigningThumbprint,
    [string]$SignToolPath,
    [string]$TimestampUrl = 'http://timestamp.digicert.com'
)

$ErrorActionPreference = 'Stop'
$appVersion = '1.5.0'
$version = '1.0.3856.49'
$cache = Join-Path $env:TEMP "Yigilish-WebView2-$version"
$sdk = Join-Path $cache 'sdk'
$lib = Join-Path $sdk 'lib/net462'
$core = Join-Path $lib 'Microsoft.Web.WebView2.Core.dll'
$forms = Join-Path $lib 'Microsoft.Web.WebView2.WinForms.dll'

if (!(Test-Path -LiteralPath $core)) {
    New-Item -ItemType Directory -Force -Path $cache | Out-Null
    $package = Join-Path $cache 'sdk.zip'
    $url = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg"
    Invoke-WebRequest -Uri $url -OutFile $package
    Expand-Archive -LiteralPath $package -DestinationPath $sdk -Force
}

$release = Join-Path $PSScriptRoot 'release/Yigilish'
New-Item -ItemType Directory -Force -Path $release | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$source = Join-Path $PSScriptRoot 'Yigilish.cs'
$style = Join-Path $PSScriptRoot 'DesktopStyle.cs'
$cover = Join-Path $PSScriptRoot '../meeting-cover.jpg'
$exe = Join-Path $release 'Yigilish.exe'
$icon = Join-Path $PSScriptRoot 'Yigilish.ico'
$manifest = Join-Path $PSScriptRoot 'app.manifest'
& $compiler /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ "/out:$exe" "/win32manifest:$manifest" "/win32icon:$icon" "/resource:$cover,cover.jpg" "/reference:$core" "/reference:$forms" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll $source $style
if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)." }

Copy-Item -LiteralPath $core, $forms, (Join-Path $sdk 'runtimes/win-x64/native/WebView2Loader.dll'), (Join-Path $sdk 'LICENSE.txt'), (Join-Path $sdk 'NOTICE.txt') -Destination $release -Force
foreach ($dependency in Get-ChildItem -LiteralPath $release -Filter '*.dll') {
    $signature = Get-AuthenticodeSignature -LiteralPath $dependency.FullName
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation') {
        throw "Invalid Microsoft signature: $($dependency.Name)"
    }
}

function Sign-ReleaseFile([string]$File) {
    if (!$SigningThumbprint) { return }
    & $SignToolPath sign /sha1 $SigningThumbprint /fd SHA256 /tr $TimestampUrl /td SHA256 $File
    if ($LASTEXITCODE -ne 0 -or (Get-AuthenticodeSignature -LiteralPath $File).Status -ne 'Valid') {
        throw "Authenticode verification failed: $File"
    }
}

if ($SigningThumbprint -and !$SignToolPath) {
    $SignToolPath = (Get-Command signtool.exe -ErrorAction Stop).Source
}
Sign-ReleaseFile $exe

$zip = Join-Path $PSScriptRoot 'release/Yigilish-Windows-x64.zip'
Compress-Archive -Path $release -DestinationPath $zip -Force

$wix = Join-Path $env:TEMP 'Yigilish-WiX-3.14.1'
$wixArchive = Join-Path $wix 'wix.zip'
$wixBin = Join-Path $wix 'bin'
$candle = Join-Path $wixBin 'candle.exe'
$light = Join-Path $wixBin 'light.exe'
if (!(Test-Path -LiteralPath $candle) -or !(Test-Path -LiteralPath $light)) {
    New-Item -ItemType Directory -Force $wix | Out-Null
    Invoke-WebRequest -Uri 'https://github.com/wixtoolset/wix3/releases/download/wix3141rtm/wix314-binaries.zip' -OutFile $wixArchive
    if ((Get-FileHash -LiteralPath $wixArchive).Hash -ne '6AC824E1642D6F7277D0ED7EA09411A508F6116BA6FAE0AA5F2C7DAA2FF43D31') {
        throw 'WiX release hash mismatch.'
    }
    Expand-Archive -LiteralPath $wixArchive -DestinationPath $wixBin -Force
}

$setup = Join-Path $PSScriptRoot 'release/YigilishSetup.msi'
$wixSource = Join-Path $PSScriptRoot 'Yigilish.wxs'
$wixObject = Join-Path $wix 'Yigilish.wixobj'
& $candle -nologo -arch x64 "-dAppVersion=$appVersion" "-dAppIcon=$icon" "-dPayload=$release" -out $wixObject $wixSource
if ($LASTEXITCODE -ne 0) { throw "MSI compilation failed ($LASTEXITCODE)." }
& $light -nologo -spdb -ext WixUIExtension -out $setup $wixObject
if ($LASTEXITCODE -ne 0) { throw "MSI packaging failed ($LASTEXITCODE)." }
Sign-ReleaseFile $setup

$hashFile = Join-Path $PSScriptRoot 'release/Yigilish-SHA256.txt'
@($setup, $zip) | ForEach-Object { '{0}  {1}' -f (Get-FileHash -LiteralPath $_).Hash.ToLowerInvariant(), (Split-Path $_ -Leaf) } |
    Set-Content -Encoding ascii -LiteralPath $hashFile
Write-Output $setup
