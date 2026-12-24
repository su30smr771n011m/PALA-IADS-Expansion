# Mission editor guide

## Place a site

1. Open **+ New**. Select the ninth tab, the white site icon on the right. Use **Unit Type** to select a preset. Try **[Field] [Small] Stormguard pair** first. Select the faction. **Contents** shows the vehicles and the total price from the active game definitions.
2. Aim at open, dry ground. A blocked placement shows an orange marker and a short reason. Turn the site, move it or try a smaller section to avoid a ridge, trees or water.
3. Scroll for the editor’s usual 15° step. Hold **Ctrl** while scrolling for 1° steps, or type an angle in **Heading** under **Position** and press Enter. Angle snapping takes precedence over the wheel steps.
4. Click once. Hold **Shift** or enable **Place More** to repeat. **Esc** cancels the preview. Choose any of the other eight tabs for the stock unit lists.
5. For an existing complete site, select **Group** and use the **R** tool around the group centre. Choose **Center** to rotate the whole group. **Local** rotates each member about its own pivot. Moving the entire group horizontally, rotating around its centre or duplicating it tries to refit each footprint. If you see **Terrain fit skipped**, move back to clear ground. Individual edits and vertical moves use the normal editor rules.

## Site presets in menu order

The reserves below exclude rounds loaded on the vehicles. The vehicle list covers the T9K family. The saved object count includes the buildings, stores and other placed pieces. The support post is intended to join other units.

| Unit Type | Objects | Reserve | T9K vehicles |
| --- | ---: | ---: | --- |
| [Field] [Small] Stormguard pair | 12 | 10 t | 2 × Stormguard |
| [Field] [Small] Stormguard and Thunderclap | 12 | 6 t | Stormguard, Thunderclap |
| [Field] [Small] Point defence section | 14 | 6 t | 2 × Thunderclap, Boltstrike-M |
| [Field] [Small] RAM-97 light section | 15 | 10 t | Quad Launcher, Thunderclap, Lookout |
| [Field] [Small] RAM-97 section | 14 | 10 t | 2 × Quad Launcher, Turntable |
| [Field] [Medium] Stormguard section | 19 | 10 t | 2 × Stormguard, 2 × Thunderclap, Relay |
| [Field] [Medium] Stormguard battery | 26 | 16 t | 3 × Stormguard, Watchtower, Relay |
| [Field] [Medium] RAM-97 defended section | 25 | 16 t | 2 × Quad Launcher, Turntable, 2 × Thunderclap, Relay |
| [Field] [Large] RAM-97 battery | 40 | 22 t | 4 × Quad Launcher, Turntable, 2 × Thunderclap, Boltstrike-M, Watchtower, Relay |
| [Field] [Large] Mixed battery | 35 | 26 t | 2 × Stormguard, 2 × Quad Launcher, Turntable, 2 × Thunderclap, Relay |
| [Permanent] [Medium] Stormguard base | 125 | 28 t | 3 × Stormguard, 2 × Thunderclap, Watchtower, Relay |
| [Permanent] [Large] RAM-97 base | 168 | 34 t | 4 × Quad Launcher, Turntable, 2 × Thunderclap, Boltstrike-M, Watchtower, Relay |
| [Permanent] [Large] RAM-97 base + | 173 | 34 t | 4 × Quad Launcher, Turntable, 2 × Thunderclap, Boltstrike-M, Watchtower, Relay, Lookout, Static |
| [Permanent] [Extra large] RAM-97 base | 277 | 62 t | 9 × Quad Launcher, 2 × Turntable, 4 × Thunderclap, Boltstrike-M, Watchtower, Relay, Lookout, Static |
| [Support] [Small] Radar post | 16 | 6 t | Thunderclap, Watchtower, Relay |

The four permanent sites include armed guard towers, accommodation, a kitchen, a canteen, offices and covered service areas. The **RAM-97 base +** adds Lookout and Static inside the same perimeter as the large RAM-97 base. The extra large base has three loops with three quad launchers each, four Thunderclaps and a Boltstrike-M. Allow extra room outside the perimeter for the entrance.

## Parts in menu order

Use parts to follow a ridge or an existing road. Align the access stubs when combining bays. The launcher group includes one three-bay loop and a 10 t container. A friendly deployed Turntable or Lookout is needed within 300 m of each RAM-97 launcher.

