# PALA IADS Expansion

**0.9.1 · First single-player beta · Nuclear Option 0.35.3 · Windows x64**

Place a complete air defence site in one click, or build one bay at a time along the contours of a ridge. PALA adds nine T9K vehicles, four missiles, local fire control and finite supplies to Nuclear Option.

![A large RAM-97 site with three launcher courts during a raid](media/district.png)

[Download the playable ZIP](https://github.com/su30smr771n011m/PALA-IADS-Expansion/releases/download/v0.9.1/PALA_IADS_Expansion.zip) · [Mission editor guide](SITES.md) · [Build from source](BUILD.md)

## First mission

1. Close the game. Install BepInEx 5.4.23.6. Disable VKS Ground Defence and older standalone copies of Stormguard, Thunderclap, Sites or C-75 cargo. Move backups outside the plugins folder.
2. Extract the playable ZIP into `BepInEx/plugins/com.rvaleworks.pala.iads/`. Keep the two vehicle folders and the Sites library together. If using a mod manager, use one installation method.
3. In the mission editor, open **+ New**, select a faction and open **PALA Sites** below **Faction**. The **Unit Type** list can hide this control while open.
4. Start with **Stormguard pair** on open ground. Turn the preview with the wheel and click once. Press **Esc** to cancel placement. Save a copy before changing an existing mission.

The pack runs with BepInEx alone. Blueprinter, Resolute and aircraft mods are optional. For individual vehicles, use the normal ground vehicle menu.

## The T9K family

![The nine vehicles in travel configuration](media/travel.png)

| Vehicle | What it does |
| --- | --- |
| T9K41M Boltstrike-M | Defends the site with 16 vertically launched RAM-45Ms, a search radar and an infrared sight. |
| T9K42 Stormguard | Carries eight RAM-68s. Searches independently and shares the search with nearby Stormguards. |
| T9K43 Watchtower | Unfolds a surveillance array and reports contacts to the faction. |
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

Stormguard's RAM-68 uses a different system. It predicts from delayed reports, then searches for the original target with its own radar. Low flight can deny it fresh radar updates. Thunderclap can maintain a RAM-57 command link from a radar or optical track.

Relay shares confirmed shots and briefly defers repeat launches after actual aircraft damage. Guns and immediate self-defence remain local. Launchers can still use their own sensors and weapons if Relay is lost. The Quad Launcher still needs an illuminator.

## Supply and cargo

Stored ammunition runs out. The small Stormguard pair shares one 10 t reserve pallet. Large sites use pallets, containers under cover and ammunition bunkers. Air resupply needs a suitable base, aircraft, crew slot and an unfilled request. See [supplies, older missions and placement limits](SITES.md).

The included C-75 plugin raises the standard hold limit from **130 to 160 t for all payloads**. Space and mission inventory still apply. Boltstrike-M, Stormguard and Thunderclap can be carried. Watchtower, Relay, Lookout and Static each need an empty hold.

## Compatibility and removal

This release targets local single-player missions. Remote multiplayer is untested. The game advertises a pack version in the lobby. A direct connection can bypass that check. Keep backups of missions that depend on these units. To remove a manual installation, close the game and move the pack directory outside `BepInEx/plugins`.

## Credits

An independent community mod by RValeWorks. Development used AI assistance. See [credits and disclosure](PROVENANCE.md), [software license](LICENSE), [license scope](LICENSING.md) and [artwork rights](ASSET_RIGHTS.md). Nuclear Option belongs to Shockfront Studios.
