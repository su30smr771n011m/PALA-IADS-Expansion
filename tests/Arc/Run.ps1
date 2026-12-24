#requires -Version 7
param([Parameter(Mandatory)][string]$Compiler)
$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot '../../src/Stormguard'
$out = Join-Path ([IO.Path]::GetTempPath()) "pala-arc-$PID.exe"
try {
    & $Compiler /nologo /langversion:latest /optimize+ /r:System.Numerics.dll "/out:$out" "$PSScriptRoot/ArcTest.cs" "$src/WardErArc.cs" "$src/WardErPolicy.cs"
    if ($LASTEXITCODE) { throw 'Arc test did not compile' }
    & $out
    exit $LASTEXITCODE
} finally { Remove-Item -LiteralPath $out -ErrorAction SilentlyContinue }
