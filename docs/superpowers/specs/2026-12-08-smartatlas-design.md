# VAALFORGED: SmartAtlas — design

Date: 2026-12-08. Status: draft, awaiting approval.
Targets: LocalExile 0.7.3-beta (server), LECE 1.5.0 (client), PoE client 3.29.3c/d.
Repositories: `epitqvistor/VAALFORGED-SmartAtlas` (this mod, id `smartatlas`) and `epitqvistor/AllTheCommands` (ATC, host of the tab).

## 1. Intent

A player pastes a poe.ninja Atlas tree link, picks Atlas 1, 2 or 3, sees exactly what would change, confirms, and the
server rebuilds that one Atlas preset to match the link. It lives as a **Smart Atlas** tab inside the AllTheCommands
window, but ships as its own mod in its own repository so Waypoint installs and versions it separately.

The source specification is the user's "VAALFORGED SMART ATLAS — AllTheCommands LECE GUI Extension" brief (pasted in
the design conversation); this document records how it will be built and the decisions taken on top of it.

## 2. Goals, non-goals, anti-goals

Goals
- Smart Atlas tab in the ATC window: URL input, Clear, Import, Atlas 1/2/3 selector, preview, **IMPORT AND APPLY ATLAS**.
- Offline decoding of poe.ninja / pathofexile.com / poeplanner atlas links (no HTTP, no HTML scraping).
- Server-side validation against the Atlas graph of the running LocalExile, the point budget, tree locks and respec cost.
- One atomic change of exactly one preset, then a re-read of the saved state to verify it.
- Clear states: Idle, Importing, Preview ready, Applying, Success, Error; no double submission.

Non-goals
- No standalone window. Without ATC installed the mod shows nothing (a chat fallback is allowed, see §6.4).
- No tree planner/editor, no path finding to "fill" missing nodes, no node substitution.
- No changing which preset is active; no changes to the other two presets.

Anti-goals (a failure even if it "works")
- Reporting success without a verified server state.
- Silently skipping, substituting or partially applying nodes without the player's explicit choice.
- Bypassing the server's Atlas rules (connectivity, budget, locks) or charging nothing when the settings say "paid".
- Breaking any existing ATC tab or leaving ATC holding references to an unloaded SmartAtlas (hot reload must collect it).

## 3. Constraints

- `smartatlas` must pass the LocalExile-Mods rules (`references/LocalExile-Mods/AGENTS.md`): strict `Server/` / `Client/`
  split, no Harmony/IL, no private reflection, **no `rawAccess`, no LECE `ServerBridge`**, data only in
  `data/mods/smartatlas/`, clean `/mod_reload smartatlas` and `/mod_disable smartatlas`.
- ATC itself already uses `rawAccess` and `ServerBridge`; that is ATC's business. SmartAtlas must not depend on either.
- LECE loads every client mod in its own collectible `AssemblyLoadContext` and shares only `LocalExile.Client.Sdk`
  (`build/LocalExile-ClientExtender/src/LocalExile.Client.Host/Loading/ClientModLoader.cs`, `ClientModLoadContext.Load`).
  SmartAtlas therefore cannot use ATC's types (`ITabPage`, `MainWindow`); the contract between them may use only BCL and
  SDK types. LECE has no official inter-mod service on `IClientContext`.
- Server code compiles against LocalExile `src/GameServer.Modding`, `GameServer.Gateway`, `GameServer.Core` and
  `Modules/Core/Game` only (workspace `projects/Directory.Build.props`). The Atlas click handlers
  (`AtlasFeature.ChangeAtlasPassive`, `RefundAllAtlasPassives`, `TreeUnlocked` in `Modules/Core/World/Atlas`) are **not**
  reachable; their rules are re-applied from public Game/Gateway members (§7).
- Everything in English in mod files; version bump + CHANGELOG on every change; Conventional Commits.

## 4. Approaches considered

