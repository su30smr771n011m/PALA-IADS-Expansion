#requires -Version 7
param([Parameter(Mandatory)][string]$Compiler)
$ErrorActionPreference = 'Stop'
$src = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../src'))
$out = Join-Path ([IO.Path]::GetTempPath()) "pala-net-$PID.exe"
try {
    $files = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | Sort-Object Name | ForEach-Object FullName)
    $files += @("$src/Stormguard/Roster.cs")
    & $Compiler /nologo /langversion:latest /optimize+ /r:System.Numerics.dll "/out:$out" @files
    if ($LASTEXITCODE) { throw 'Net test did not compile' }
    & $out
    if ($LASTEXITCODE) { throw 'Net test failed' }
} finally { Remove-Item -LiteralPath $out -ErrorAction SilentlyContinue }
