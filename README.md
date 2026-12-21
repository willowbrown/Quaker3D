# Quaker 3D

A tiny Quake-style 3D arena shooter built in Unity 6 (6000.6.12f1). Solo, co-op and PvP deathmatch over UDP for up to 8 players, plus Red vs Blue Team Battle for up to 18.

## Play
Open the project in Unity and press Play (the level is built in code, no scene setup needed), or build with **Quaker > Build Windows**.

| Key | Action |
|---|---|
| WASD / Mouse | Move / look |
| Space / Shift | Jump / sprint |
| Left click | Fire |
| 1-9, 0 / mouse wheel | Choose weapon |
| Tab | Scoreboard |
| Esc | Pause menu |

## Android (tablets and phones)
Download `Quaker3D-android.apk` from the latest release, open it on the device and allow installs from that source (it is not on Google Play; the APK is signed with Unity's debug key). ARM64, Android 8.0 (API 26) or newer, landscape only.
- **Touch controls:** drag on the left half for a floating move stick (pull past the ring to sprint), drag on the right to look. Buttons: Fire, Jump, Aim, previous/next weapon, Sit, Prone, Menu, Map, Score, and Class in Team Battle. The Android Back button opens the pause menu.
- **Mouse and keyboard:** if one is connected the game uses it like the Windows version (mouse look and fire, WASD, Space, number keys). The touch buttons hide while you use it and return when you touch the screen.
- **Multiplayer and dedicated server:** all modes work, including the **Dedicated Server** buttons on the Multiplayer page.
- **Team Battle on Android:** the **Class** button (top left, only shown in Team Battle) opens the class menu, where you tap a class or switch team. Hold **Aim** to zoom as a Marksman or to turn invisible as an Infiltrator (a hold, not the keyboard toggle). Everything else, including the flags and bots, works as on Windows. It has been played on a tablet and a phone.
- The game renders at most 800 px tall and the device scales it up, so the menus keep their size and it runs lighter.
- Build: **Quaker > Build Android** (needs the Unity Android module) writes `Builds/Android/Quaker3D.apk`; set `QUAKER_ANDROID_X64=1` to try an x86_64 build. Touch input is `Assets/Scripts/QuakerTouch.cs`; `-touch` shows the controls on a desktop for layout checks.
- Tested on one Android tablet and one older Android phone, plus the Android emulator. Sound, performance and Wi-Fi game discovery have not been measured.

## Campaign
- **24 levels**, generated from a fixed seed per level (identical for every player), growing from 21x21 to 47x47 cells with a new colour theme each time. Levels 4, 8, 12, 16 and 20 are boss fights and level 24 is the final boss. Some levels have an upper floor reached by stairs. Level 25 is the outdoor Open Field used by Team Battle.
- **Eerie single player:** in single player a 56-second eerie music loop plays (menus and network games have no music): clashing drones, glassy tones, ghostly choirs, a detuned music box. Every 8 to 22 seconds a far-off whisper, creak, chain rattle, moan, scratching, heavy door or howl plays from a random direction, and a heartbeat starts below 30 health and quickens as it drops. All of it is synthesised in code; Options has a Music volume slider. The sounds were checked for errors and timing but not tuned by ear yet.
- **Gold key and locked vault (single player, from level 5):** an iron door with a gold lock seals a two-cell vault holding the best armor and a strong gun (the lightning gun from level 8). The gold key lies in another room. Pick it up (the HUD shows GOLD KEY), walk up to the door and it slides open. In network games the vault stays sealed. Test flags: `-doorlook` walks to the door, `-givekey` adds the key.
- **Difficulty** (solo and co-op): Easy, Normal or Hard changes enemy health, speed, damage, count and pickups.
- **Creatures** are built from real 3D parts and animated: horned grunts, spiked hounds, one-eyed floaters, a boss demon, and soldier models for other players.

## Weapons
Ten weapons, with plenty of ammo: Pistol, Shotgun, Machine Gun, Rocket Launcher (splash damage), Plasma Rifle, Railgun (pierces everything), Flamethrower, Chainsaw (melee, no ammo), Minigun and Lightning Gun (chain lightning). The shotgun is lying in level 1 and the rest turn up as you go: machine gun in level 3, rocket launcher and flamethrower in 5, minigun in 6, plasma rifle in 7, lightning gun in 8 and railgun in 9; the chainsaw is on every map. Weapons you find are kept in co-op. In PvP they are all on the map. Shots leave from the end of the barrel.

## Armor
Six armors, each better than the last: Leather Vest, Kevlar Vest, Combat Armor, Plate Armor, Power Armor and Titan Armor. Armor soaks up a share of every hit before your health does. A better armor replaces the one you wear.

## Team Battle
Red against Blue, capture the enemy flag. Up to **18 players**, on the outdoor **Open Field** (level 25) or on the dungeon levels. The host picks the settings on the Multiplayer page: captures to win (1, 3, 5 or 10), time limit (none, 5, 10 or 20 minutes), friendly fire, the map, and **bots** that fill empty classes. Players can take over a class a bot is playing.

The Open Field is ringed by a forest of real photographs of spruce trees (five cut-out photos shown on crossed upright pictures), visible over the walls and from the roofs. The tree photos are "high-res tree textures" by rubberduck on OpenGameArt, public domain (CC0); the bushes on the grass are assembled from photographed leafy sprigs ("60 CC0 Vegetation textures" by rubberduck, also CC0); the ground is covered in about 7,000 clumps of grass blades drawn in code; everything else in the game is made in code. `-forestlook` stands you on a roof looking out over the trees (add `-bushlook` to stand on the grass facing the bushes). Ammo boxes are olive ammunition crates with bullets, shotgun shells, a rocket and an energy cell on top; `-pickshow`, `-mirrorlook` (the town hall mirror) lines up a first-aid box, an ammo crate and an armor vest in front of you.
- **Flags:** pick up the enemy flag and carry it to your own base to score, but only while your own flag is at home. A carrier who dies drops the flag; a teammate touching your dropped flag sends it home, and it also returns by itself after a while. A capture also gives the carrier 3 kills.
- **Nine classes**, chosen on the class menu (press **C**; you change class on your next respawn, or switch team there):

| Class | HP | Speed | Weapons and special |
|---|---|---|---|
| Runner | 85 | 1.35 | Pistol, shotgun. Double jump. |
| Trooper | 125 | 0.95 | Pistol, shotgun, rocket launcher. Kevlar vest. |
| Burner | 110 | 1.05 | Pistol, flamethrower. |
| Bomber | 110 | 1.0 | Pistol, rockets with a bigger blast. |
| Tank | 220 | 0.7 | Pistol, shotgun, minigun. Combat armor. |
| Builder | 120 | 1.0 | Pistol, shotgun, chainsaw. Leather vest. Refills ammo of nearby teammates. |
| Healer | 110 | 1.05 | Pistol, plasma rifle. Heals nearby teammates. |
| Marksman | 80 | 1.0 | Pistol, railgun. Hold right mouse to zoom. |
| Infiltrator | 90 | 1.15 | Pistol, machine gun. Left Ctrl turns you invisible to the enemy (toggle). |

Host with **Host Team Battle** or a dedicated server (`-host team` or `-dedicated team`; `-nobots` turns the bots off). On Android the **Class** button opens the class menu.

## Menu and options
Single Player, Multiplayer, Options (sound with master, effects and music volume, and video) and Quit. Press Esc in game to pause and open the menu (single player freezes; online games keep running).

## Multiplayer
- **Host Co-op**: everyone fights the same enemies. **Host PvP**: deathmatch, first to 10 frags. **Host Team Battle**: see above.
- Join with the host's IP. The host must allow UDP port **7777** (forward it on the router for internet play, or use a VPN such as Tailscale).
- The host is authoritative (enemies, shots, health, score); clients report their own movement.
- Command-line: `-host coop|pvp|team`, `-join <ip[:port]>`, `-solo`, `-name <name>`, `-difficulty easy|normal|hard`, `-level <1-25>`, `-bot`. Test-only: `-autoclear`, `-shot`, `-showcase`, `-gore`, `-giveall`, `-weapon <0-9>`, `-autofire`, `-armor <0-5>`, `-armors`, `-menupage <0-3>`, `-opttab <0-1>`, `-pausemenu`.

