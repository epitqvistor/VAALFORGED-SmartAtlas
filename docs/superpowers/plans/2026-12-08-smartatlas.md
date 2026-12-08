# SmartAtlas Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A `smartatlas` LocalExile/LECE mod that imports a poe.ninja Atlas tree link into Atlas 1, 2 or 3, shown as a tab inside AllTheCommands through a new ATC extension point.

**Architecture:** Pure, LocalExile-free logic (link decoder, import planner, JSON codec, tab flow) lives in the mod root `*.cs` and is unit-tested without the game. A thin server half glues it to public LocalExile Game members and the LECE HostRuleset channel (siphon-orb pattern). A thin client half registers a tab in ATC's `AppDomain` registry (`AllTheCommands.ExternalTabs.v1`), which a separate ATC PR adds.

**Tech Stack:** .NET 10 (SDK 10.0.404 pinned), C# latest, xUnit 2.9.3, LocalExile v0.7.3-beta sources, LECE 1.5.0 SDK, PowerShell CI on `windows-latest`.

**Spec:** `docs/superpowers/specs/2026-12-08-smartatlas-design.md` (read it before any task; section numbers below refer to it).

## Global Constraints

- Mod id `smartatlas`, folder `mods/smartatlas/`, author `Vaalytics`, `compatibleClientVersions: ["0.7.3-beta"]`, `kind: "feature"`, `depends: ["Game"]`, `leagues: "all"`.
- `nativeClient`: `required: false`, `sdkVersionRange: ">=1.5.0 <2.0.0"`, `supportedBuilds: ["3.29.3d","3.29.3c"]`, `assembly: "smartatlas.Client.dll"`, `depends: ["all-the-commands"]`, `rawAccess: false`, `serverHalf: { id: "smartatlas", minVersion: "1.0.0", supportsGracefulFallback: true, channelName: "smartatlas" }`.
- Forbidden: `rawAccess`, LECE `ServerBridge`, Harmony/IL, private reflection, HTTP, process spawning, writing outside `data/mods/smartatlas/`, committed binaries/scripts in `mods/`.
- Server compiles only against `GameServer.Modding`, `GameServer.Gateway`, `GameServer.Core`, `Modules/Core/Game`.
- Root `*.cs` files must not reference LocalExile or LECE types (they are compiled into server, client and tests).
- Settings defaults: `costMode: "paid"`, `allowValidPartApply: true`, `maxNodesPerImport: 300` (clamp 1..1000).
- Gold per removed node: `GameConstants` row `AtlasPassiveRespecCost`, 2000 when absent.
- Atlas start node `29045`; unlock flags: Atlas II `329`, Atlas III `331`.
- Wire JSON is camelCase, read case-insensitively; channel `smartatlas`.
- All mod files in English; every mod change bumps `version` and updates `CHANGELOG.md`; Conventional Commits `feat(smartatlas): …`; work on branch `feat/smartatlas-v1` (SmartAtlas repo) and `feat/external-tabs` (ATC repo) — `main` is protected.
- Never claim in-game behaviour; `TESTING.md` records only what was observed.

## Review Focus

1. Link pasted with surrounding whitespace, a trailing slash, `/full`, `?query` or `#search` → decodes the same tree (Task 2 test `Decode_IgnoresDecorations`).
2. Importing the tree that is already on the preset → "nothing to change", zero cost, Apply is a no-op success (Task 3 test `Plan_SameTree_IsNoOp`).
3. Player's tree changes between Preview and Apply (manual click, other import) → Apply refused with "tree changed, preview again", nothing written (Task 3 `Token_ChangesWhenPresetChanges`, Task 5 apply path check).
4. Imported tree needs more points than available only because removed nodes granted points (`SkillPoints`) → budget uses the *target* set's granted points, not the current one (Task 3 `Plan_BudgetCountsGrantedPointsOfTarget`).
5. Duplicate ids or the start node inside a link → deduplicated / start ignored, never counted as a point (Task 2 `Decode_DeduplicatesAndDropsNothingElse`, Task 3 `Plan_IgnoresStartNode`).

---

### Task 1: Repository scaffolding, mod skeleton and CI

