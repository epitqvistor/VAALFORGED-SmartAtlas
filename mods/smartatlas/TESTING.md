# Testing Smart Atlas

## Automated (run 2026-12-08, version 1.4.0)

`dotnet test SmartAtlas.slnx -c Release` (also run by CI): see the counts below. The suites cover:

- **Link decoding** (`AtlasLinkTests`): two real poe.ninja links copied on 2026-12-08 (`Fixtures/links.json`: allflame,
  139 ids in the header, 138 points on the page; covens, 151 and 150, with 4 masteries). They agree with the page once
  the start node is left out. pathofexile.com and poeplanner.com are covered by **synthetic** codes only: no real link
  from those sites was captured. Also bare codes, decorations, duplicates, masteries, damaged and empty codes, versions.
- **Planning** (`ImportPlannerTests`): diff, same tree twice (no-op, no cost), start node ignored, unknown, icon and
  unreachable nodes (refused unless valid part), valid part dropping nodes only reachable through dropped ones, point
  budget with granted points and points spent elsewhere, locked or missing Atlas, Atlas left empty, too many nodes,
  Atlas 2 planned from its own preset only, costs (stale removals free, free reset, free mode, can-pay flags), token.
- **Wire** (`SmartAtlasJsonTests`, `NmodEnvelopeTests`): camelCase JSON read back the way the client reads it, bad
  fields refused, at most 1000 ids, payment as name or number, NMOD envelope round trip and malformed frames.
- **Tab state** (`SmartAtlasFlowTests`, `PreviewRowsTests`): every state and status text, no double import or apply,
  Atlas 2 requests carry preset 1, stale answers ignored, timeouts, saved-but-unverified is an error, `—` for missing
  preview values.
- **Chat** (`SmartAtlasChatTests`): parsing and the chat preview text.
- **Saved trees** (`SavedTreesTests`): store text missing or damaged, names by Atlas and time, newest first, distinct
  ids, empty Atlas and the 10-tree limit refused, delete, bad entries dropped, the request and list JSON as the client
  sends and reads them, Load and Paste in the tab state, the saved tree named as the preview's source.
- **Enter in the name box** (`SubmitNameTests`): a held Enter saves once, a name in use or a blank one is not saved.
- **Points** (`PointsTrimTests`): a tree too big for the points keeps the nodes nearest the start, granted points of
  kept nodes stretch the budget, nothing is cut when the points suffice, no room for one node is refused, the
  left-out count reaches the client, the Points row and status.
- **Reset** (`ResetTests`): no nodes plans removing everything, a locked Atlas is still refused, an empty Atlas is a
  no-op, the tab state follows the target Atlas, the preview names it.
- **Tab layout** (`TabLayoutTests`): `SmartAtlasTab.ui` is UTF-16LE with BOM, every property line is one well-formed
  assignment, blocks balance, ids are unique, every image is one this mod ships. The game's own parser is not run here.

- **Apply decisions** (`ReviewFixTests`): which payment is taken, when the free reset is spent, the next presets
  (Atlas 2 never touches 1 and 3), the price in the preview token, unpayable imports, official link variants.

Not covered by unit tests (needs the game server): the account stash read and write of saved trees
(`Server/SavedTreeService.cs`, which calls the tested store above), the save transaction itself, the read-back, the lock flags and the
client refresh (`Server/AtlasState.cs`, which calls the tested decisions above). A fixture of the real 3.29 Atlas graph was not added:
`client.db` stays read-only and untouched.

Results, 2026-12-08:

| Check | Result |
|---|---|
| `dotnet test SmartAtlas.slnx -c Release` | 144 passed, 0 failed |
| `dotnet build mods/smartatlas/Server/smartatlas.csproj -c Release` | 0 warnings, 0 errors |
| `dotnet build mods/smartatlas/Client/SmartAtlas.Client.csproj -c Release` | 0 warnings, 0 errors |
| `validate_mod.py mods/smartatlas --build` (official `nativemods validate` included) | PASSED, 0 errors, 0 warnings |
| CI `mods.json` check (the `build.yml` script, run locally in Windows PowerShell) | mods.json matches 1 mod folder |
| `deploy_mod.ps1 -WhatIf` | targets `D:\LocalExile-src\Mods\Binaries\smartatlas` and `Client\Mods\smartatlas`; nothing deployed |
| All The Commands `feat/external-tabs`: `dotnet test AllTheCommands.slnx -c Release` | client 112 passed, server 136 passed, 0 failed |

