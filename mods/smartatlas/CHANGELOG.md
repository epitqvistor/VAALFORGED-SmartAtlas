# Changelog

## 1.7.3 - 2026-12-18

- Works with LocalExile 0.9.1-beta, the latest release, and with 0.8.0-beta and 0.9.0-beta: `compatibleClientVersions`
  lists 0.7.3-beta to 0.9.1-beta, so Waypoint no longer marks it as made for another version. The mod itself is
  unchanged. The client half also builds against LECE 1.8.1. CI and the release build use LocalExile 0.9.1-beta.

## 1.7.2 - 2026-12-16

- Fix: Smart Atlas can be installed and updated with LECE 1.8.0, which refuses a mod whose layout uses another mod's
  images. It now ships its own copy of the images it draws with; the tab looks the same.
- Fix: Enter in the name box, which LECE 1.8.0 reports for the first time, saves a new name once. Holding it saves nothing
  more, and it never replaces a saved tree or saves one without a name: click **Save** for that.

## 1.7.1 - 2026-12-16

- Fix: borders and thin lines are no longer missing a side: they were one unit thick, which is less than a pixel at most
  resolutions. They are two now, drawn with All The Commands' images.
- Needs All The Commands 2.8.0 or later.

## 1.7.0 - 2026-12-16

- The tab is three columns, with the textured look of All The Commands' own tabs: choose a tree and apply it on the left,
  the preview in the middle, the saved trees on the right. A step's badge gets a green tick when it is done.
- **Check the preview** lists what the tree spends its points on: each mechanic (Breach, Ritual, Scarabs...), keystone and
  map bonus with its points, most first. The server counts them from the game's own nodes (`PreviewResult.passives`;
  `serverHalf.minVersion` is 1.7.0). The source, points, changes, cost and problems are under the status.
- Pay with and Preview valid part only stay in view, dimmed while they do not apply. A ready tree says
  *Ready: 118 points, all valid.*
- Saved trees show their points and Atlas, eight to a page.
- Fix: the name typed for a saved tree is read on game 3.29.3d, where LECE does not reach `.ui` text boxes (through All
  The Commands 2.5.0 or later).
- Needs All The Commands 2.5.0 or later and LECE 1.6.11 or later.

## 1.6.0 - 2026-12-15

- The tab matches All The Commands 2.1: black and red, white text. The three steps have red numbered badges and a
  thin red rule under their titles; Atlas 1 | 2 | 3 is one switch with the picked Atlas in red; Import and apply is the
  red main button.
- A result sits on a bar: green when the import or reset went through, red when it failed.

## 1.5.0 - 2026-12-13

- The tab fills the larger window of All The Commands: three steps (choose a tree, check the preview, apply), larger
  text, shaded preview rows, and saved-tree names on a line of their own. Colours are lighter. The new layout needs All
  The Commands 2.0 or later, which says how large a tab is; under an older one the tab keeps its old layout.

## 1.4.2 - 2026-12-13

- Fix: the release zip now holds the built mod (`smartatlas.dll`, `smartatlas.Client.dll` and the tab layout) instead
  of its source. The 1.4.0 and 1.4.1 zips held only the `.cs` files, so Waypoint installed Smart Atlas as a script mod:
  the server failed to compile it (`CS8795` in `AtlasLink.cs`) and the client half was missing. No code changes.