**Files:**
- Create: `mods/Directory.Build.props` (copy of `D:\VAALFORGED\projects\Directory.Build.props`, with `LocalExileRoot` defaulting to `<dir above containing VAALYTICS_WORKSPACE>\build\LocalExile\` when that marker exists, else required; `OutputPath` default `$(MSBuildThisFileDirectory)..\out\Mods\Binaries\$(ModId)\`)
- Create: `mods/smartatlas/mod.json`, `settings.json`, `README.md` (stub: one-sentence description), `CHANGELOG.md` (`## 0.1.0 - unreleased`)
- Create: `mods/smartatlas/Server/smartatlas.csproj` (empty SDK project, like siphon-orb's)
- Create: `mods/smartatlas/Client/Directory.Build.props` and `Client/SmartAtlas.Client.csproj` (copy the pattern of `D:\VAALFORGED\projects\VAALFORGED\SCARAB-OVERHAUL\vaalforged-scarabs\Client\VaalforgedScarabs.Client.csproj`, ids changed to `smartatlas`, PackageReference version `1.5.0`)
- Create: `tests/SmartAtlas.Tests/SmartAtlas.Tests.csproj` (xUnit as ATC's tests; `<Compile Include="..\..\mods\smartatlas\*.cs" Link="Shared\%(Filename)%(Extension)" />`), `tests/SmartAtlas.Tests/SmokeTests.cs`
- Create: `SmartAtlas.slnx` listing the tests project only
- Modify: `mods.json` (entry matching `mod.json`, `type: "project"`, `path: "mods/smartatlas"`, `settings: true`), `.github/workflows/build.yml` (add `dotnet test SmartAtlas.slnx -c Release` after Build, always run when `tests/` exists), `.gitignore` (`out/` already)

**Interfaces:**
- Produces: buildable empty halves; test project that compiles every root `*.cs` of the mod.

- [ ] **Step 1:** `git switch -c feat/smartatlas-v1` in `D:\VAALFORGED\VAALFORGED-SmartAtlas`.
- [ ] **Step 2:** Write `SmokeTests.Manifest_IdMatchesFolder`: parse `mods/smartatlas/mod.json` (path via `AppContext.BaseDirectory` up to the repo root) and assert `id == "smartatlas"` and `nativeClient.rawAccess == false`.
- [ ] **Step 3:** Run `dotnet test SmartAtlas.slnx -c Release` → FAIL (files missing).
- [ ] **Step 4:** Create the files listed above with the Global Constraints values; server and client contain one placeholder class each (`SmartAtlasMod : IMod` with empty `Load`, `SmartAtlasClientMod : IClientMod` with empty `Load`) so the projects build.
- [ ] **Step 5:** Run `dotnet test SmartAtlas.slnx -c Release` → PASS; `dotnet build mods/smartatlas/Server/smartatlas.csproj -c Release` → 0 errors; `dotnet build mods/smartatlas/Client/SmartAtlas.Client.csproj -c Release` → 0 errors; `python D:\VAALFORGED\tools\validators\validate_mod.py D:\VAALFORGED\VAALFORGED-SmartAtlas\mods\smartatlas --build` → 0 errors.
- [ ] **Step 6:** Commit `feat(smartatlas): scaffold mod, tests and CI`.

### Task 2: Atlas link decoder (shared, pure)

**Files:**
- Create: `mods/smartatlas/AtlasLink.cs`
- Test: `tests/SmartAtlas.Tests/AtlasLinkTests.cs`, fixtures `tests/SmartAtlas.Tests/Fixtures/links.json`

**Interfaces:**
- Produces:
  - `enum AtlasLinkSource { PoeNinja, Official, PoePlanner, BareCode }`
  - `sealed record AtlasLink(AtlasLinkSource Source, string? League, int EncodingVersion, IReadOnlyList<ushort> Nodes, int ExtraSectionCount)` — `Nodes` distinct, in link order.
  - `static class AtlasLinkDecoder { static bool TryDecode(string? text, out AtlasLink? link, out string? error); }`
  - Error strings (exact): `"Paste an Atlas tree link."`, `"This is not an Atlas tree link from poe.ninja, pathofexile.com or poeplanner.com."`, `"The tree code in this link is damaged."`, `"Unsupported tree code version {v}."`, `"The link contains no Atlas nodes."`

- [ ] **Step 1 (controller, before dispatch):** capture real fixtures with the browser: one poe.ninja Atlas tree link (`https://poe.ninja/poe1/atlas-trees/<league>/tree/<code>`), one `pathofexile.com/fullscreen-atlas-skill-tree/<code>`, one poeplanner `atlas-tree/<code>`; store each with its date and the node count shown on the page in `links.json`. If a site cannot be reached, store none for it and note that in `TESTING.md`; never fabricate a "real" fixture.
- [ ] **Step 2:** Write tests: `Decode_RealFixtures_MatchNodeCountShownOnPage` (theory over `links.json`), `Decode_OfficialV6_Synthetic` (bytes `00 00 00 06 | 00 | 00 | 02 | 12 34 | 01 02 | 00 | 00`, base64url-encoded → nodes `[4660, 258]`, version 6, extra sections 0), `Decode_PoePlannerLittleEndian` (host poeplanner, header 5 bytes, count LE 2, ids LE → same ids), `Decode_IgnoresDecorations` (whitespace, trailing `/`, `/full`, `?x=1`, `#search` give identical nodes), `Decode_NinjaLeagueParsed` (`League == "<league segment>"`), `Decode_DeduplicatesAndDropsNothingElse` (repeated id appears once), `Decode_Errors` (null/empty, `https://example.com/x`, non-base64 code, truncated payload, version 99 → exact error strings), `Decode_EmptyTree_IsError`, `Decode_MasterySectionCounted` (v6 with one mastery pair → `ExtraSectionCount == 1`, nodes unaffected).
- [ ] **Step 3:** `dotnet test SmartAtlas.slnx --filter AtlasLinkTests` → FAIL.
- [ ] **Step 4:** Implement per spec §6.5 and pob-atlas `AtlasSpec.lua` `treeCode`/`DecodeURL`: drop query/fragment, pick the longest base64url path segment as the code, recognise host for `Source`, take the poe.ninja league from the segment after `atlas-trees`; versions 1–6 official layout (nodes start at byte 7 for v<4, 8 for v≥4; v≥5 count byte at index 6 (0-based) bounds the node list, then mastery count and pairs), poeplanner / version > 6 little-endian layout, else unsupported.
- [ ] **Step 5:** Tests PASS. Commit `feat(smartatlas): decode Atlas tree links`.

### Task 3: Import planner (shared, pure)

**Files:**
- Create: `mods/smartatlas/ImportPlanner.cs`
- Test: `tests/SmartAtlas.Tests/ImportPlannerTests.cs`, `tests/SmartAtlas.Tests/TestGraph.cs` (small synthetic graph builder)

**Interfaces:**
- Produces:
  - `readonly record struct AtlasNodeInfo(bool IsJustIcon, int GrantedPoints)` — granted points already resolved for the league mode by the caller.
  - `sealed record AtlasGraphView(IReadOnlyDictionary<ushort, HashSet<ushort>> Links, ushort Start, Func<ushort, AtlasNodeInfo?> Find)`
  - `enum PaymentKind { RespecPoints, Gold }`
  - `sealed record PlanRequest(int Preset, IReadOnlyList<ushort> Current, IReadOnlyList<ushort> Imported, bool PresetUnlocked, int Points, int ExtraSpent, bool ValidPartOnly, int MaxNodes)`
  - `sealed record ImportPlan(int Preset, IReadOnlyList<ushort> Target, IReadOnlyList<ushort> ToAllocate, IReadOnlyList<ushort> ToRemove, IReadOnlyList<ushort> Unknown, IReadOnlyList<ushort> Unreachable, int PointsAvailable, int PointsRequired, IReadOnlyList<string> Errors)` with `bool CanApply => Errors.Count == 0` and `bool IsNoOp => ToAllocate.Count == 0 && ToRemove.Count == 0`.
  - `sealed record CostQuote(int PaidRemovals, int RespecPointsNeeded, long GoldNeeded, bool CoveredByFreeReset, bool Free, bool CanPayRespec, bool CanPayGold)`
  - `static class ImportPlanner { static ImportPlan Plan(AtlasGraphView g, PlanRequest r); static CostQuote Quote(AtlasGraphView g, ImportPlan p, IReadOnlyList<ushort> current, int respecPoints, long gold, uint goldPerNode, bool freeResetAvailable, bool freeMode); static string Token(IReadOnlyList<ushort> preset); }`
  - Error strings (exact): `"Atlas {n} is locked."`, `"Atlas {n} does not exist."`, `"{k} node(s) do not exist in this version of the Atlas."`, `"{k} node(s) are not connected to the start."`, `"The tree needs {req} points; {avail} are available."`, `"The link has more than {max} nodes."`, `"Atlas {n} would be left empty."` (only preset 1 or 2, i.e. Atlas II/III).

- [ ] **Step 1:** Write tests over a synthetic graph (start S=29045 linked to A–B–C chain, D off C, E isolated, J icon-only, P granting 1 point): `Plan_ValidTree_ComputesDiff`, `Plan_SameTree_IsNoOp`, `Plan_UnknownNodes_RefusedUnlessValidPart`, `Plan_UnreachableNodes_RefusedUnlessValidPart`, `Plan_ValidPart_DropsNodesOnlyReachableThroughDropped` (unknown in the middle of a chain drops the tail as unreachable), `Plan_IgnoresStartNode`, `Plan_IconOnlyNode_IsUnknown`, `Plan_BudgetUsesTargetPlusExtraSpent`, `Plan_BudgetCountsGrantedPointsOfTarget`, `Plan_LockedPreset_Refused`, `Plan_PresetOutOfRange_Refused` (−1, 3), `Plan_LeavesAtlasIIEmpty_Refused` (preset 1, valid part empties it), `Plan_TooManyNodes_Refused` (MaxNodes 3, 4 imported), `Plan_Preset2_NeverMentionsOtherPresets` (plan has only `Preset` data), `Quote_PaidRemovalsExcludeStale` (removed node unreachable in current → free), `Quote_FreeResetCoversAll`, `Quote_FreeMode_IsFree`, `Quote_CanPayFlags` (respec 3 < needed 4 → `CanPayRespec == false`; gold 8000 with 4×2000 → `CanPayGold == true`), `Token_ChangesWhenPresetChanges` / `Token_IgnoresOrder`.
- [ ] **Step 2:** Run → FAIL.
- [ ] **Step 3:** Implement. Reachability = BFS from `Start` over target nodes (same rule as LocalExile `AtlasPassives.Reached`). Budget: `Target.Count + ExtraSpent <= Points + Σ GrantedPoints(Target)`. In valid-part mode drop unknown, then iterate: drop unreachable, recompute. Stale removal (free) = unknown, icon-only, off `Links`, or not reached in `current`. `Token` = lowercase hex of FNV-1a 64 over the sorted ids.
- [ ] **Step 4:** PASS. Commit `feat(smartatlas): plan Atlas imports`.

### Task 4: Wire contract and JSON codec (shared, pure)

**Files:**
- Create: `mods/smartatlas/SmartAtlasContract.cs`, `mods/smartatlas/SmartAtlasJson.cs`
- Test: `tests/SmartAtlas.Tests/SmartAtlasJsonTests.cs`

**Interfaces:**
- Consumes: `ImportPlan`, `CostQuote`, `PaymentKind` (Task 3).
- Produces (records with camelCase JSON names):
  - `static class SmartAtlasProtocol { const string ModId = "smartatlas"; const string ChannelName = "smartatlas"; }`
  - `sealed record PreviewRequest(int Preset, ushort[] Nodes, string Source, string? League)`
  - `sealed record PreviewResult(int Preset, bool CanApply, bool IsNoOp, string[] Errors, int Imported, int ToAllocate, int ToRemove, int PointsAvailable, int PointsRequired, ushort[] Unknown, ushort[] Unreachable, int RespecPointsNeeded, long GoldNeeded, bool CanPayRespec, bool CanPayGold, bool FreeReset, bool FreeMode, bool ValidPartAllowed, string Token)`
  - `sealed record ApplyRequest(int Preset, ushort[] Nodes, bool ValidPartOnly, PaymentKind Payment, string Token)`
  - `sealed record ApplyResult(int Preset, bool Success, bool Verified, string Message, int Allocated, int Removed)`
  - `static class SmartAtlasJson { static string Write(PreviewResult r); static string Write(ApplyResult r); static bool TryReadPreviewRequest(string json, out PreviewRequest? r); static bool TryReadApplyRequest(string json, out ApplyRequest? r); static PreviewResult ToPreview(ImportPlan p, CostQuote q, int importedCount, bool validPartAllowed, string token); }` — uses `Utf8JsonWriter`/`JsonDocument` only (no STJ reflection, so no type caching in the collectible context, as siphon-orb).
- [ ] **Step 1:** Tests: `Json_RoundTrip_ApplyRequest`, `Json_PreviewResult_IsCamelCase` (contains `"pointsRequired"`), `Json_CaseInsensitiveRead`, `Json_RejectsMissingFields`, `Json_RejectsNodeCountAbove1000`, `Json_PaymentAsString` (`"respecPoints"` / `"gold"`).
- [ ] **Step 2:** FAIL → implement → PASS. Commit `feat(smartatlas): wire contract`.

### Task 5: Server half

**Files:**
- Create: `mods/smartatlas/Server/SmartAtlasMod.cs`, `Server/NativeBridgeProtocol.cs` (adapted from `references/LocalExile-Mods/mods/siphon-orb/Server/NativeBridgeProtocol.cs`: channel `smartatlas`, message types `PreviewRequest`/`ApplyRequest` in, `PreviewResult`/`ApplyResult` out), `Server/AtlasState.cs`, `Server/SmartAtlasSettings.cs`, `Server/ChatCommand.cs`
- Modify: `mods/smartatlas/CHANGELOG.md`

**Interfaces:**
- Consumes: Tasks 2–4.
- Produces:
  - `sealed class SmartAtlasSettings { string CostMode = "paid"; bool AllowValidPartApply = true; int MaxNodesPerImport = 300; SmartAtlasSettings Clamped(); bool Free => CostMode == "free"; }` loaded with `IModContext.Settings<SmartAtlasSettings>()`.
  - `static class AtlasState` (only file touching Game members): `AtlasGraphView Graph(Player p)` (from `Game.AtlasPassiveNodes.Links`, `StartGraphId`, `Find`, granted points by `LeagueFor(p).HardMode`); `bool Unlocked(Player p, int preset)` (preset 0, or non-empty, or `LeagueQuestFlags` contains 329/331); `uint GoldPerNode()` (`ClientTables` `GameConstants`/`AtlasPassiveRespecCost`, else 2000); `PreviewResult Preview(Player p, PreviewRequest r, SmartAtlasSettings s)`; `Task<ApplyResult> Apply(Player p, ApplyRequest r, SmartAtlasSettings s)`.
  - Apply algorithm: re-plan from the live preset; refuse if `Token(current) != r.Token` (`"Your Atlas tree changed; preview again."`), if `!plan.CanApply`, if `ValidPartOnly && !s.AllowValidPartApply`, or payment cannot be met. Inside one `Saves.Atomically`: spend respec (`Game.SetAtlasRespecPoints`) or gold (`Game.PersonalStashOf(p).TrySpendGold`), clear the free reset when used (`Game.SetAtlasFreeReset(p,false)`), `Game.SaveAccountAtlasPassives(p, nextPresets, p.Character.AtlasPassivePoints)` with only `r.Preset` replaced. Then set `p.Character.AtlasPassives[preset]`, `await Game.SendAtlasSlots(p, "smartatlas import")`, send gold when spent. Verify per spec §5.9 with a freshly fetched `Game.PersonalStashOf(p)` and `Game.LoadAccountAtlasPassives`. No-op plan → success without a transaction.
  - Chat: `/smartatlas preview <1|2|3> <link>`, `/smartatlas apply <1|2|3> [valid] [respec|gold]`, `/smartatlas help`; the last preview per player kept in a `ConditionalWeakTable<Player, (PreviewRequest, string Token)>`; replies are the preview/apply text.
- [ ] **Step 1:** Implement `SmartAtlasMod.Load`: settings, bridge, `GameEvents.Packet(InstanceRulesets.ActionId)`, `GameEvents.PlayerLeaving`, `GameEvents.Command(owner, "smartatlas", "/smartatlas preview|apply|help (import an Atlas tree link)", …)`; `Dispose` releases every handle and clears tables (siphon-orb `SiphonOrbMod` pattern).
- [ ] **Step 2:** Confirm no official mod in `references/LocalExile-Mods/mods` registers a `smartatlas` command (`grep -rn '"smartatlas"'`) → none.
- [ ] **Step 3:** `dotnet build mods/smartatlas/Server/smartatlas.csproj -c Release` → 0 warnings, 0 errors; `validate_mod.py … --build` → 0 errors; `dotnet test` still PASS.
- [ ] **Step 4:** Commit `feat(smartatlas): server import and apply`.

### Task 6: ATC external-tab extension point (AllTheCommands repo)

**Files (in `D:\VAALFORGED\AllTheCommands`, branch `feat/external-tabs`):**
- Create: `src/Client/Ui/ExternalTabs.cs`, `src/Client/Ui/ExternalTabPage.cs`
- Modify: `src/Client/AllTheCommandsClientMod.cs` (`TabFactories` appends `ExternalTabs.Factories()`; `Load` calls `ExternalTabs.PublishHost(status)`; unload calls `ExternalTabs.WithdrawHost()`), `mod.json` + `mods.json` version `1.3.0`, `README.md` section "Tabs from other mods", changelog in README/release notes as ATC does
- Test: `tests/Client.Tests/ExternalTabsTests.cs`

**Interfaces:**
- Produces (the `.v1` contract, BCL/SDK types only):
  - key `"AllTheCommands.ExternalTabs.v1"` → `ConcurrentDictionary<string, object>`; created under `lock (AppDomain.CurrentDomain)` if absent; never removed.
  - entry `"host"` → `Action<string>` (footer status); entry `"tabs"` → `ConcurrentDictionary<string, object>` mod id → `ValueTuple<string, Action<IUiControl>, Action, Action<float>, Action>` = (Title, Build, Shown, Frame, Closed).
  - `static class ExternalTabs { const string Key; static ConcurrentDictionary<string, object> Registry(); static void PublishHost(Action<string> status); static void WithdrawHost(); static IEnumerable<Func<MainWindow, ITabPage>> Factories(); }`
  - `ExternalTabPage : ITabPage` wraps one descriptor; every delegate call in try/catch → `Context.Logger.Warn` and the page shows "This tab failed: <message>".
- [ ] **Step 1:** Tests: `Registry_CreatedOnce_SharedAcrossCalls`, `PublishHost_ThenWithdraw_KeepsTabs`, `Factories_OrderedByModId_AfterOwnTabs`, `ExternalTabPage_SwallowsBuildException`, `Registry_IgnoresMalformedDescriptor` (value of another type is skipped).
- [ ] **Step 2:** FAIL → implement → PASS (`dotnet test AllTheCommands.slnx -c Release`).
- [ ] **Step 3:** Commit `feat(all-the-commands): tabs from other mods (ExternalTabs.v1)`. Push branch and open a PR only after the user says so.

### Task 7: Client half — Smart Atlas tab

**Files:**
- Create: `mods/smartatlas/SmartAtlasFlow.cs` (shared, pure), `Client/AtcTabs.cs` (same `.v1` contract code, own copy), `Client/SmartAtlasTab.cs`, `Client/SmartAtlasClientMod.cs` (replace placeholder)
- Test: `tests/SmartAtlas.Tests/SmartAtlasFlowTests.cs`

**Interfaces:**
- Consumes: Tasks 2, 4, 6 contract.
- Produces:
  - `enum FlowState { Idle, Importing, PreviewReady, Applying, Success, Error }`
  - `sealed class SmartAtlasFlow { FlowState State; int? TargetPreset; AtlasLink? Link; PreviewResult? Preview; string Status; bool CanImport; bool CanApply; bool CanApplyValidPart; PreviewRequest? BeginImport(string text, int preset); void OnPreview(PreviewResult r); ApplyRequest? BeginApply(bool validPart, PaymentKind pay); void OnApply(ApplyResult r); void SelectPreset(int preset); void Clear(); }` — `SelectPreset` after a preview returns to Idle (preview is per preset); `BeginImport`/`BeginApply` return null while Importing/Applying (no double submission).
  - Status texts (exact): Idle `"Waiting for an Atlas URL."`, Importing `"Reading and validating the imported tree."`, PreviewReady `"The tree is valid and ready to apply."` (or the first error), Applying `"Configuring Atlas {n}."`, Success `"Atlas {n} successfully configured."`, Error = server/decoder message.
  - `SmartAtlasTab.Build(IUiControl page)`: header labels `SMART ATLAS` / `Import and automatically configure your Atlas Tree.`; text box via `context.Game.Ui.CreateControl(page, UiControlKind.TextBox, "sa_url")` cast to `ITextBox` (placeholder `Paste your PoE Ninja Atlas URL here...`); buttons Clear, Import, Atlas 1/2/3 (selected one highlighted), `IMPORT AND APPLY ATLAS`, `Apply valid part only` (hidden unless allowed), payment combo (respec points / gold); preview labels per spec §6.3 using `—` for missing values; colours/spacing copied from ATC `Theme` values.
  - `SmartAtlasClientMod.Load`: `context.Net.On<PreviewResult>`, `On<ApplyResult>` (tracked), register descriptor `"smartatlas"` in `AtcTabs`; `Dispose`: unregister first.
- [ ] **Step 1:** Flow tests: `Flow_Import_ThenPreview_ThenApply_Success`, `Flow_DoubleImport_Ignored`, `Flow_DoubleApply_Ignored`, `Flow_InvalidLink_ErrorWithDecoderMessage`, `Flow_ApplyDisabledWhenPreviewHasErrors`, `Flow_ValidPartOnlyWhenAllowedAndNeeded`, `Flow_SelectOtherPreset_ResetsPreview`, `Flow_Atlas2Selected_RequestsCarryPreset1` (0-based 1), `Flow_ApplyFailure_ShowsServerMessage`.
- [ ] **Step 2:** FAIL → implement flow → PASS.
- [ ] **Step 3:** Implement tab, client mod and `AtcTabs`; `dotnet build Client/SmartAtlas.Client.csproj -c Release` → 0 errors; `validate_mod.py --build` → 0 errors.
- [ ] **Step 4:** Commit `feat(smartatlas): Smart Atlas tab in AllTheCommands`.

### Task 8: Documentation, release metadata, end-to-end checks

**Files:**
- Modify: `mods/smartatlas/README.md` (spec §9 list, settings table, chat commands, "verified" meaning §5.9, needs ATC ≥ 1.3.0, LocalExile 0.7.3-beta), `CHANGELOG.md` (`## 1.0.0`), `mod.json` + `mods.json` version `1.0.0`, root `README.md` Mods table
- Create: `docs/IMPORTER.md` (link layouts, where each site puts the code, how to add a new layout + fixture), `mods/smartatlas/TESTING.md` (unit results; in-game checklist from spec §8, all "not run yet")
- [ ] **Step 1:** Run `dotnet test SmartAtlas.slnx -c Release`, both builds, `validate_mod.py --build`, and the CI mods.json check locally (`pwsh` block from `build.yml`) → all pass; record counts in `TESTING.md`.
- [ ] **Step 2:** `D:\VAALFORGED\tools\utilities\deploy_mod.ps1 -Mod D:\VAALFORGED\VAALFORGED-SmartAtlas\mods\smartatlas -WhatIf` → shows target paths, no errors (no real deploy without the user).
- [ ] **Step 3:** Commit `docs(smartatlas): README, importer guide and test log`; push and open the PR only after the user says so; CI `build` must pass.
