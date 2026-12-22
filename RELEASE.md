# PALA IADS Expansion 0.9.1

First public beta for Nuclear Option 0.35.3 on Windows x64. Intended for local single-player missions.

## In this release

- Place a Stormguard pair, a field battery or a permanent RAM-97 site in the mission editor. The largest layout has three launcher groups, three Thunderclaps and a 62 tonne reserve. Individual bays and support posts can follow uneven ground.
- Nine T9K vehicles add local search, shorter-range low-altitude coverage, command, jamming and overlapping defences. A separate green T9K41 keeps the original tan version available.
- RAM-97 uses external radar support. Turntable and Lookout can each guide it. A common Relay lets the site transfer support if the other radar has a valid observation and a free channel.
- Stormguard's RAM-68 can coast through a lost contact and pick up its original target again. The RAM-57 uses command guidance. A confirmed damaging hit briefly holds another automatic missile shot against that aircraft.
- All four launches use continuous smoke, fading exhaust and lingering ground effects. RAM-97 leaves the canister before ignition. Wrecks and damaged pads retain their orientation and visible wear as the camera pulls away.
- Stock ammunition pallets, containers and bunkers have finite reserves. The included C-75 plugin raises the standard cargo limit to 160 tonnes for all loads.

## Tested in game

Saved and reloaded site groups, opened earlier layouts, watched ammunition run down and observed a transport deliver supplies to a depleted gun vehicle. Radar checks included an isolated Lookout, loss of support, a handoff with Relay and a control without Relay. In one seven-weapon raid the large site stopped all seven with seven shots. This example does not predict survival in other missions.

## Limits

Transport availability and flight path depend on the mission and the game's AI. In one test the transport climbed away without delivering. Make sure sites have accessible stock. Check the editor preview for steep gradients, trees and buildings before saving. Paths are visual and leave AI navigation unchanged. Multiplayer has not been tested.

Requires BepInEx 5.4.23.6. Remove older standalone versions and VKS Ground Defence before installing. Back up missions before changing versions. See SITES.md for the editor controls and PROVENANCE.md for credits and AI disclosure.
