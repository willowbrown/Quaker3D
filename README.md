# Quaker 3D

A tiny Quake-style 3D arena shooter built in Unity 6 (6000.6.12f1). Solo, co-op and PvP deathmatch over UDP, up to 8 players.

## Play
Open the project in Unity and press Play (the level is built in code, no scene setup needed), or build with **Quaker > Build Windows**.

| Key | Action |
|---|---|
| WASD / Mouse | Move / look |
| Space / Shift | Jump / sprint |
| Left click | Fire |
| Tab | Scoreboard |
| Esc | Pause menu |

## Multiplayer
- **Host Co-op**: everyone fights the same enemies. **Host PvP**: deathmatch, first to 10 frags.
- Join with the host's IP. The host must allow UDP port **7777** (forward it on the router for internet play, or use a VPN such as Tailscale).
- The host is authoritative (enemies, shots, health, score); clients report their own movement.
- Command-line: `-host coop|pvp`, `-join <ip[:port]>`, `-solo`, `-name <name>`, `-bot`.
