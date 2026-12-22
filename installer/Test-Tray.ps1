# Run the Rust suite in a standalone Windows XAML host, without contacting Explorer.
$ErrorActionPreference = 'Stop'
$crate = Join-Path (Split-Path -Parent $PSScriptRoot) 'DMT\DmtTray\Cargo.toml'
$artifacts = & cargo test --manifest-path $crate --release --locked --lib --no-run --message-format=json
if ($LASTEXITCODE) { throw 'Could not compile tray tests.' }
$test = $artifacts | ConvertFrom-Json | Where-Object { $_.reason -eq 'compiler-artifact' -and $_.executable -and $_.profile.test }
if (@($test).Count -ne 1) { throw 'Expected one native test executable.' }

# SxS caches activation contexts, so put the manifest in place before the first launch.
$dir = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ("DmtXaml-" + [guid]::NewGuid().ToString('N')))
$exe = Join-Path $dir.FullName 'DmtTrayTests.exe'
try {
    Copy-Item -LiteralPath "$PSScriptRoot\TrayTests.manifest" -Destination "$exe.manifest"
    Copy-Item -LiteralPath $test.executable -Destination $exe
    if ((& rustc -vV) -match '^host: .*msvc$') {
        & mt.exe -nologo -manifest "$exe.manifest" "-outputresource:$exe;#1"
        if ($LASTEXITCODE) { throw 'Could not embed the XAML manifest.' }
    }
    & $exe --include-ignored
    if ($LASTEXITCODE) { throw 'Tray tests failed.' }
}
finally {
    Remove-Item -LiteralPath $exe, "$exe.manifest" -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $dir.FullName -ErrorAction SilentlyContinue
}
