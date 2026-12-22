# Build the x64 XAML diagnostics extension next to the WinForms executable.
[CmdletBinding()]
param([ValidateSet('Debug', 'Release')][string]$Configuration = 'Release')

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$crate = Join-Path $root 'DMT\DmtTray'
$hostInfo = & rustc -vV
if ($LASTEXITCODE -or !($hostInfo -match '^host: x86_64-pc-windows-(msvc|gnu)$')) {
    throw 'DmtTray requires a Windows x64 Rust toolchain.'
}
if (!(Test-Path -LiteralPath "$env:WINDIR\System32\WinMetadata\Windows.UI.Xaml.winmd")) {
    throw 'The Windows XAML metadata required to build DmtTray is missing.'
}
$target = if ($env:CARGO_TARGET_DIR) { [IO.Path]::GetFullPath($env:CARGO_TARGET_DIR) } else { Join-Path $crate 'target' }
& cargo build --locked --lib --release --manifest-path "$crate\Cargo.toml" --target-dir $target
if ($LASTEXITCODE) { throw 'DmtTray build failed.' }
$output = Join-Path $root "DMT\DMT\bin\$Configuration"
$null = New-Item -ItemType Directory -Force -Path $output
Copy-Item -LiteralPath "$target\release\DmtTray.dll" -Destination $output -Force