## In game

### 1.0.0 (2026-12-08, run by the user)

The tab appeared in All The Commands, but only the link box and the Atlas buttons showed: labels made in code draw
nothing in the game, and pasting into the box did not work. 1.1.0 replaces the tab with a `.ui` layout and a
**Paste link** button.

### 1.1.0 (2026-12-08, run by the user)

The `.ui` layout loaded (title, both panels, buttons, preview rows, status), but long texts wrapped and overlapped:
the subtitle over the title, the link caption, the saved-trees hint over its caption. Fixed in 1.1.1.

### 1.1.1 (2026-12-08, run by the user)

The tab was empty: the game refused `SmartAtlasTab.ui` (`ui_create_window ... failed`, nativemods-shim.log) because of
an unclosed quote. Fixed in 1.1.2, with `TabLayoutTests` checking the file's syntax.

### 1.1.2 (2026-12-08, run by the user)

The layout loaded without overlaps; **Save Atlas 1** saved a 138-node tree (`Atlas 1 · 2026-12-08 05:50`). Asked for
named saves instead of three Save buttons: 1.2.0.

### 1.2.0 (2026-12-08, run by the user)

Saved trees listed (`Atlas 2 · 05:53`, 125 nodes; `Atlas 1 · 05:50`, 138 nodes). The saved-trees hint wrapped over its
caption; asked for a plain **Save** caption and a reset to an empty tree: 1.3.0.

### 1.3.0: not run in game

Superseded by 1.4.0 before a test.

### 1.4.0: not run yet

Everything below is **unverified** until someone runs it in game.

| # | Check | Result |
|---|---|---|
| 1 | The **Smart Atlas** tab shows the title, the Import panel (link line, Paste link, Clear, Atlas 1-3, preview rows, apply button, status) and the My saved trees panel. If it shows nothing, the client log says why (the `.ui` overlay is served only for mods built by Waypoint). | not run yet |
| 2 | Copy a poe.ninja link, click **Paste link**: the link line shows it and a preview follows. | not run yet |
| 3 | A valid tree into Atlas 1: two clicks apply it; the Atlas window shows the tree; the status says *Atlas 1 successfully configured*. | not run yet |
| 4 | With a tree previewed, choosing Atlas 2 previews it there again; applying leaves Atlas 1 and 3 unchanged. | not run yet |
| 5 | Locked Atlas II/III is refused with *Atlas n is locked.* | not run yet |
| 6 | Respec points / gold are taken as the preview says; the gold counter updates. | not run yet |
| 7 | A link with unknown nodes is refused; **Preview valid part only** then apply works when the setting allows it. | not run yet |
| 8 | Importing the same tree again says it already matches, at no cost. | not run yet |
| 9 | Typing `Abyss` and clicking **Save** adds a row `Abyss`; saving `Abyss` again updates it; on LECE 1.8.0 Enter adds a new name once, also when held, and with a name in use only says so; a blank name gives `Atlas n · date time`; an empty Atlas is refused with a message. Whether the name box can be read on 3.29.3d is unverified (3.29.3c expected to work). | not run yet |
| 10 | **Load** on a saved row previews it into the target Atlas; two clicks apply it. | not run yet |
| 11 | **Delete** shows **Sure?**; the second click removes the row. The list survives a relog and is shared by the account's characters in the league. | not run yet |
| 12 | `/smartatlas preview 1 <link>` and `/smartatlas apply 1` work without the tab. | not run yet |
| 13 | Hot reload or disable of Smart Atlas, then of All The Commands, leaves the window working (no errors in the client log). | not run yet |
| 15 | **Reset Atlas n to empty** previews removing every node with its price; two clicks empty only that Atlas; the respec points or gold go down as previewed. | not run yet |
| 16 | A tree that needs more points than the character has: the preview says *N node(s) left out* and the status is orange; applying allocates the nodes nearest the start up to the points. | not run yet |
| 14 | Without the server half enabled, Paste link ends with *The server did not answer…* after 15 s. | not run yet |
