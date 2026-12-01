<div align="center">

# 🎮 Xbox Game Trainer

**Cheats for games running on the VIctory engine. Press F8 in the game.**

*Made by [edupode](https://github.com/edupode) · [Português](README.pt.md)*

[![Download](https://img.shields.io/github/v/release/edupode/Xbox-game-trainer?label=download&style=for-the-badge&color=107c10)](https://github.com/edupode/Xbox-game-trainer/releases/latest)
[![License: GPL-3.0 + attribution](https://img.shields.io/badge/license-GPL--3.0%20%2B%20attribution-5cd65c?style=for-the-badge)](LICENSE)

</div>

---

## Install in one click

1. Have **[Julia's Launcher](https://github.com/edupode/cold-project-vi/releases/latest) 0.3.58 or later** and play once.
2. Download **`XboxGameTrainer.exe`** from the [latest release](https://github.com/edupode/Xbox-game-trainer/releases/latest) and run it.
3. That's it. It finds the engine, checks it can load the trainer, installs it, looks for updates and opens Julia's Launcher.
4. In the game, press **F8**.

> The trainer installs `victory_cheats.dll` in the engine's `mods` folder. **Uninstall** in the same window removes it.

## What's in it

| Section | Cheats |
|---|---|
| **Player** | Invincible · infinite ammo · infinite stamina · never wanted · run speed up to 2x · heal now · wanted level 0-6 · noclip (fly through walls) |
| **Weapons** | Give all weapons · any weapon by name (93) |
| **Vehicles** | Spawn any vehicle by name (327) · the game's 8 cheat cars · repair · flip upright · boost · no damage |
| **Teleport** | To the map waypoint · 10 m ahead · save places and go back to them |
| **World** | Time of day · freeze time · any weather · slow motion · **people and traffic density** (fewer = more FPS) |
| **Chaos** | Arm everyone · riot · everyone attacks you · throw the cars or the people up · clear the area |
| **Memory** | Search the game's memory for a value, keep it, set it, freeze it · named values from `cheats.txt` |

Keys: **Up/Down** pick, **Enter** does it, **Left/Right** change a value, **letters** jump in lists, **Page Up/Down** ten at a time, **Esc** or **F8** close.

## For people building on it

The trainer is a mod DLL for the VIctory engine's **mod API version 2** (`victory_mod_init`), source in
[`crates/victory-cheats`](https://github.com/edupode/cold-project-vi/tree/edupode/crates/victory-cheats) of
Julia's Launcher's repository, with the API in
[`crates/victory-mod-api`](https://github.com/edupode/cold-project-vi/tree/edupode/crates/victory-mod-api).
The launcher's source is in [`launcher/`](launcher): `launcher\build.cmd <victory_cheats.dll>` builds it with the C#
compiler that ships with Windows.

## ❤️ Credits: please keep them

This is **edupode's** work. You are welcome to use it, change it and share it under the [license](LICENSE),
**as long as you credit edupode and link this repository** wherever you use it (your README, your release notes,
your mod page, your video description):

```
Xbox Game Trainer by edupode — https://github.com/edupode/Xbox-game-trainer
```

It also stands on other people's work, credited in [CREDITS.md](CREDITS.md): VIper's map of the game's functions
(Whiplash contribution, LGPL), rage.tools' native handler table, ScriptHook VI's NativeDB (CC BY 4.0) and the VIctory engine.

## Good to know

- Single player only. Use it on your own copy of the game.
- Some cheats are still being tested (marked "being tested" in the menu). If something breaks, open an [issue](https://github.com/edupode/Xbox-game-trainer/issues) with what you did.
- Antivirus programs sometimes flag trainers because they change a game's memory. The source is all here and in the engine's repository.
