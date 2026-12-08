# Testing Smart Atlas

## Automated (run 2026-12-08)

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

- **Apply decisions** (`ReviewFixTests`): which payment is taken, when the free reset is spent, the next presets
  (Atlas 2 never touches 1 and 3), the price in the preview token, unpayable imports, official link variants.

Not covered by unit tests (needs the game server): the save transaction itself, the read-back, the lock flags and the
client refresh (`Server/AtlasState.cs`, which calls the tested decisions above). A fixture of the real 3.29 Atlas graph was not added:
`client.db` stays read-only and untouched.

Results, 2026-12-08:

| Check | Result |
|---|---|
| `dotnet test SmartAtlas.slnx -c Release` | 105 passed, 0 failed |
| `dotnet build mods/smartatlas/Server/smartatlas.csproj -c Release` | 0 warnings, 0 errors |
| `dotnet build mods/smartatlas/Client/SmartAtlas.Client.csproj -c Release` | 0 warnings, 0 errors |
| `validate_mod.py mods/smartatlas --build` (official `nativemods validate` included) | PASSED, 0 errors, 0 warnings |
| CI `mods.json` check (the `build.yml` script, run locally in Windows PowerShell) | mods.json matches 1 mod folder |
| `deploy_mod.ps1 -WhatIf` | targets `D:\LocalExile-src\Mods\Binaries\smartatlas` and `Client\Mods\smartatlas`; nothing deployed |
| All The Commands `feat/external-tabs`: `dotnet test AllTheCommands.slnx -c Release` | client 112 passed, server 136 passed, 0 failed |

## In game: not run yet

Everything below is **unverified** until someone runs it in game.

| # | Check | Result |
|---|---|---|
| 1 | With All The Commands 1.3.0+ and Smart Atlas installed, the **Smart Atlas** tab appears after the built-in tabs. | not run yet |
| 2 | Pasting a link into the box and clicking **Import** (or Enter) gives a preview. (The box is created by code; whether LECE reads its text on 3.29.3d is unverified.) | not run yet |
| 3 | A valid tree into Atlas 1: two clicks apply it; the Atlas window shows the tree; the status says *Atlas 1 successfully configured*. | not run yet |
| 4 | Atlas 2 import leaves Atlas 1 and 3 unchanged. | not run yet |
| 5 | Locked Atlas II/III is refused with *Atlas n is locked.* | not run yet |
| 6 | Respec points / gold are taken as the preview says; the gold counter updates. | not run yet |
| 7 | A link with unknown nodes is refused; **Preview valid part only** then apply works when the setting allows it. | not run yet |
| 8 | Importing the same tree again says it already matches, at no cost. | not run yet |
| 9 | `/smartatlas preview 1 <link>` and `/smartatlas apply 1` work without the tab. | not run yet |
| 10 | Hot reload or disable of Smart Atlas, then of All The Commands, leaves the window working (no errors in the client log). | not run yet |
| 11 | Without the server half enabled, Import ends with *The server did not answer…* after 15 s. | not run yet |
