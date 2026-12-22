# Run in PowerShell 7 after building the three solutions in Release mode.
[CmdletBinding()]
param([string]$WixBin)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
& "$PSScriptRoot\Build-Tray.ps1" -Configuration Release
$work = Join-Path ([IO.Path]::GetTempPath()) ('DmtSetup-' + [guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $work
if (!$WixBin) {
    $package = Join-Path $work 'wix.3.14.1.nupkg'
    Invoke-WebRequest 'https://api.nuget.org/v3-flatcontainer/wix/3.14.1/wix.3.14.1.nupkg' -OutFile $package
    if ((Get-FileHash -LiteralPath $package).Hash -ne '15D50463C73DCE31FBEA5440AC33AF47E92D54D4188166D207E9E39577B8FE0F') {
        throw 'Unexpected WiX package checksum.'
    }
    [IO.Compression.ZipFile]::ExtractToDirectory($package, "$work\wix")
    $WixBin = "$work\wix\tools"
}
$WixBin = (Resolve-Path -LiteralPath $WixBin).Path
Push-Location -LiteralPath $root
try {
    $version = [version](Get-Item -LiteralPath 'DMT\DMT\bin\Release\DMT.exe').VersionInfo.FileVersion
    $name = 'DualMonitorTools-' + $version.ToString(3)
    $null = New-Item -ItemType Directory -Force -Path 'dist'
    $text = Get-Content -LiteralPath 'COPYING.txt' -Raw
    $escaped = $text.Replace('\', '\\').Replace('{', '\{').Replace('}', '\}') -replace '\r?\n', '\par '
    Set-Content -LiteralPath "$work\License.rtf" -Value ('{\rtf1\ansi\fs18 ' + $escaped + '}') -Encoding ascii
    $extensions = @('-ext', "$WixBin\WixNetFxExtension.dll", '-ext', "$WixBin\WixUtilExtension.dll", '-ext', "$WixBin\WixUIExtension.dll")
    & "$WixBin\candle.exe" -nologo @extensions "-dVersion=$version" "-dLicense=$work\License.rtf" -out "$work\setup.wixobj" 'installer\DualMonitorTools.wxs'
    if ($LASTEXITCODE) { throw 'WiX compilation failed.' }
    & "$WixBin\light.exe" -nologo @extensions -cultures:en-us -spdb -out "dist\$name.msi" "$work\setup.wixobj"
    if ($LASTEXITCODE) { throw 'WiX linking or validation failed.' }
    Get-Item -LiteralPath "dist\$name.msi"
}
finally {
    Pop-Location
}
