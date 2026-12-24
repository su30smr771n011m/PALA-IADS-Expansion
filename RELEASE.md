# PALA IADS Expansion 0.9.7

Single-player beta for Nuclear Option 0.35.3, Windows x64 and BepInEx 5.4.23.6. Multiplayer has not been tested with a second player.

## Changes since 0.9.6

- Stormguard used to start an idle sweep after assigning its second missile. It can now keep watching its own reported contact until RAM-68 takes over. A new target, manual control, movement or loss of the report takes priority.
- RAM-68 now rolls over according to distance across the map, the reported course and height, its speed and the time left in flight. This addresses high arcs that used to persist almost directly above the target.
- RAM-97 adjusts its climb and lead as the reported course changes. The original cold launch, final approach and illumination rules still apply.
- Thunderclap adjusts the command marker for RAM-57 on longer crossing shots. It reduces this adjustment when the aircraft turns sharply or the track is interrupted. Close shots, the guns and defence against incoming weapons keep the previous response.
- The launch ranges, motors, drag, turn limits, fuses and countermeasure rules are unchanged. A connected link can still carry an old report. The aircraft can still defeat a lock, and reacquisition requires a valid observation.

## Earlier changes in 0.9.6

- The ninth **+ New** tab uses the stock **Unit Type** field. Choose from 15 complete sites and 23 parts. Previous missions keep their saved layouts. See [the site guide](SITES.md) for the list in menu order.
- Set **Heading** directly or use **Ctrl + wheel** for 1° steps. Snapping follows the editor. Complete groups retain their centre on sloping ground. Blocked previews show the reason beside the marked footprint.
- RAM-97 and RAM-57 use the stock RAM-45 countermeasure threshold. Jam strength, range, chaff angle and repeated releases matter. PALA keeps the last report during an interruption and requires a fresh return to resume. Long interference no longer restarts RAM-97’s four-second channel reservation.
- A matching client has up to 30 seconds to finish the join check. A known mismatch still fails immediately.

## In a mission

- Stormguard waits four seconds between shots. RAM-68 takes a shallower path at close range. It turns toward the calculated climb angle, then returns to the existing homing controller for the last approach.
- At less than 10 m above the surface, RAM-68 loses updates and follows its last prediction. Its own radar can pick up the original target again. Losing the aircraft or passing the prediction ends the flight.
- Watchtower reports every four seconds and can cue a Stormguard launch. The missile gets a 500 m uncertainty until it has a better report or its own lock. Near the surface a normal link carries up to 150 m of error. Watchtower cannot provide illumination.
- Turntable and Lookout can guide RAM-97. A nearby Relay permits transfer of illumination. When a signal is lost the missile coasts. A missed scan adds no fixed delay. It can change to another aircraft once, with a narrow angle limit before final approach.
- Thunderclap uses radar to guide RAM-57. Beam-on chaff or a successful jam can break the link. The missile can pick up a fresh report of the same target and cancels if the aircraft dies. The guns retain their optical sight. Both weapons check for friendlies within 5 m of the firing line, out to 500 m past the target.
- A launcher normally commits up to two missiles per aircraft. A deployed Relay lets nearby launchers share this count. Boltstrike-M guides within 60° to either side of its panel.
- RAM-57, RAM-68 and RAM-97 retain the higher air resistance introduced in 0.9.5. RAM-45M keeps its previous flight model.

## Effects and multiplayer

The four missiles use stock smoke materials. Fresh smoke moves back from the nozzle, spreads out and fades. The rear cloud lasts about twelve seconds. The trail thins through burnout and leaves a faint six-second trace during glide. RAM-68 gets a small increase in flame brightness.

Host and guest compare the pack version, unit list and network identities before entering a mission. Joining during a map change waits for that check. The host sends Turntable heading changes up to five times a second. Local tests use simulated peers. Verify joining, mismatches, late arrivals, host changes of map and visual agreement with a real second player.

## Installation and existing missions

Install only one copy. Disable older standalone versions and VKS Ground Defence. Back up missions before changing versions. See SITES.md for placement, terrain and resupply limits. The C-75 plugin stays at 1.0.0 and still raises the hold limit to 160 tonnes for all loads. See PROVENANCE.md for credits and AI disclosure.
