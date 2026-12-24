#requires -Version 7
param([Parameter(Mandatory)][string]$Compiler)
$ErrorActionPreference = 'Stop'
$src = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../src'))
$out = Join-Path ([IO.Path]::GetTempPath()) "pala-smoke-$PID.exe"
try {
    $files = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | Sort-Object Name | ForEach-Object FullName)
    $files += @("$src/Exhaust/SmokeProfile.cs")
    & $Compiler /nologo /langversion:latest /optimize+ /r:System.Numerics.dll "/out:$out" @files
    if ($LASTEXITCODE) { throw 'Smoke test did not compile' }
    & $out
    if ($LASTEXITCODE) { throw 'Smoke test failed' }
} finally { Remove-Item -LiteralPath $out -ErrorAction SilentlyContinue }