| | Approach | Trade-off | Decision |
|---|---|---|---|
| A | Extension point in ATC (a registry of external tabs in `AppDomain` data, BCL/SDK types only) + separate `smartatlas` mod | Two PRs; cross-ALC care on reload; but SmartAtlas stays an installable, separately versioned, rules-compliant mod | **Chosen** by the user |
| B | SmartAtlas repo as a git submodule compiled into ATC's client DLL | Simplest technically; the repo is not a mod, Waypoint cannot install it, every change needs an ATC release | Rejected |
| C | Code directly in the ATC repo | Matches the brief literally; no separate repo | Rejected: user wants a separate repo |

Precedent for A's mechanism: LECE's own `GatewayBridgeBus` shares state across load contexts through
`AppDomain.CurrentDomain.GetData/SetData` with BCL-only types.

## 5. Decisions taken in the conversation

1. **Architecture**: approach A.
2. **Respec cost**: a setting. Default *paid*, exactly as manual refunds; a switch allows *free* import.
3. **Unknown or unreachable nodes**: refuse by default; the player may explicitly force "Apply valid part only".

Calls made after the builder check (proposed by Claude, open to correction by the user):

4. **Payment mirrors the game's per-node choice**: the preview shows both prices and the player picks
   *respec points* (one per removed node, all of them) or *gold* (per node at `AtlasPassiveRespecCost`), like the
   game's gold flag on a single refund. No mixing (the game never mixes within one refund-all either).
5. **One-off free reset**: if the account has it, removals are free (as "free reset, then allocate") and the import
   consumes it, exactly as the first manual allocation would (`AtlasModule.cs` ~1343, ~1424).
6. **URL input without `rawAccess`**: SmartAtlas creates its own text box in code
   (`IUiService.CreateControl(parent, UiControlKind.TextBox)`) and reads it through LECE's `ITextBox.Text`. Whether that
   works on 3.29.3d for a code-created box is **unverified** (LECE rejects .ui-loaded boxes there). If it does not,
   the always-available path is the chat command `/smartatlas <url>`, decoded by the server (§6.4); the tab then shows
   the preview and the apply controls without a working text field. ATC's raw-memory text reading is not used.
7. **Registry lifetime**: survives either side's hot reload (§6.1).
8. **Atlas II/III lock**: read from league quest flags 329/331 or a non-empty preset (§7); an Apply that would leave
   Atlas II or III empty is refused, because the mod cannot re-sync the tree flags (`SyncTreeFlags` is internal).
9. **Verification**: after `Saves.Atomically` commits, the stash is fetched again (`PersonalStashOf`, never a kept
   reference) and the three presets are compared with the expected ones, plus the in-memory
   `player.Character.AtlasPassives`. This checks LocalExile's committed account cache; no public API re-reads the
   database, so "verified" means "committed transaction + cache matches", and the README says so.

## 6. Client

### 6.1 ATC extension point (PR to AllTheCommands)

ATC publishes, at client mod load, a registry under the `AppDomain` key `AllTheCommands.ExternalTabs.v1`:
a `ConcurrentDictionary<string, object>` holding
- `"host"`: services ATC offers to external tabs, as delegates over BCL/SDK types only: set the window footer status
  (`Action<string>`). **No text-box delegates**: ATC reads text boxes through `rawAccess` (`TextBoxText.cs`), and
  SmartAtlas must not lean on that (builder-check finding; decision §5.6).
- `"tabs"`: a `ConcurrentDictionary<string, object>` keyed by mod id; each value is a tab descriptor of
  BCL/SDK types: title, `Action<IUiControl>` build, `Action` shown, `Action<float>` frame, `Action` closed.

Lifetime (decision §5.7): the registry dictionary is created once per process by whichever mod gets there first
(`GetData`, else create and `SetData` under a lock), and is **never removed**. ATC replaces `"host"` on load and
removes only `"host"` on unload; each external mod adds its descriptor on load and removes it on unload. LECE reloads
one mod at a time without reloading dependents (`ClientModLoader.ReloadModAsync`), so this keeps the Smart Atlas tab
alive across an ATC hot reload and vice versa. Nothing in the dictionary may reference ATC types or SmartAtlas types
other than through the delegates, and each side removes its own entries before its context unloads.

ATC reads `"tabs"` each time its window opens and appends one tab per descriptor after its own tabs, wrapping
each delegate call in try/catch (a faulting external tab never breaks ATC; it is logged and skipped). The contract is
versioned by the key suffix (`.v1`); a later incompatible change uses `.v2`.

