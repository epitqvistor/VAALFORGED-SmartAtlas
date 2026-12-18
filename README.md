# VAALFORGED: SmartAtlas

Mods for [LocalExile](https://github.com/LocalExile/LocalExile) by Vaalytics, with client halves built on
[LECE (LocalExile-ClientExtender)](https://github.com/LocalExile/LocalExile-ClientExtender). They follow the rules of
[LocalExile-Mods](https://github.com/LocalExile/LocalExile-Mods/blob/main/AGENTS.md).

Works with LocalExile 0.9.1-beta (also 0.7.3-beta to 0.9.0-beta) and LECE 1.6.11 or later.

> [!IMPORTANT]
> **Smart Atlas is an add-on for [All The Commands](https://github.com/epitqvistor/AllTheCommands) and does not work
> on its own.** It has no window of its own: it adds a **Smart Atlas** tab to the All The Commands window (F8).
> Install **All The Commands 2.8.0 or later** first, then Smart Atlas.

## Requirements

| Needed | Version | Why |
|---|---|---|
| [LocalExile](https://github.com/LocalExile/LocalExile) | 0.9.1-beta (also 0.7.3-beta to 0.9.0-beta) | the game server the mod runs in |
| [LECE](https://github.com/LocalExile/LocalExile-ClientExtender) | 1.6.11 or later, enabled in Waypoint | runs the in-game tab |
| [All The Commands](https://github.com/epitqvistor/AllTheCommands) | **2.8.0 or later** | the window the Smart Atlas tab lives in |

Without All The Commands the tab never appears; only the chat command `/smartatlas` (preview and apply a link) is
left.

## Install with Waypoint

This repository has the same layout as LocalExile-Mods: each mod lives in `mods/<id>/` and is listed in `mods.json`.
In Waypoint's **Browse** panel, add this repository by its URL:

```
https://github.com/epitqvistor/VAALFORGED-SmartAtlas
```

Waypoint then lists its mods and installs one from its release (`<id>-v<version>`), or from its source when it has none.

Install in this order:

1. Add `https://github.com/epitqvistor/AllTheCommands` in **Browse** and install **All The Commands** (2.8.0 or later).
2. Add this repository and install **Smart Atlas**.
3. Make sure LECE is enabled (**Settings → Enable LECE client extender**), close the game completely and start it
   again from Waypoint.
4. Press **F8** (or the **Commands** button) and open the **Smart Atlas** tab.

## Mods

| Mod | Description |
|---|---|
| [Smart Atlas](mods/smartatlas) (`smartatlas`) | **Add-on for All The Commands (2.8.0+), required.** A Smart Atlas tab that imports an Atlas passive tree from a poe.ninja link into Atlas 1, 2 or 3, and saves and restores copies of your own trees, previewing every change first. |

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). Licensed under [MIT](LICENSE).
