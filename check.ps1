# Synthetic controls only. No keystrokes or clicks are sent to Windows.
param([switch]$Overlay)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$tests = 'InputCheck','StateCheck','Timing'
if ($Overlay) { $tests += 'OverlayCheck' }
$dir = Join-Path ([IO.Path]::GetTempPath()) ('KafkaChecks-' + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $dir
Push-Location -LiteralPath $PSScriptRoot
try {
    $images = 'head','blink','tail','body','arm' | ForEach-Object { "/resource:assets/$_.png,$_.png" }
    foreach ($test in $tests) {
        $exe = Join-Path $dir "$test.exe"
        & $compiler /nologo /optimize+ /platform:x64 "/main:$test" "/out:$exe" @images Motion.cs Art.cs Coat.cs Feedback.cs Eyelids.cs GameInput.cs Native.cs ModeControl.cs Overlay.cs PetApp.cs "$test.cs"
        if ($LASTEXITCODE -ne 0) { throw "$test failed to build" }
        if ($test -eq 'OverlayCheck') { & $exe --fullscreen } else { & $exe }
        if ($LASTEXITCODE -ne 0) { throw "$test failed" }
    }
} finally {
    Pop-Location
    foreach ($test in $tests) {
        $file = Join-Path $dir "$test.exe"
        if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file }
    }
    if (!(Get-ChildItem -LiteralPath $dir -Force)) { Remove-Item -LiteralPath $dir }
}