ATC version bump, CHANGELOG, README section "Tabs from other mods", unit tests for the registry wrapper.

### 6.2 SmartAtlas client mod

- `mod.json` `nativeClient` block: `depends: ["all-the-commands"]` so LECE loads it after ATC; `rawAccess: false`;
  `serverHalf.id: "smartatlas"` with its own channel `smartatlas`.
- On load: wait for ATC's registry (it exists once ATC loaded); register the descriptor under `"smartatlas"`.
  On dispose: remove the descriptor first, then release everything, so the collectible context can be collected.
- If ATC is missing or disabled, LECE does not load SmartAtlas's client half at all (dependency pruning in
  `ClientModLoader`), so there is no client UI; the server half still offers the `/smartatlas` chat commands.

### 6.3 Tab layout

```
SMART ATLAS
Import and automatically configure your Atlas Tree.
[ Paste your PoE Ninja Atlas URL here...            ] [Clear] [Import]
Target:  ( Atlas 1 )  ( Atlas 2 )  ( Atlas 3 )
Preview ------------------------------------------------------------
 Source            poe.ninja · league "<league>" · code v6
 Destination       Atlas 2 (unlocked)
 Imported nodes    112      Points required 112 / available 115
 To allocate        64      To remove        40
 Respec cost       40 respec points (or 80,000 gold)  | free (setting)
 Problems          3 unknown nodes · 1 unreachable   [list...]
 [ IMPORT AND APPLY ATLAS ]      [ Apply valid part only ]
Status: Preview ready
```

Unavailable fields (e.g. a link without league) show `—` with a tooltip, never a made-up value. Styling, fonts, spacing
and controls follow ATC's `Theme`, `ScrollingList`, `Dropdowns` conventions (reused through look-alike code in SmartAtlas,
since ATC's types are not shareable).

### 6.4 URL entry

Primary: the tab's own code-created text box (§5.6). Fallback, always available: chat command
`/smartatlas <url>` (the name collides with no official mod command) that sends the same Import request and opens the
preview in the tab if ATC is present, otherwise replies in chat with the text preview and `/smartatlas apply <1|2|3>`.
Builder: confirm `/smartatlas` does not collide with commands of mods in LocalExile-Mods before release.

### 6.5 Link decoding (shared root `*.cs`, used by client and by the server's chat command; offline, pure, unit-tested)

Accepted forms (query and fragment dropped):
- `https://poe.ninja/poe1/atlas-trees/<league>/tree/<code>` with optional `/full`;
- `https://www.pathofexile.com/fullscreen-atlas-skill-tree/<code>`;
- `https://poeplanner.com/atlas-tree/<code>`; a bare `<code>`.

`<code>` is base64url of the official tree format: u32 big-endian encoding version, class, ascendancy, then (v4+)
a node count byte and big-endian u16 node ids (v≥5 adds trailing sections, e.g. masteries). poeplanner codes use a
5-byte header and little-endian u16. Node ids are `PassiveSkillGraphId`, the same ids LocalExile's `AtlasPassives` keys.
Source of this layout: the open pob-atlas importer (`src/Classes/AtlasSpec.lua`, `DecodeURL`, pob-atlas v0.5).
**Must be confirmed against real links before release**: the test suite includes fixtures copied from live poe.ninja,
pathofexile.com and poeplanner pages (documented in `TESTING.md` with the date taken). Unknown versions, bad base64,
truncated payloads and non-matching hosts produce named errors. Mastery/extra sections: decoded; if non-empty they are
reported as "not supported by the Atlas in 3.29" and never applied.

The link carries no tree version. Compatibility is judged only by validating node ids against the server's graph;
the poe.ninja league name is shown as information.

## 7. Server (`smartatlas` server half)

Messages on the `smartatlas` channel (own `NativeBridgeProtocol`-style class, as official `siphon-orb`):
`PreviewRequest(preset, nodeIds, source)` → `PreviewResult`; `ApplyRequest(preset, nodeIds, mode: full|validPart, previewToken)` → `ApplyResult`.
The client sends decoded ids, never trusted counts; the server recomputes everything on Apply (the preview token only
detects that the preset changed meanwhile, in which case Apply is refused with "tree changed, preview again").

