# Building PALA IADS Expansion 0.9.7

The four libraries use the installed Windows x64 version of Nuclear Option. The tested build is 27560655 (Cold Front 0.35.3), with BepInEx 5.4.23.6 and PowerShell 7. The lobby reports 0.35.

1. Install the game and BepInEx. Close the game before changing any plugin files.
2. Obtain the Microsoft.Net.Compilers.Toolset 4.14.0 NuGet package. Its .NET Framework compiler is `tasks/net472/csc.exe`.
3. From this project root, supply your own game directory and compiler paths.

```powershell
./tools/Build.ps1 -Game 'D:/Games/Nuclear Option' -Compiler 'D:/Tools/Microsoft.Net.Compilers.Toolset.4.14.0/tasks/net472/csc.exe'
```

The script reads local references and writes DLLs and a reference list to `build/`. It performs no downloads and leaves the installation alone.

| Output | Location inside the playable ZIP |
| --- | --- |
| Stormguard.dll | Stormguard/Stormguard.dll |
| T9K45.dll | T9K45/T9K45.dll |
| C75.Cargo.dll | Stormguard/C75.Cargo.dll |
| Pala.Sites.dll | Pala.Sites.dll |

Stormguard embeds the radial exhaust profile `src/Exhaust/Cone.bin`. Thunderclap references that assembly. Sites reads normal game objects and reconstructs its paths, ramps and buildings on load. The playable archive supplies the meshes, animations and textures under the two vehicle folders.

## Verify a build

Extract the playable archive to an empty folder and compare your outputs with its `FILES.json` using `Get-FileHash -Algorithm SHA256`. Source order, line endings, reference assemblies and compiler versions affect a binary comparison. For a local test, replace the four DLLs in the extracted folder with your outputs, then install that folder under BepInEx/plugins. Use one copy of each plugin.

The source archive records file sizes and hashes in `SOURCE_MANIFEST.json`. Neither inventory includes itself. The source contains the preserved pre-release motor settings as comments in [WardErPolicy.cs](src/Stormguard/WardErPolicy.cs) and [HeavyRound.cs](src/Stormguard/HeavyRound.cs).

This release targets 0.9.7. A complete install adds `_pala-iads-0.9.7` to the lobby version. If a component is missing or its version differs, the pack can append `-no45`, `-nocargo` or `-nosites`. A second player is required to verify remote play.

## Repeat the controller checks

From the extracted source root, use the same compiler as the build.

```powershell
$compiler = 'D:/Tools/Microsoft.Net.Compilers.Toolset.4.14.0/tasks/net472/csc.exe'
foreach ($name in 'Arc','Smoke','Policy','Net') {
    & "./tests/$name/Run.ps1" -Compiler $compiler
    if ($LASTEXITCODE) { throw "Failed suite $name" }
}
```

These tests compile the same game-independent policies used by the plugins. The flight scenarios and recording tools stay outside the mod. They run only in the separate private game copy.
