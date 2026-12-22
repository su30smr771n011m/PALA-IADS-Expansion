# Mission editor guide

Use **PALA Sites** in Nuclear Option’s mission editor to place a battery in one click. To build around a ridge or an existing road, start with the smaller bays, posts and service areas.

## Place a site

1. In the mission editor, open **+ New** and choose a faction. Open **PALA Sites** below **Faction**. If the **Unit Type** list covers it, close that list first. Select **Stormguard pair** for a compact first try.
2. Aim at an open patch of dry ground. Scroll to turn the preview. An orange marker identifies the first unsuitable footprint. Move or turn the layout, or use smaller modules on uneven ground.
3. Click once. Hold **Shift** or enable **Place More** to repeat. **Esc** cancels the current preview. Normally a click leaves the new set selected.
4. Use **Center** rotation to turn the entire selection. **Local** turns each item in place. Complete, unmodified groups refit to suitable terrain on horizontal moves and duplication. Individual moves and vertical changes follow the native editor rules. If a group edit encounters bad ground a notice says the refit was skipped. Move the group back to clear ground.

## Choose the footprint

The three permanent sites include armed guard towers, accommodation, a kitchen, a canteen, offices and covered service areas. The **+** option adds Lookout and Static inside the original fence. The large site splits nine launchers across three loops, each with three bays and a local pallet.

| Choice | Saved objects | Reserve | Layout |
| --- | ---: | ---: | --- |
| RAM-97 permanent base | 162 | 34 t | About 299 × 328 m inside the perimeter. Allow another 38 m for the entrance. Four launchers, raised Turntable and Watchtower, Relay, Boltstrike-M and Thunderclap. One bunker, two pallets and a container. |
| RAM-97 permanent + | 167 | 34 t | Same footprint. From the gate, raised Lookout is beyond Relay on the left. Static sits on the right, short of Watchtower. |
| RAM-97 large base | 269 | 62 t | About 557 × 478 m plus 38 m at the entrance. Three launcher groups, two Turntables, Watchtower, Relay, raised Lookout, Static, Boltstrike-M and three Thunderclaps. Six guard towers, two bunkers, three pallets and two containers under cover. |
| RAM-97 field battery | 34 | 22 t | Turntable, four quad launchers, Watchtower, Relay, Boltstrike-M, Thunderclap, a covered container and two screened pallets. |
| RAM-97 section | 12 | 10 t | Turntable, two quad launchers and a screened container. |
| Stormguard battery | 24 | 16 t | Three launchers, Watchtower, Relay, a covered container and a pallet. |
| Stormguard pair | 10 | 10 t | Two launchers, a screened reserve pallet and an entrance. |

**Launcher group** adds one three-bay loop and a 10 t container. Put a friendly deployed Turntable or Lookout within 300 m of each new RAM-97 launcher. **Raised Lookout** includes a level deck and ramp. Leave room for deployment. Turn approach stubs toward one another where you combine modules.

Each item follows the ground under its own footprint. A gentle slope across the whole site can work even when the elevation change is considerable. A short sharp ridge under a single building can block placement. Trees, water and obstructions may rule out an approach. Try turning the preview to change which parts cross the slope.

The raised positions include a level deck on piers and an access ramp. The editor checks the ramp toe, the slope along the sides and the height of the soil under the piers. On a steep hillside, try turning the approach across the slope or use a ground-level post.

The permanent base uses the game's working ammunition bunker, including its standard storage and rearming components. The accommodation and office exteriors use stock scenery for their physical footprints. These rooms are scenery with no simulated interiors or staff. The service loop takes vehicles past the workshop. Narrow concrete walks connect the quarters and the canteen. The entrance uses the current map's dirt track when available, with the stock pad edge as a fallback.

## Ammunition and resupply

Reserves exclude rounds on the vehicles. A normal pallet holds 6 t, a container 10 t and a bunker 12 t. Pallets and containers reach stopped friendlies within 100 m. Bunkers reach 300 m. The game picks an eligible supply point and debits the stock. Nearby friendlies can draw from the same supply. Destroyed or depleted stores cannot supply more rounds.

The **Stormguard pair** shares a special 10 t pallet that uses the stock pallet model. Keep the generated name `PALA 07 42B Section reserve ammunition` (the number varies). The game uses its normal 6 t value if the tag is removed. A full 10 t reserve can issue 23 RAM-68 rounds if nothing else draws on it. The remaining 340 kg will not pay for another 420 kg round.

New sites use stationary stores. Previously saved sites keep their old trucks, pallets or empty positions. For extra capacity, use **Covered ammunition bay** or **Covered stores** for a 10 t container, **Munitions pallets** for two 6 t pallets, or **Field magazine** for a stockpile and a 10 t container. Choose the same faction as the vehicles. Save under a new name to retain the original mission.

A named site launcher can request a top-up after expending a quarter of its rack. The game handles the order, the stock debit and the reload. Another shot can delay readiness again. Manual orders and ordinary low-ammunition requests still work.

When a named site vehicle has an empty missile or gun station, keep it stopped on the ground. If its faction has a pending land rearm job for that vehicle and no local provider can pay for a round, the AI can offer a **PALA land resupply** load on its next eligible flight. A UH-90 Ibis carries a 6 t pallet and a VL-49 Tarantula carries a 10 t container. Each can service units within 100 m of the delivered cargo.

A delivery needs an operational base, a compatible spawn point, an AI slot and an available aircraft above faction reserves. Terrain, competing jobs, combat, stock and landing clearance can prevent delivery. The mod uses existing flight orders and leaves manual loadouts alone.

Earlier 144-piece permanent sites retain their original locations and names when reopened. To use the larger layout, place a new permanent base on clear ground.

## Save, edit and play

The mission saves its vehicles, scenery, cargo and buildings as game objects. Vehicles start on **Hold Position**. Guard towers are armed. The gate stays open. The accommodation and administration blocks have solid exteriors and no interiors.

Keep the generated **PALA** names on the base pieces you want linked. Names tie each approach, building exterior and footprint together. Changing a name to a non-site name releases that piece from the presentation. A renamed room shows its standard container shape. Restoring its exact name restores its exterior. Deleting the main entrance anchor removes its site's routes. The saved objects remain in place. Copying a complete site with the editor's duplicate action keeps links separate.

The perimeter uses the same material and two-sided construction as the substation in Inverno Highlands. Each section has a solid game wall collider, including across the small openings. The raised decks and ramps have physical surfaces. Keep the Sites plugin enabled and the platforms linked under their original names to maintain vehicle support.

Access paths follow the terrain. They leave the map and AI navigation unchanged. Small tufts of grass may remain near the verge. Use open ground and keep clear of trees, bridges and towns. The footprint checks are sampled and cannot guarantee clearance from every map prop or later manual edits.

Use the full pack to reopen missions. The vehicle plugins register the units. Sites supplies the platform surfaces, visible paths and building exteriors. This beta was tested in the editor and in local single-player missions.
