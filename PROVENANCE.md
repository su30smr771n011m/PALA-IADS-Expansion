# Credits and development

PALA IADS Expansion is an independent Nuclear Option mod from RValeWorks. Its vehicle integration and artwork loader originated in the author's Ground Defence and Resolute projects. The pack keeps older internal identifiers for saved missions.

## Software

- [Stormguard](src/Stormguard) registers the T9K family and builds the extended chassis from the installed Boltstrike. The green paint is applied in memory to a separate colour map.
- [Thunderclap](src/T9K45) adds the T9K45, its twin guns and RAM-57. [Cargo](src/Cargo) handles C-75 carriage and supply alongside the vehicle plugins.
- [Exhaust](src/Exhaust) adapts the author's AAM-30 flame profiles and Resolute rendering code. The [original MIT notice](src/Exhaust/LICENSE.Resolute.txt) is included. The package does not require either mod.
- [Sites](src/Sites) adds the editor catalogue, terrain checks, roads, buildings and supply integration. It references native scene objects, textures, prefabs, ammunition stores and local transport orders at runtime.

## Art and game content

The playable archive includes PALA vehicle and missile artwork, articulation data and effects profiles. The base game supplies its chassis, track surfaces, systems, sounds, scenery and effect references on the player's machine. The pictures in this repository are screenshots of the mod running in Nuclear Option.

Nuclear Option belongs to Shockfront Studios. BepInEx, Harmony and Unity belong to their respective authors. The package excludes their libraries. See the [license scope](LICENSING.md) and [artwork rights](ASSET_RIGHTS.md).

## AI assistance

The author directed the designs and reviewed gameplay and visual tests. Generative and agentic AI contributed substantially to the models, textures, integration code, build tooling, tests and documentation. The NOMNOM submission declares AI assistance.
