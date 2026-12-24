# PALA IADS Expansion

**0.9.7 · Single-player beta · Nuclear Option 0.35.3 · Windows x64**

Place a complete air defence site in one click, or build one bay at a time along the contours of a ridge. PALA adds nine T9K vehicles, four missiles, local fire control and finite supplies to Nuclear Option.

![A large RAM-97 site with three launcher courts during a raid](media/district.png)

[0.9.7 changes](RELEASE.md) · [Mission editor guide](SITES.md) · [Build from source](BUILD.md)

[Download PALA IADS Expansion 0.9.7](https://github.com/su30smr771n011m/PALA-IADS-Expansion/releases/download/v0.9.7/PALA_IADS_Expansion.zip) or update through NOMM once the new version is listed. Multiplayer has not been tested with a second player.

## First mission

1. Close the game. Install BepInEx 5.4.23.6. Disable VKS Ground Defence and older standalone copies of Stormguard, Thunderclap, Sites or C-75 cargo. Move backups outside the plugins folder.
2. Extract the playable ZIP into `BepInEx/plugins/com.rvaleworks.pala.iads/`. Keep the two vehicle folders and the Sites library together. If using a mod manager, use one installation method.
3. In the mission editor, open **+ New**, choose the white site icon on the ninth tab and select a faction. The usual **Unit Type** list now shows 15 sites and 23 parts.
4. Start with **[Field] [Small] Stormguard pair** on open ground. Turn the preview with the wheel, Ctrl + wheel or **Heading**. Click once to place. Press **Esc** to cancel placement. Save a copy before changing an existing mission.

The pack runs with BepInEx alone. Blueprinter, Resolute and aircraft mods are optional. For individual vehicles, use the normal ground vehicle menu.

## The T9K family

![The nine vehicles in travel configuration](media/travel.png)

| Vehicle | What it does |
| --- | --- |
| T9K41M Boltstrike-M | The radar panel guides 16 vertical-launch RAM-45Ms within a 120° sector. A separate sight helps find aircraft. |
| T9K42 Stormguard | Carries eight RAM-68s. Searches independently and shares the search with nearby Stormguards. |
| T9K43 Watchtower | Reports contacts every four seconds. Its warning can cue a Stormguard launch. |
| T9K44 Relay | Coordinates local missile fire and lets the engagement radars support more simultaneous tracks. |
| T9K45 Thunderclap | Defends against aircraft and incoming weapons with 12 RAM-57s and twin 35 mm guns. |
| T9K46 Turntable | Searches and illuminates targets for the Quad Launcher. Supports four simultaneous tracks, or six with Relay. |
| T9K47 Quad Launcher | Carries four cold-launched RAM-97s. Requires Turntable or Lookout. |
| T9K48 Lookout | Raises four fixed radar faces on a telescoping mast. Can guide two RAM-97s, or three with Relay, at shorter range. |
| T9K49 Static | Uses a single jamming channel against a tracked airborne radar or incoming radar-guided weapon. Effect depends on the receiver. |

![The same nine vehicles deployed](media/deployed.png)

The pack also adds a green T9K41. The original tan vehicle remains available.

## Working together

Keep a Quad Launcher within **300 m** of a friendly Turntable or Lookout. Allow time to deploy. A Watchtower report can cue a search, but a RAM-97 launch needs an engagement radar that sees the contact. Lookout can do this independently inside its 50 km sensor limit. Terrain and the strength of the return still matter.

With a common deployed Relay in reach at launch and during the flight, a second eligible radar can take over illumination. Without that link the missile stays with the launching radar. If contact drops, the missile can coast on its last update. It will only take a plausible forward reacquisition. A switch to a different aircraft has tighter limits than a change of radar.

Stormguard waits four seconds between launches. The RAM-68 takes a lower path on short shots and climbs on longer ones. A Watchtower-only report carries a 500 m offset until a better source takes over. Below 10 m above the surface the missile can only predict the last track. It searches for the original target alone.

Thunderclap needs radar for a RAM-57 command link. A side-on chaff release or a successful jam can interrupt it. A fresh radar contact can restore the link. The guns retain their optical sight. A friendly in the line of fire can hold both weapons.

Each launcher normally commits up to two live missiles to an aircraft. Units with a common deployed Relay share that count. Confirmed aircraft damage briefly delays another shot. Guns and immediate self-defence remain local. Launchers can still use their own sensors and weapons if Relay is lost. The Quad Launcher still needs an illuminator.

## Supply and cargo

Stored ammunition runs out. The small Stormguard pair shares one 10 t reserve pallet. Large sites use pallets, containers under cover and ammunition bunkers. Air resupply needs a suitable base, aircraft, crew slot and an unfilled request. See [supplies, older missions and placement limits](SITES.md).

The included C-75 plugin raises the standard hold limit from **130 to 160 t for all payloads**. Space and mission inventory still apply. Boltstrike-M, Stormguard and Thunderclap can be carried. Watchtower, Relay, Lookout and Static each need an empty hold.

## Compatibility and removal

The local network checks use simulated guests. The join check allows 30 seconds for a reply and refuses known mismatches immediately. The lobby shows the pack version. When you join, including by direct connection, PALA checks the pack version, registered content and assigned network IDs against the host. If the IDs differ, check that both sides load the same mods in the same order. Keep backups of missions that depend on these units. To remove a manual installation, close the game and move the pack directory outside `BepInEx/plugins`.

## Credits

An independent community mod by RValeWorks. Development used AI assistance. See [credits and disclosure](PROVENANCE.md), [software license](LICENSE), [license scope](LICENSING.md) and [artwork rights](ASSET_RIGHTS.md). Nuclear Option belongs to Shockfront Studios.