| Unit Type | Objects | Reserve |
| --- | ---: | ---: |
| [Part] RAM-97 bay | 2 | – |
| [Part] Turntable bay | 2 | – |
| [Part] Stormguard bay | 2 | – |
| [Part] Boltstrike-M bay | 2 | – |
| [Part] Thunderclap bay | 2 | – |
| [Part] Watchtower post | 3 | – |
| [Part] Relay post | 3 | – |
| [Part] Covered stores | 6 | 10 t |
| [Part] Gate and lane | 4 | – |
| [Part] Lookout post | 3 | – |
| [Part] Static post | 3 | – |
| [Part] Launcher group | 7 | 10 t |
| [Part] Canteen and kitchen | 2 | – |
| [Part] Administration | 2 | – |
| [Part] Guarded entrance | 6 | – |
| [Part] Perimeter fence | 4 | – |
| [Part] Barracks | 2 | – |
| [Part] Raised Watchtower | 2 | – |
| [Part] Raised Turntable | 2 | – |
| [Part] Raised Lookout | 2 | – |
| [Part] Munitions pallets | 3 | 12 t |
| [Part] Covered ammunition bay | 3 | 10 t |
| [Part] Field magazine | 5 | 10 t |

## Terrain and approaches

Each item follows the ground under its own footprint. A gentle slope across the whole site can work even when the elevation change is considerable. A short sharp ridge under a single building can block placement. Trees, water and obstructions may rule out an approach. Try turning the preview to change which parts cross the slope.

The raised positions include a level deck on piers and an access ramp. The editor checks the ramp toe, the slope along the sides and the height of the soil under the piers. On a steep hillside, try turning the approach across the slope or use a ground-level post.

The permanent base uses the game's working ammunition bunker, including its standard storage and rearming components. The accommodation and office exteriors use stock scenery for their physical footprints. These rooms are scenery with no simulated interiors or staff. The service loop takes vehicles past the workshop. Narrow concrete walks connect the quarters and the canteen. The entrance uses the current map's dirt track when available, with the stock pad edge as a fallback.

## Ammunition and resupply

Reserves exclude rounds on the vehicles. A normal pallet holds 6 t, a container 10 t and a bunker 12 t. Pallets and containers reach stopped friendlies within 100 m. Bunkers reach 300 m. The game picks an eligible supply point and debits the stock. Nearby friendlies can draw from the same supply. Destroyed or depleted stores cannot supply more rounds.

The **Stormguard pair** shares a special 10 t pallet that uses the stock pallet model. Keep the generated name `PALA 07 42B C Section reserve ammunition` (the number varies). The game uses its normal 6 t value if the tag is removed. A full 10 t reserve can issue 23 RAM-68 rounds if nothing else draws on it. The remaining 340 kg will not pay for another 420 kg round.

New sites use stationary stores. Previously saved sites keep their old trucks, pallets or empty positions. For extra capacity, use **Covered ammunition bay** or **Covered stores** for a 10 t container, **Munitions pallets** for two 6 t pallets, or **Field magazine** for a stockpile and a 10 t container. Choose the same faction as the vehicles. Save under a new name to retain the original mission.

A named site launcher can request a top-up after expending a quarter of its rack. The game handles the order, the stock debit and the reload. Another shot can delay readiness again. Manual orders and ordinary low-ammunition requests still work.

When a named site vehicle has an empty missile or gun station, keep it stopped on the ground. If its faction has a pending land rearm job for that vehicle and no local provider can pay for a round, the AI can offer a **PALA land resupply** load on its next eligible flight. A UH-90 Ibis carries a 6 t pallet and a VL-49 Tarantula carries a 10 t container. Each can service units within 100 m of the delivered cargo.

A delivery needs an operational base, a compatible spawn point, an AI slot and an available aircraft above faction reserves. Terrain, competing jobs, combat, stock and landing clearance can prevent delivery. The mod uses existing flight orders and leaves manual loadouts alone.

Earlier missions keep their existing positions, stores, roads and piece names. The menu creates C-edition sites. For example, `PALA 07 42B C Section reserve ammunition` identifies a single piece of the seventh group. The menu titles are for display only. Unmarked and B-edition groups reopen using their original layouts. To use a revised edition, place a new site on clear ground.

## Save, edit and play

The mission saves its vehicles, scenery, cargo and buildings as game objects. Vehicles start on **Hold Position**. Guard towers are armed. The gate stays open. The accommodation and administration blocks have solid exteriors and no interiors.

Keep the generated **PALA** names on the base pieces you want linked. Names tie each approach, building exterior and footprint together. Changing a name to a non-site name releases that piece from the presentation. A renamed room shows its standard container shape. Restoring its exact name restores its exterior. Deleting the main entrance anchor removes its site's routes. The saved objects remain in place. Copying a complete site with the editor's duplicate action keeps links separate.

The perimeter uses the same material and two-sided construction as the substation in Inverno Highlands. Each section has a solid game wall collider, including across the small openings. The raised decks and ramps have physical surfaces. Keep the Sites plugin enabled and the platforms linked under their original names to maintain vehicle support.

Access paths follow the terrain. They leave the map and AI navigation unchanged. Small tufts of grass may remain near the verge. Use open ground and keep clear of trees, bridges and towns. The footprint checks are sampled and cannot guarantee clearance from every map prop or later manual edits.

Use the full pack to reopen missions. The vehicle plugins register the units. Sites supplies the platform surfaces, visible paths and building exteriors. This beta was tested in the editor and in local single-player missions.
