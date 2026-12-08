# Atlas link importer

How Smart Atlas reads an Atlas tree link ([mods/smartatlas/AtlasLink.cs](../mods/smartatlas/AtlasLink.cs)), and what
to do when a site changes its links. Decoding is offline and pure: nothing is fetched from the web.

## Where the code is

| Site | Link | Code is the path segment after |
|---|---|---|
| poe.ninja | `https://poe.ninja/poe1/atlas-trees/<league>/tree/<code>[/full][#i=0]` | `tree` (the league is the segment after `atlas-trees`) |
| pathofexile.com | `https://www.pathofexile.com/fullscreen-atlas-skill-tree/[<version>/]<code>` or `…/atlas-skill-tree/[<version>/]<code>` | `fullscreen-atlas-skill-tree` or `atlas-skill-tree`; a game version segment such as `3.24.0` is skipped |
| poeplanner.com | `https://poeplanner.com/atlas-tree/<code>` | `atlas-tree` |
| bare code | `<code>` | the whole text |

Whitespace, the query (`?…`) and the fragment (`#…`) are dropped first. Any other host is refused with "This is not an
Atlas tree link from poe.ninja, pathofexile.com or poeplanner.com." The code must be base64url (`A–Z a–z 0–9 - _`,
optional `=` padding).

## Code layout

The official tree format, as poe.ninja and pathofexile.com write it (all numbers big-endian):

| Bytes | Field |
|---|---|
| 0–3 | encoding version (u32), 6 today |
| 4 | class (0 for the Atlas) |
| 5 | ascendancy (0 for the Atlas) |
| 6 | node count *n* (version 4 and later) |
| 7 … 7+2n | *n* node ids, u16 each: `PassiveSkillGraphId`, the ids LocalExile's `AtlasPassives` uses |
| then (v6) | cluster count byte + 2 bytes each, mastery count byte + 4 bytes each |

Versions 1–3 have no count byte: ids start at byte 6 and run to the end. Version 4 starts the ids at byte 7 and runs
them to the end; version 5 uses the count byte to find their end. Only version 6 has the trailing sections. Masteries are counted (`ExtraSectionCount`) and shown as a note in the preview, never applied: the 3.29 Atlas
has none.

poeplanner codes, and any code with a version above 6, are read with the poeplanner layout: a little-endian u16 count
at bytes 5–6, then little-endian u16 ids from byte 7. Any other version is refused with "Unsupported tree code
version N.".

The decoder keeps the ids in link order and drops duplicates. It keeps the start node (29045, which poe.ninja includes),
and the planner ignores it. Real poe.ninja links therefore count one more node than the page's "Total" points.

## When a site changes its links

1. Copy a few real links from the site, and note the date and the node total the page shows.
2. Add them to [tests/SmartAtlas.Tests/Fixtures/links.json](../tests/SmartAtlas.Tests/Fixtures/links.json) with
   `headerNodeCount` and `pageTotalPoints`, and run `dotnet test SmartAtlas.slnx -c Release`.
   `Decode_RealFixtures_MatchNodeCountShownOnPage` fails if the layout changed.
3. Change `TryFindCode` for a new address shape, or `TryDecode`/`TryReadOfficial` for a new byte layout. Add a test
   for the new form in `AtlasLinkTests.cs` and keep the old forms working.
4. Bump the mod version, add a CHANGELOG entry and update the link list in the mod README.

Never guess a layout from one link: confirm it against links whose node totals you can see on the page.
