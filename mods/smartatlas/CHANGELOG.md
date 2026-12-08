# Changelog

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
