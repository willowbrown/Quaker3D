# Quaker 3D

A tiny Quake-style 3D arena shooter built in Unity 6 (6000.6.12f1). Solo, co-op and PvP deathmatch over UDP, up to 8 players.

## Play
Open the project in Unity and press Play (the level is built in code, no scene setup needed), or build with **Quaker > Build Windows**.

| Key | Action |
|---|---|
| WASD / Mouse | Move / look |
| Space / Shift | Jump / sprint |
| Left click | Fire |
| 1-6 / mouse wheel | Choose weapon |
| Tab | Scoreboard |
| Esc | Pause menu |

## Campaign
- **12 levels**, generated from a fixed seed per level (identical for every player), growing from 21x21 to 39x39 with a new colour theme each time. Levels 4, 8 and 12 are boss fights.
- **Difficulty** (solo and co-op): Easy, Normal or Hard changes enemy health, speed, damage, count and pickups.
- **Creatures** are built from real 3D parts and animated: horned grunts, spiked hounds, one-eyed floaters, a boss demon, and soldier models for other players.

## Weapons
Six weapons, each stronger than the last, with plenty of ammo: Pistol, Shotgun, Machine Gun, Rocket Launcher (splash damage), Plasma Rifle and Railgun (pierces everything). The shotgun is lying in level 1 and a new weapon turns up every two levels; weapons you find are kept in co-op. In PvP they are all on the map. Shots leave from the end of the barrel.

## Multiplayer
- **Host Co-op**: everyone fights the same enemies. **Host PvP**: deathmatch, first to 10 frags.
- Join with the host's IP. The host must allow UDP port **7777** (forward it on the router for internet play, or use a VPN such as Tailscale).
- The host is authoritative (enemies, shots, health, score); clients report their own movement.
- Command-line: `-host coop|pvp`, `-join <ip[:port]>`, `-solo`, `-name <name>`, `-difficulty easy|normal|hard`, `-level <1-12>`, `-bot`. Test-only: `-autoclear`, `-shot`, `-showcase`, `-gore`, `-giveall`, `-weapon <0-5>`, `-autofire`.

