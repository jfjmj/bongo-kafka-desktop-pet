param([string]$Output = (Join-Path $PSScriptRoot 'Bongo Kafka.exe'))
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
Push-Location -LiteralPath $PSScriptRoot
try {
    $images = 'head','blink','tail','body','arm' | ForEach-Object { "/resource:assets/$_.png,$_.png" }
    & $compiler /nologo /optimize+ /target:winexe /platform:x64 /win32icon:assets/kafka.ico "/out:$Output" @images Motion.cs Art.cs Coat.cs Feedback.cs Eyelids.cs GameInput.cs Native.cs ModeControl.cs Overlay.cs PetApp.cs
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
} finally {
    Pop-Location
}
