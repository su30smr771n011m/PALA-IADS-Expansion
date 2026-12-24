#requires -Version 7
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Game,
    [Parameter(Mandatory)][string]$Compiler,
    [string]$Output = (Join-Path (Split-Path $PSScriptRoot) 'build')
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$Compiler = (Resolve-Path -LiteralPath $Compiler).Path
$Game = (Resolve-Path -LiteralPath $Game).Path
$Output = [IO.Path]::GetFullPath($Output)
$managed = Join-Path $Game 'NuclearOption_Data/Managed'
$core = Join-Path $Game 'BepInEx/core'
$refs = @(Get-ChildItem -LiteralPath $managed -File -Filter '*.dll' | Sort-Object Name | ForEach-Object FullName)
$refs += @((Join-Path $core 'BepInEx.dll'), (Join-Path $core '0Harmony.dll'))
foreach ($ref in $refs) { if (!(Test-Path -LiteralPath $ref -PathType Leaf)) { throw "Missing reference $ref" } }
if (!(Test-Path "$managed/Assembly-CSharp.dll")) { throw 'Use the Nuclear Option game directory.' }
New-Item -ItemType Directory -Force -Path $Output | Out-Null
$rsp = Join-Path $Output 'references.rsp'
$refs | ForEach-Object { '/reference:"' + $_ + '"' } | Set-Content -LiteralPath $rsp -Encoding utf8NoBOM
foreach ($item in ([ordered]@{'Stormguard'='Stormguard.dll'; 'T9K45'='T9K45.dll'; 'Cargo'='C75.Cargo.dll'; 'Sites'='Pala.Sites.dll'}).GetEnumerator()) {
    $inputFiles = @(Get-ChildItem -LiteralPath "$root/src/$($item.Key)" -File -Filter '*.cs' | Sort-Object Name | ForEach-Object FullName)
    $target = Join-Path $Output $item.Value
    if (!$inputFiles.Count) { throw "Missing sources for $target" }
    $mapper = "$root=src"
    $extra = @()
    if ($item.Key -eq 'Stormguard') {
        $inputFiles += @(Get-ChildItem -LiteralPath "$root/src/Exhaust" -File -Filter '*.cs' | Sort-Object Name | ForEach-Object FullName)
        $extra = @("/resource:$root/src/Exhaust/Cone.bin,Pala.Visual.Cone.bin")
    } elseif ($item.Key -eq 'T9K45') {
        # Thunderclap already requires the Stormguard plugin. Keep one copy of the texture table.
        $extra = @("/reference:$Output/Stormguard.dll")
    } elseif ($item.Key -eq 'Sites') {
        # Match the order and logical source paths of the stand-alone Sites build.
        $mapper = "$root/src/Sites=Sites"
        $inputFiles = @('Catalog','Fit','Surfaces','SiteFinish','Placing','Editing','Architecture','Preview','Tracks','Viaduct','Fence','Cantonment','District','Stores','SiteDispatch','NextSites','SiteControls') |
            ForEach-Object { "$root/src/Sites/$_.cs" }
    }
    & $Compiler /nologo /target:library /noconfig /nostdlib+ /langversion:latest /nowarn:0649 /deterministic+ /optimize+ "/pathmap:$mapper" "/out:$target" "@$rsp" @extra @inputFiles
    if ($LASTEXITCODE) { throw "Compilation failed for $target" }
    Get-FileHash -LiteralPath $target -Algorithm SHA256
}