- Releases are built by `.github/scripts/build-release.ps1` (the layout of LocalExile-Mods' release script), on every
  pull request as a check and on a `smartatlas-v*` tag as the published release.

## 1.4.1 - 2026-12-08

- Docs: the README, the repository README and the mod description (shown in Waypoint's Browse panel) now say plainly
  that Smart Atlas is an add-on for All The Commands 1.3.0+ and does not work without it, with the install order.
  No code changes.

## 1.4.0 - 2026-12-08

- Not enough Atlas points no longer refuses an import: the tree is cut to what the points allow (the character's
  points, plus what the kept nodes grant, less points spent elsewhere). Nodes are kept nearest the start first, so the
  kept part stays connected. The preview says how many nodes are left out (Points row and status, in orange); apply
  confirms as usual. Only when not even one node fits is the import refused. No points are added.
- Wire: `PreviewResult.skippedForPoints`; `serverHalf.minVersion` is 1.4.0.

## 1.3.0 - 2026-12-08

- **Reset Atlas n to empty** (next to the target buttons): previews emptying the target Atlas, at the same price as
  refunding every node by hand (respec points or gold; free with the free reset or the `free` cost setting), and
  applies it after the usual two clicks (**Reset Atlas n**, then **Click again to reset Atlas n**). Only the target
  Atlas changes. An import that only ends up empty (valid part of a broken link) is still refused.
- The save button says **Save**; the saved-trees hint is short enough not to overlap its caption (seen in game on 1.2.0).

## 1.2.0 - 2026-12-08

- Saved trees have names: type one (for example `Abyss`) and click **Save Atlas n**, which saves the target Atlas
  chosen on the left. One Save button replaces the three per-Atlas buttons. Saving under a name that exists replaces
  that tree (and never counts against the 10-tree limit); a blank name falls back to Atlas and time. Names keep up to
  32 characters, without quotes or control characters. Enter in the name box saves too.
- Wire: `SavedTreeRequest` carries `name`; `serverHalf.minVersion` is 1.2.0.

## 1.1.2 - 2026-12-08

- Fixed: the tab was empty in 1.1.1. A broken line in `SmartAtlasTab.ui` (an unclosed quote in the saved-trees hint)
  made the game reject the whole layout. A new test (`TabLayoutTests`) checks every line of the file.

## 1.1.1 - 2026-12-08

- Tab texts no longer overlap (seen in game on 1.1.0): the game wraps a label that is too long onto a second line
  over its neighbour. Shorter subtitle, link caption and saved-trees hint; the status line and the saved-trees message
  have room for two lines; wider payment and valid-part buttons.
- Preview values fit one line: Problems shows the first problem and "(+n more)" (the others are listed under the
  status), Node ids shows up to 4 ids per list.

## 1.1.0 - 2026-12-08

- The tab is now a `.ui` layout (`client-assets/Metadata/UI/Mods/smartatlas/SmartAtlasTab.ui`, declared in
  `nativeClient.overlays`) in the All The Commands style: an Import panel and a My saved trees panel. In 1.0.0 the tab
  built its labels in code, and the game draws such labels without a font, so only the box and the Atlas buttons showed.
- **Paste link** reads the link from the clipboard and previews it at once. The text box is gone: pasting into it did
  not work in game.
- **My saved trees**: **Save Atlas 1/2/3** keeps a copy of that Atlas as it is now (up to 10, named by Atlas and time),
  per account and league, on the server (account stash module data `smartatlas.saved`). **Load** previews a saved
  tree into the target Atlas through the same preview, price and two-click confirmation as a link; **Delete** asks
  "Sure?" first.
- Choosing another target Atlas previews the same tree there again instead of dropping it.
- Wire: `SavedTreeRequest` / `SavedTreeList` on the `smartatlas` channel; `serverHalf.minVersion` is 1.1.0.

## 1.0.0 - 2026-12-08

- Smart Atlas tab inside All The Commands (needs All The Commands 1.3.0 or later): paste a poe.ninja Atlas tree link, pick Atlas 1, 2 or 3, read the preview, then confirm IMPORT AND APPLY ATLAS (two clicks).
- Link decoding for poe.ninja, pathofexile.com, poeplanner.com and bare tree codes; masteries in a link are reported and never applied.
- The server checks every node against its own Atlas graph, the start connection, the preset lock and the point budget before anything changes. Unknown or unreachable nodes refuse the import unless the player previews and confirms the valid part only (setting).
- Removed nodes cost respec points or gold exactly as refunding them by hand, or nothing when the account has its free reset, or with the `costMode` setting set to `free`.
- The change is saved in one transaction and read back before the tab reports success.
- Chat fallback: `/smartatlas preview|apply|help`.
- The confirmed price is part of the preview token: an import whose tree or cost changed after the preview is refused without charging anything. An import nobody can pay for is shown as a problem.
- pathofexile.com links with a game version segment, and `atlas-skill-tree` links, are accepted.

## 0.1.0 - unreleased

- Project skeleton: server and client halves, unit tests, CI.
