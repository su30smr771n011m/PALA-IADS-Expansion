#requires -Version 7
param([Parameter(Mandatory)][string]$Compiler)
$ErrorActionPreference = 'Stop'
$src = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../src'))
$out = Join-Path ([IO.Path]::GetTempPath()) "pala-policy-$PID.exe"
try {
    $files = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | Sort-Object Name | ForEach-Object FullName)
    $files += @("$src/Stormguard/BalanceRules.cs", "$src/Stormguard/WardErPolicy.cs", "$src/Stormguard/HeavyRecovery.cs", "$src/T9K45/ClearancePolicy.cs", "$src/Stormguard/StockMeter.cs", "$src/Stormguard/HeavyCurve.cs", "$src/T9K45/CommandCurve.cs")
    & $Compiler /nologo /langversion:latest /optimize+ /r:System.Numerics.dll "/out:$out" @files
    if ($LASTEXITCODE) { throw 'Policy test did not compile' }
    & $out
    if ($LASTEXITCODE) { throw 'Policy test failed' }
} finally { Remove-Item -LiteralPath $out -ErrorAction SilentlyContinue }