Validation (all from public members):
- preset 0..2 exists (`player.Character.AtlasPassives`);
- preset unlocked: index 0, or the preset already has nodes, or league quest flag 329 (Atlas II) / 331 (Atlas III) is
  set on `player.Character.LeagueQuestFlags` — a copy LocalExile's internal `ApplyTreeFlags` keeps of `TreeUnlocked`
  (whose `AtlasProgress.BonusCompleted` a mod cannot reach); an Apply that leaves preset 1 or 2 empty is refused (§5.8);
- each id: `Game.AtlasPassiveNodes.Find(id)` exists, is not the start node (`AtlasPassives.StartGraphId`), not `IsJustIcon`;
- structure: every target node reached from the start through target nodes (`AtlasPassives.IsReached` over
  `AtlasPassiveNodes.Links`); unreachable ones are reported;
- budget: `targets.Count + GameEvents.ResolveAtlasExtraPointsSpent(player, preset) <= AtlasPassiveNodes.Budget(points, targets, hardMode)`;
- cost (paid mode): removed nodes that are connected and real (the server's "stale" rule makes others free) are
  paid either all in respec points (`Game.AtlasRespecPoints` / `SetAtlasRespecPoints`) or all in gold
  (`AccountStash.TrySpendGold`, per node `GameConstants.AtlasPassiveRespecCost` from `ClientTables`, 2000 if absent,
  as LocalExile does), as the player chose in the preview (§5.4); free when the one-off free reset is available (§5.5).
  Not enough → refused.

`full` mode refuses if any id is unknown or unreachable; `validPart` drops them (and anything only reachable through
them), re-validates, and applies the rest.

Apply = one `Saves.Atomically` block: spend respec points/gold, `Game.SaveAccountAtlasPassives(player, nextPresets, points)`
with only the chosen preset replaced; then update `player.Character.AtlasPassives[preset]` in memory, send
`Game.SendAtlasSlots(player, "smartatlas")` (and `InstanceEntities.Gold` when gold was spent). Then **verify** as
in §5.9; `ApplyResult` reports success only on an exact match, otherwise the mismatch. If the atomic block fails
nothing was written, and the stash object is fetched again for any later step (LocalExile marks it stale).

Settings (`settings.json`, validated/clamped): `costMode` (`paid` | `free`, default `paid`), `allowValidPartApply`
(default `true`), `maxNodesPerImport` (default 300, safety clamp).

Missing server API to watch for: if a public way to apply a whole validated preset is wanted instead of re-applying
the rules, that is a LocalExile general hook (label `Requires LocalExile Update`); not needed for v1.

## 8. Testing

Unit tests in this repository (xUnit, run in CI): link decoder (valid poe.ninja/official/poeplanner, invalid,
unsupported version, truncated, empty tree), diff/cost/budget/connectivity/lock logic as pure functions over a small
synthetic graph plus a fixture of the 3.29 Atlas graph exported from `client.db` (read-only) if licensing allows,
Atlas 1/2/3 selection, replacing an existing tree, importing the same tree twice (no-op, zero cost), forced partial
apply, "Atlas 2 never touches 1 and 3", failed atomic save leaves state untouched, preview token mismatch.
ATC registry wrapper tests live in ATC. In-game behaviour (tab appears, apply works, reload/disable clean) is
**unverified until the user tests it**; results go to `TESTING.md` only as observed.

## 9. Documentation

`mods/smartatlas/README.md`: opening the tab, getting a link from poe.ninja, import/preview/apply, Atlas 1/2/3,
supported links, settings, limitations (3.29 vs current tree, no masteries, needs ATC), chat fallback, LocalExile and
ATC versions. `docs/IMPORTER.md`: the link format and how to update the decoder when poe.ninja changes it.

## 10. Left to the builder

Exact class layout, message byte format, how SmartAtlas reproduces ATC's look without sharing types, test project
layout, CI additions to `build.yml` (test step), wording of error messages.
