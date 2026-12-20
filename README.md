# Quaker 3D

A tiny Quake-style 3D arena shooter built in Unity 6 (6000.6.12f1). Solo, co-op and PvP deathmatch over UDP, up to 8 players.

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
- The game renders at most 800 px tall and the device scales it up, so the menus keep their size and it runs lighter.
- Build: **Quaker > Build Android** (needs the Unity Android module) writes `Builds/Android/Quaker3D.apk`; set `QUAKER_ANDROID_X64=1` to try an x86_64 build. Touch input is `Assets/Scripts/QuakerTouch.cs`; `-touch` shows the controls on a desktop for layout checks.
- Tested on one Android tablet and one older Android phone, plus the Android emulator. Sound, performance and Wi-Fi game discovery have not been measured.

## Campaign
- **24 levels**, generated from a fixed seed per level (identical for every player), growing from 21x21 to 47x47 cells with a new colour theme each time. Levels 4, 8, 12, 16 and 20 are boss fights and level 24 is the final boss. Some levels have an upper floor reached by stairs. Level 25 is the outdoor Open Field used by Team Battle.
- **Difficulty** (solo and co-op): Easy, Normal or Hard changes enemy health, speed, damage, count and pickups.
- **Creatures** are built from real 3D parts and animated: horned grunts, spiked hounds, one-eyed floaters, a boss demon, and soldier models for other players.

## Weapons
Ten weapons, with plenty of ammo: Pistol, Shotgun, Machine Gun, Rocket Launcher (splash damage), Plasma Rifle, Railgun (pierces everything), Flamethrower, Chainsaw (melee, no ammo), Minigun and Lightning Gun (chain lightning). The shotgun is lying in level 1 and the rest turn up as you go: machine gun in level 3, rocket launcher and flamethrower in 5, minigun in 6, plasma rifle in 7, lightning gun in 8 and railgun in 9; the chainsaw is on every map. Weapons you find are kept in co-op. In PvP they are all on the map. Shots leave from the end of the barrel.

## Armor
Six armors, each better than the last: Leather Vest, Kevlar Vest, Combat Armor, Plate Armor, Power Armor and Titan Armor. Armor soaks up a share of every hit before your health does. A better armor replaces the one you wear.

## Menu and options
Single Player, Multiplayer, Options (sound and video) and Quit. Press Esc in game to pause and open the menu (single player freezes; online games keep running).

## Multiplayer
- **Host Co-op**: everyone fights the same enemies. **Host PvP**: deathmatch, first to 10 frags.
- Join with the host's IP. The host must allow UDP port **7777** (forward it on the router for internet play, or use a VPN such as Tailscale).
- The host is authoritative (enemies, shots, health, score); clients report their own movement.
- Command-line: `-host coop|pvp`, `-join <ip[:port]>`, `-solo`, `-name <name>`, `-difficulty easy|normal|hard`, `-level <1-25>`, `-bot`. Test-only: `-autoclear`, `-shot`, `-showcase`, `-gore`, `-giveall`, `-weapon <0-9>`, `-autofire`, `-armor <0-5>`, `-armors`, `-menupage <0-3>`, `-opttab <0-1>`, `-pausemenu`.

