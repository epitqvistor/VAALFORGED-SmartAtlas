# Smart Atlas

> [!IMPORTANT]
> **Smart Atlas is an add-on for [All The Commands](https://github.com/epitqvistor/AllTheCommands) and does not work
> on its own.** It has no window of its own: it adds a **Smart Atlas** tab to the All The Commands window (F8).
> Install **All The Commands 2.8.0 or later** first, then Smart Atlas.

Imports an Atlas passive tree from a poe.ninja link into Atlas 1, 2 or 3, and saves and restores copies of your own
trees, previewing every change first, from a Smart Atlas tab in All The Commands.

## Requirements

- **[All The Commands](https://github.com/epitqvistor/AllTheCommands) 2.8.0 or later** (the tab lives in its window,
  and reads the name box through it). Install it first, from Waypoint's **Browse** panel (`epitqvistor/AllTheCommands`)
  or from its release.
- LocalExile 0.7.3-beta to 0.9.1-beta, game 3.29.3c or 3.29.3d.
- LECE 1.6.11 or later, enabled in Waypoint (**Settings → Enable LECE client extender**).

Without All The Commands, LECE does not load Smart Atlas's client half (it depends on `all-the-commands`), so there is
no tab; only the chat commands below still work.

## Using the tab

1. On [poe.ninja](https://poe.ninja/poe1/atlas-trees), open an Atlas tree and copy the page's address.
2. Open All The Commands (F8 or the **Commands** button) and choose the **Smart Atlas** tab.
3. Choose the target: **Atlas 1**, **Atlas 2** or **Atlas 3** (the chosen one is red).
4. Click **Paste link**. The tab reads the link from the clipboard and previews it at once.
5. Read the preview: the middle panel lists what the tree spends its points on, by mechanic, keystone and map bonus. Under
   the status are the source and league, how many nodes are imported, added and removed, the points the tree needs
   against those you have, what removing nodes costs, and any problems. A value the link or the
   server did not give is shown as `—`.
6. Click **Import and apply to Atlas n**, then click it again (**Click again to apply to Atlas n**) to apply. Any other
   click cancels the confirmation. Only the chosen Atlas changes; the other two are never touched.

**Reset Atlas n to empty** previews emptying the target Atlas: every node is refunded at the usual price (respec
points or gold, or free with the free reset). Confirm it with the same two clicks. **Clear** empties the link and the
preview. Choosing another Atlas previews the same tree there again. The status line
(and the All The Commands footer) says what is happening: *Waiting for an Atlas URL*, *Reading and validating the
imported tree*, *Ready: 118 points, all valid*, *Configuring Atlas n*, *Atlas n successfully configured*, or the
error.

### My saved trees

The right panel keeps copies of your own trees, so you can switch between them without a link:

- Type a name (for example `Abyss`) and click **Save**: the target Atlas chosen on the left is saved as it is now.
  Saving under an existing name replaces that tree. Without a name it is named like `Atlas 2 · 2026-12-08 14:05`.
  Up to 10 trees.
- Enter in the name box (LECE 1.8.0 or later) saves too, but only under a new name: it never replaces a tree.
- **Load** previews a saved tree into the target Atlas. Applying it is the same as a link: same checks, same price,
  same two clicks.
- **Delete** turns into **Sure?**; click it again to delete.

Saved trees belong to your account in the current league (all its characters see them). They are kept by the server in
the account stash's mod data (`smartatlas.saved`), not in the game install.

### What the server checks

Before anything changes, the server checks the tree against its own Atlas (the same rules as clicking the tree by
hand): every node must exist in this version of the Atlas and not be an icon, every node must connect to the start
through other imported nodes, and the target Atlas must be unlocked (Atlas II and III unlock with the bonus maps). A
tree bigger than your Atlas points (plus the points its nodes grant) is cut to what they allow, nearest the start
first, and the preview says how many nodes are left out; no points are added. A tree that would leave an Atlas empty
is refused (except **Reset Atlas n to empty**).

If the only problem is nodes the Atlas does not know or cannot reach, and the server allows it, **Preview valid part
only** shows the preview without those nodes. You can then apply that preview the same way.

### Cost

By default an import costs what doing it by hand costs: each removed node that was really allocated costs one Atlas
respec point, or the gold rate per node (`AtlasPassiveRespecCost`, 2000 gold) if you choose **Pay with: gold**.
Allocating is free. Nodes that were already stale (cut off or no longer on the Atlas) are removed for free. If your
account has its one-off free reset, the import uses it and removals cost nothing. Like the game, any allocation spends
that free reset. With the `costMode` setting at `free`, imports cost nothing.

The preview's price is part of what you confirm. If your Atlas tree or the price changes before you apply (for example
the free reset was spent elsewhere), the import is refused with nothing charged, and you preview again. An import you
cannot pay for with either respec points or gold is shown as a problem and cannot be applied.

### "Successfully configured"

Success is reported only when the save transaction committed and the Atlas presets read back from the account stash
match what was planned. The check reads the server's cached stash, not the database file directly. If the read-back
does not match, the tab says the tree was saved but could not be confirmed, and you should reopen the Atlas to check.

## Chat commands

For players without the tab (no All The Commands, or a client without LECE):

| Command | What it does |
|---|---|
| `/smartatlas preview <1\|2\|3> <link>` | Shows the preview for that Atlas in chat. |
| `/smartatlas apply <1\|2\|3> [valid] [respec\|gold]` | Applies the last preview of that Atlas. `valid` first shows the valid-part preview; repeat the command to apply it. Pays with respec points unless `gold` is given. |
| `/smartatlas help` | Lists the commands. |

## Supported links

- `https://poe.ninja/poe1/atlas-trees/<league>/tree/<code>` (also with `/full` or `#i=0`)
- `https://www.pathofexile.com/fullscreen-atlas-skill-tree/<code>` or `…/atlas-skill-tree/<code>`, with or without a
  game version segment (`…/3.24.0/<code>`)
- `https://poeplanner.com/atlas-tree/<code>`
- a bare tree code

See [docs/IMPORTER.md](../../docs/IMPORTER.md) for the format.

## Settings

| Setting | Default | Meaning |
|---|---|---|
| `costMode` | `paid` | `paid`: removing nodes costs respec points or gold as by hand. `free`: imports cost nothing. |
| `allowValidPartApply` | `true` | Offer **Preview valid part only** when a link has unknown or unreachable nodes. |
| `maxNodesPerImport` | `300` | Links with more nodes are refused (1 to 1000). |

## Limitations

- The server runs the 3.29 Atlas. A tree from a later league may name nodes this Atlas does not have; they are listed
  as unknown, never swapped for other nodes.
- Masteries in a link are not part of the 3.29 Atlas and are never applied (the preview notes them).
- The tab needs All The Commands 2.8.0+. Its `.ui` layout is served only to mods Waypoint has built (they are in its
  ledger); a mod copied by hand shows no layout. The 1.1.0 tab, saved trees, the apply flow in game, and hot reload have
  **not been tested in game yet**: see [TESTING.md](TESTING.md).

## License

MIT. The NMOD envelope layout follows the official LocalExile-Mods server bridges (Apache-2.0).
