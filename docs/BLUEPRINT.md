# HOLLOW CROWN: MOBA blueprint for Unity

> An original 5v5 lane-battle game in the genre that League of Legends and Dota made popular.
> **Not a League of Legends remake.** No Riot names, characters, maps, art, sounds or UI layouts.
> The genre's mechanics (lanes, towers, minion waves, last-hitting, items, fog of war) are shared
> across the genre and are fine to use. Its identity has to be our own: see [§13 Naming](#13-naming-and-identity).

Confidence tags used in this document:
**[Certain]** = documented or verified · **[Likely]** = strong inference or industry practice ·
**[Guessing]** = an informed default that must be checked or measured before you rely on it.

---

## 0. The hard truths first

1. **[Certain] An agent loop cannot "finish" this game.** League of Legends has been built by hundreds of
   people over 15+ years. A loop of Claude iterations can build the simulation, bots, netcode, tests and a
   playable Unity client. It cannot judge *fun*. Fun comes from human playtests (§11.6), and the loop
   must stop and ask for them.
2. **[Certain] The cloud container that runs `/loop` has no Unity Editor and no Unity licence.**
   That is why this blueprint puts the entire game rule set in a **pure C# simulation** (§2) that builds and
   tests with the plain .NET SDK. Unity-side work (scenes, prefabs, shaders, PlayMode tests) needs either
   a machine with Unity attached to the session, or GameCI with a licence secret (§11.5).
3. **[Likely] Scope kills more MOBAs than tech does.** The owner chose **5v5 for the MVP** (D2): one map with
   three lanes and a jungle, **ten Claimants**, ~30 items, bots and private online matches. Compared with a 3v3
   start that roughly doubles map work, roster work and bot coordination. To protect the schedule: the sim and
   netcode are team-size agnostic, so automated tests also run 1v1 and 3v3 setups, and the first human playtests
   may use 5v5 with bots filling empty slots.
4. **[Certain] The game lives in its own private repository** (D4), not in the owner's GitHub Pages site.

---

## 1. Technology decisions (with the reason for each)

| Area | Decision | Why | Rejected alternatives |
|---|---|---|---|
| Engine | **Unity 6.7 LTS**, pinned at **6000.7.1f1** in `unity/ProjectSettings/ProjectVersion.txt` | [Likely] Newest LTS (released 9 Dec 2026), 2 years of patches, CoreCLR groundwork for Unity 7. Fall back to 6.3 LTS only if a package we need is not yet compatible. | Tech-stream releases (no LTS guarantees). |
| Render pipeline | **URP, Forward+** | [Likely] Scales from integrated GPUs to high-end, SRP Batcher, many lights for ability VFX. | HDRP (too heavy for a top-down 144 fps game), Built-in (legacy). |
| Architecture | **Sim / View split**: rules in a pure C# assembly with `noEngineReferences: true`; Unity only renders, plays audio and reads input. | [Certain] The same code runs on the dedicated server, in headless bot matches, in `dotnet test` and inside Unity. [Likely] This is the single biggest win for testability and server cost. | Putting gameplay in MonoBehaviours (untestable headless, server needs a Unity build). |
| Network model | **Server-authoritative state sync** at a fixed **30 Hz** tick; snapshot deltas; client-side prediction only for the local character's movement; everything else interpolated ~100 ms behind. | [Likely] The model League of Legends itself uses. Lockstep (Dota 1 / RTS style) leaks fog of war to every client (maphacks) and makes reconnects and late joiners painful. | Deterministic lockstep, P2P rollback. |
| Transport | **LiteNetLib** (reliable-ordered + unreliable-sequenced channels over UDP) | [Certain] Pure C#, runs in Unity *and* in a plain .NET server process, has built-in latency and packet-loss simulation for tests. | Unity Transport (UTP is tied to the Unity runtime), Photon Fusion (paid, vendor lock-in, wants its own sim model). |
| Unity netcode packages | **Not used for gameplay.** | [Likely] Netcode for GameObjects targets small co-op games. Netcode for Entities is the credible first-party option, but it forces the whole game into DOTS and its prediction model is built for shooters. Re-evaluate NFE only if the custom netcode milestone (M5) slips badly. | |
| Simulation numbers | **`float` on the server; determinism guaranteed per build and platform, not across platforms.** | [Likely] Only the server simulates authoritatively, so cross-platform float determinism is not needed. Same build + same seed + same inputs → identical state hash, which is enough for replays and bug repro. This is the approach Riot described in its "Determinism in League of Legends" articles. | Fixed-point math everywhere (slower, harder to write, only needed for lockstep). |
| Randomness | Own **PCG32** generator, one stream per match, seeded by the server. | [Certain] `System.Random` and `UnityEngine.Random` are not guaranteed stable across runtimes. | |
| Data | Characters, abilities, items in **ScriptableObjects** for designers, exported to versioned JSON that the sim loads. | [Likely] The server must not depend on the Unity asset database. | Hard-coded C# per ability (unscalable). |
| Server process | **.NET 10 console app**, headless, one process per match (later: many matches per process). | [Likely] Starts in milliseconds, no Unity licence or GPU on servers, easy to containerise. | Unity dedicated-server build (heavier, slower boot, licence implications). |
| CI | **GitHub Actions**: `dotnet test` + bot soak on every push; **GameCI** for Unity EditMode/PlayMode tests and builds. | [Certain] GameCI is the standard way to run Unity in GitHub Actions; it needs a Unity licence secret. | |
| Profiling | Unity Profiler, Memory Profiler, Frame Debugger, Profile Analyzer, Performance Testing package; `dotnet-counters` / `dotnet-trace` on the server. | [Certain] All first-party and free. | |
| Unity project (as built, M6) | `unity/` references the sim and the wire as **local packages** (`file:../../sim/HollowCrown.Sim`, `…/HollowCrown.Net`; `package.json` + asmdef with `noEngineReferences` beside each csproj), so Unity compiles the very sources `dotnet test` does. Each package has a `csc.rsp`: nullable on, warnings as errors, Unity 6.7's UAL0010/UAL0013 analyzer errors off (they want `[AutoStaticsCleanup]` on every type with a static field; the sim has no domain-reload state worth resetting). `csc.rsp` takes **no comments**: a `#` line is read as a file name. .NET builds go to `sim/artifacts/` (`UseArtifactsOutput`), so no `bin/` or `obj/` lands inside a package folder. `content/**` is `eol=lf` in `.gitattributes`: the content fingerprint hashes raw bytes, and Windows checkouts with `core.autocrlf` made every replay read "content changed". `tools/unity.sh setup|test|shot` runs the editor in batch mode (URP setup and the Greybox scene; EditMode tests with a PASS/FAIL line; a picture of the greybox, which needs a GPU). The view code is `HollowCrown.View` (`unity/Assets/HollowCrown/Runtime`), the only assembly that knows both the sim and UnityEngine; `MapSpace` is where their coordinates meet (sim x, y = world x, z). | [Certain] Measured on the owner's computer: Unity's **Mono evaluates float expressions at double width** (`a*a+b*b` stored to a float differs from .NET in about 24 % of random pairs; an explicit cast on each product gives 0), so a golden replay in the editor drifts from the server by a 1-ulp facing at tick 2 and plays another match by 0:10 (5v5) or 1:10 (1v1). Decision: **the server stays the truth**; the client draws server snapshots and only its prediction and a local replay viewer run the sim, where the drift is harmless. An EditMode tripwire test fails when the editor starts rounding like .NET (Unity 7 CoreCLR). **[Certain]** measured 2026-12-21: an **IL2CPP** Windows player plays both golden replays to the server's hashes and rounds every one of 100,000 sums as .NET does; a Mono player drifts as the editor does (`tools/unity.sh players`, `PlayerReplayCheck`). So shipped clients are IL2CPP, and their prediction and local replays run the sim to the server's numbers; the editor (Mono) is for looking, never for a hash. **[Likely]** that holds for x64 desktop builds with MSVC; other IL2CPP targets (ARM, consoles, another C++ compiler that contracts a\*b+c into a fused multiply-add) are unmeasured and get the same check before they ship. A player build rewrites five project files (URP defaults filled in, the backend written out); the players step puts them back. | Casting every float product in the sim (hundreds of sites, unenforceable); fixed point (see Simulation numbers); a copied DLL instead of sources (two builds to keep in step). |

---

## 2. Solution architecture

```
hollow-crown/
├─ sim/                         pure C#, netstandard2.1 + net10.0, NO UnityEngine
│  ├─ HollowCrown.Sim/            world, entities, systems, abilities, map, pathing, fog
│  ├─ HollowCrown.Sim.Tests/      NUnit: unit, property, determinism, golden replays
│  ├─ HollowCrown.Bots/           utility-AI bots (emit the same commands as players)
│  ├─ HollowCrown.Net/            protocol, snapshot encode/decode (bytes only; LiteNetLib glue in Server)
│  ├─ HollowCrown.Server/         headless match server (console app; the game has it in it too, `OwnServer`)
│  └─ HollowCrown.Harness/        CLI: run N bot matches at max speed, soak, balance reports
├─ unity/                       Unity 6.7 LTS project
│  ├─ Packages/                 Sim + Net imported as source (asmdef) or as local UPM package
│  └─ Assets/HollowCrown/
│     ├─ View/                  entity views, interpolation buffers, VFX/SFX triggers
│     ├─ Input/                 Input System actions → sim Commands
│     ├─ UI/                    UI Toolkit HUD, shop, scoreboard, minimap
│     ├─ Content/               ScriptableObjects (characters, abilities, items) + exporter
│     └─ Tests/                 EditMode + PlayMode + Performance tests
├─ replays/golden/              golden replays (.hcr), checked by verify.sh
└─ tools/                       verify.sh, content export, replay viewer, CI scripts
```

**[Certain] Rule:** `HollowCrown.Sim` must compile without `UnityEngine`. The asmdef sets
`noEngineReferences: true`, and the PostToolUse lint hook (§12) flags violations as you edit.

### 2.1 Simulation core

- **Fixed tick:** 30 Hz (33.3 ms). Each tick runs the `SimPhase` order: `Statuses → Commands → Ai → Casting →
  Movement → Combat → Projectiles → Areas → Economy → Vision → Cleanup` (statuses first so every duration is
  exact: applied on tick T for N ticks means ticks T…T+N−1 in every phase); events are collected during the tick
  and handed out after it. The order is fixed and locked by a test. Real time becomes ticks through
  `TickAccumulator`, which caps catch-up at 8 ticks after a hitch and drops the rest.
- **Entity storage:** pooled plain C# `Unit` objects held in one list, addressed by `UnitId` (index + generation,
  so a stale ID to a dead, recycled unit never hits the wrong unit). No per-tick allocation. **[Likely]** A MOBA
  has only ~200 to 400 live units, so struct-of-arrays or a full ECS buys little speed and costs a lot of
  readability. Revisit only if the server profile says so (see §2.4). *(Revised 2026-12-16: was struct-of-arrays.)*
- **Commands (the only way to change the world):** `Move(point)`, `AttackMove(point)`, `Attack(target)`,
  `Cast(slot, point|target|direction)`, `Stop`, `Buy(item)`, `Sell(slot)`, `Undo`, `LevelUp(slot)`, `Recall`, `Ping(point, kind)`.
  Players, bots, replays and tests all go through this single path.
- **Events out:** `Damaged`, `Healed`, `Died`, `AbilityCast`, `ProjectileSpawned`, `GoldGained` and so on.
  The view layer turns events into VFX, SFX and floating text. The sim never knows about visuals.
- **State hash:** xxHash64 over all component arrays every tick (debug) or every N ticks (release).
  Used by determinism tests, golden replays and desync diagnostics.
- **Match assembly (`Setup/`):** `GameContent.Load(read)` loads and checks every content file through a reader
  the caller passes (the sim does no file IO; errors from all files come back together, prefixed with their
  path). `MatchFactory.Create(content, config)` builds the full Hollow Court match: grids, structures, camps,
  Crown, shop, each team's Claimants in their fountain (Team 2's spots point-mirror Team 1's), and
  `MatchFactory.Systems`, the one list of every system. A test fails if a system class exists that the list
  lacks. Feature tests still build small worlds; bots, the harness, the server and Unity use the factory.

### 2.2 Gameplay systems

- **Stats:** base + per-level growth, modifiers in three buckets applied in a fixed order:
  `(base + flatSum) × (1 + percentAddSum) × percentMultProduct`. Each modifier has a source ID, so it can be
  removed exactly.
- **Damage pipeline:** `raw → armor/resist mitigation (100/(100+x) style curve) → shields → health`, with
  pre- and post-mitigation hooks for passives. True, physical and magic damage types.
- **Abilities as data:** an ability = targeting (point, unit, direction, self, area) + cast time + cooldown +
  cost + a list of **effects** (Damage, Heal, Shield, ApplyStatus, Dash, Knockback, SpawnProjectile, SpawnArea,
  SpawnUnit, ModifyStat). SpawnProjectile and SpawnArea carry their own nested effect lists (`onHit`,
  `onPulse`), so a skillshot that damages and knocks back is pure data. Ninety percent of kits are compositions of these effects; the rest get a small
  scripted hook. **[Likely]** This is what makes adding character #7 a data task instead of an engineering task.
- **Status effects:** stun, root, slow (strongest applies; no stacking), silence, knock-up, stealth, haste,
  damage over time. Crowd-control rules are written once and tested once.
- **Economy:** passive gold, last-hit gold, kill/assist gold with bounties, experience shared in range, items with
  build paths, recall-to-shop.
- **Score (as built, M6 HUD f1, `Scoring/MatchScore`):** kills, deaths and assists per Claimant, in seats handed out in
  the order they join. The kill goes to the enemy Claimant who struck the killing blow; if a Levy, a Bulwark, a
  monster or nothing did, to the enemy Claimant who last acted on the victim within 10 s; else to no one. An assist
  goes to every teammate of the killer who within 10 s acted on the victim (damage, even into a shield; crowd control;
  a stat change; a push) or helped the killer (a heal that restored health, a shield, a buff, Wren's vow). The last
  eight deaths are kept for the kill feed.
- **Kill rewards (as built, M7, `EconomySystem`, numbers in `content/economy/economy.json`):** 325 gold to whoever the
  score names (300 until 2026-12-29), 175 shared by the assists (rounded down), and 40 experience per level of the fallen, shared by that
  Claimant's team near the body; with no one named, no gold, and the experience to the team that struck the blow.
  Until then a Claimant's fall paid **nothing to anyone**: no code set a bounty on one, and the tests set it by hand.
  **[Certain]** 48 Medium 5v5s on the same seeds, before and after: gold a minute each 154 to 197, level at 20
  minutes 7.7 to 8.2, length 28.0 to 28.2 min, deaths a minute 1.42 to 1.34. **[Likely]** no runaway: whoever led in
  gold at 15 minutes won 28 of 48. Half the rewards, gold alone and experience alone could not be told apart from
  this at 48 matches, so 300 is the genre's habit, not a finding. No bounty for streaks: nothing asks for one yet.
- **Map:** three lanes, jungle camps, the Hollow Crown and the Gaoler as neutral objectives, a Throne per team (§13).
- **Pathfinding:** the sim builds a **0.5 m walkability grid from the map's walls** (cells within a 0.6 m
  clearance of stone are shut) and runs **Lazy Theta\*** over it: A\* whose nodes link to any earlier node in line
  of sight, so paths are near-shortest at any angle with no separate smoothing pass. **[Likely]** better here than
  a triangle navmesh: overlapping walls and run-time terrain (wall-raising abilities) are just cell flips, it is
  trivially deterministic and allocation-free, and long searches on the Hollow Court cost ~0.05 ms. The cost is
  ≤5% longer paths around corners (cell size); the interface (`NavGrid.TryFindPath`) is narrow enough to swap in
  a navmesh later. Unity never bakes the sim's navigation. Moves plan once per destination; chases walk straight
  while in sight and otherwise re-plan at most 5×/s. **Dashes and knockbacks stop at walls**, and so do **line
  projectiles** (skillshots), at the exact stone (`Terrain/MapWalls`, not the inflated grid), so walls are cover.
  Homing auto-attacks and ground areas pass over them. Minions follow lane waypoints with local separation
  steering. Characters get **RVO-lite** avoidance against minions only. **[Guessing]** Measure before reaching
  for flow fields.
- **Bodies take up room (as built, `Movement/CrowdSystem`):** after everybody has walked, those that stand in another
  body are moved out of it, at most 1.2 times their step a tick. Levies and monsters give way to all; one that walks
  takes 70% of it and one that fights 30%, so a line opens for those behind. A Claimant is never moved while walking,
  or what the client foretells would be wrong: Levies part for them instead. Standing Claimants nudge each other apart
  slowly. Nobody can hold a wave up by standing in its way: past one that gives no room a walker is moved aside, never
  back. Straight behind another a unit passes on its team's side (the mirror image of the other team's). Levies also let
  go of a target not reached yet for a nearer one. Measured over three 25-minute bot matches: a Levy stood in another
  44% of the time before and 0.7% now, a Claimant in a Claimant 12% and 4%; about one Levy in a hundred waits three
  seconds for room, nearly all of them round a Bulwark. That counted deep overlaps only; the owner still saw them
  (2026-12-24), as 39% had a shoulder in another. Since then bodies keep 1.1 times their radii apart, and 0.8% touch.
- **Spatial queries:** uniform grid hash (cell ≈ 4 m) for range checks, area effects and target acquisition.
- **Fog of war:** server-side visibility grid per team (1 m cells), recomputed at 10 Hz (`Vision/VisionGrid`,
  `VisionSystem`). Each living unit reveals the cells within its sight range that an integer Bresenham line from
  its own cell reaches without crossing a wall; brush you are not standing in is opaque and its cells unseen, and
  from inside a patch you see out. Chosen over shadowcasting for exactness and simplicity (~1 ms per update for
  120 observers). Brains, attack orders, commands and unit-targeted casts respect it: you cannot target what your
  team cannot see, and a target lost in the fog ends the attack. **[Certain] The server sends a unit to a client
  only if that client's team can see it**, which makes maphacks impossible by construction.

### 2.3 View layer (Unity)

- One `EntityView` per networked entity, pooled. Views read **interpolated** state between two snapshots
  (render time = server time − 100 ms) and never write gameplay state.
- The local character uses **prediction**: run the shared movement code locally on input, reconcile against
  the server position with a smoothed correction (snap if error > 1.5 m, blend over 100 ms otherwise).
- Ability casts start their wind-up animation and sound locally on input (cosmetic only), so the game
  never feels like it is waiting for the server. Damage numbers appear only when the server confirms.

### 2.4 Code structure and object model (readable first, scales by data)

**[Likely]** In a MOBA, "scaling" means *content* scaling (character 40 must be a data file, not a new class
hierarchy) and *team* scaling (clear boundaries), not millions of entities. So the rules are:

1. **Composition, not inheritance.** There is one `Unit` class. Hero, minion, tower, monster and core differ by
   their `UnitDefinition` data and which parts they carry, never by subclass (`Hero : Unit : Entity` is banned).
2. **One system = one file = one job**, run in a fixed order by `Match.Tick()`. A system reads and changes units;
   it never calls another system directly. Cross-system talk goes through `World` services or events.
3. **Definitions are immutable data; units are mutable state.** `AbilityDefinition` comes from JSON and is
   shared; `AbilitySlot` holds this unit's cooldown and rank.
4. **Abilities are lists of small effects.** A new kit is a JSON file; new C# is needed only for a new effect type.
5. **The only way in is a `Command`; the only way out is an `Event`.** Players, bots, replays and tests all use
   that same door.

```
Match                         Tick(), owns everything below, fixed system order
├─ World                      Units, SpatialGrid, Map, Rng (PCG32), CurrentTick, services:
│  ├─ Combat                    Deal(source, target, type, amount) – the one damage path
│  ├─ Spawner                   SpawnUnit / SpawnProjectile / SpawnArea, all pooled
│  └─ Vision                    CanSee(team, unit)
├─ Systems (ordered)          CommandSystem, CastSystem, MovementSystem, AttackSystem,
│                             ProjectileSystem, AreaSystem, StatusSystem, EconomySystem,
│                             VisionSystem, DeathSystem
└─ Events                     outgoing list per tick → network + Unity view

Unit (pooled)                 Id, Team, Definition, Position, Facing, Radius
├─ Stats                        base + growth + modifiers (flat / %add / %mult, by source)
├─ Health                       Current, Max, Shields
├─ AbilitySlots[]               Definition, Rank, CooldownLeft
├─ Statuses                     active crowd control and buffs
├─ Order                        current Move / Attack / Cast intent
├─ Inventory?                   heroes only
└─ Brain?                       minions, towers, monsters (bots drive heroes via Commands instead)

AbilityDefinition (JSON)      Id, Targeting, CastTime, Cooldown[], Cost[], Effects[]
IEffect                       void Apply(EffectContext ctx)  – Damage, Heal, Shield, Dash, …
```

What one ability looks like (the whole thing; no C# needed):

```json
{
  "id": "mason.raise_wall",
  "targeting": { "type": "Point", "range": 7.0 },
  "castTime": 0.25,
  "cooldown": [14, 13, 12, 11, 10],
  "cost": [60, 65, 70, 75, 80],
  "effects": [
    { "type": "SpawnWall", "length": 5.0, "duration": 4.0 },
    { "type": "Damage", "damageType": "Magic", "amount": [80, 120, 160, 200, 240],
      "scaling": { "abilityPower": 0.6 }, "area": { "shape": "Line", "length": 5.0, "width": 1.0 } }
  ]
}
```

And one effect type in C# (every effect is about this size):

```csharp
public sealed class DamageEffect : IEffect
{
    public DamageType DamageType;
    public RankedValue Amount;
    public Scaling Scaling;

    public void Apply(EffectContext ctx)
    {
        float amount = Amount.At(ctx.Rank) + Scaling.From(ctx.Caster.Stats);
        foreach (Unit target in ctx.Targets)
            ctx.World.Combat.Deal(ctx.Caster, target, DamageType, amount);
    }
}
```

Size limits that keep it readable: files ≤ 400 lines, methods ≤ 40 lines, no static mutable state, no singletons,
every public type has one-line doc comment saying what it owns.

---

## 3. Netcode details

| Topic | Decision |
|---|---|
| Tick / send rate | Server 30 Hz simulation, 30 Hz snapshots; client input sent on the same frame it is produced (do not wait for a tick boundary). |
| No waiting on the way (as built, M7) | `ClientLink.Frame` sends an order in the frame it is given; one right behind another waits a tick from it, so there are never more frames with orders than ticks and at most two messages a tick, and at least one goes a tick and a frame after the last. LiteNetLib looks for something to send only every 15 ms, so both ends tell it to look at once (`TriggerUpdate`: the client after each input, `ServerHost` after each tick). Not after the hello: **[Certain]** LiteNetLib 2.1.5 accepts a connection a moment before it registers it, and a hello in that moment gets the connection cut (54 of 121,913 sent at once, none of 52,668 left to the 15 ms). `FineTimer` holds Windows' 1 ms timer while a paced host runs: `Thread.Sleep(2)` lasted 15.5 ms there. **[Certain]** measured: from a click at a random moment to the tick that applies it, 34 → 20 ms at 60 frames a second and no delay, 65 → 42 at 144 and 25 ms each way (in memory, so without what follows); a message waited 7 ms at the median on Linux and 15 on Windows before it left, now 0.1; ticks on Windows came 30 to 47 ms apart, now 33 to 34. The price: on a clean line the clock names the tick of 94 % of orders given at random moments instead of all of them, the rest one late (`PredictionClock` takes the least of eight samples that now fall anywhere in a tick). |
| Missiles and ground areas on screen (as built, M7) | `FieldScene` (HollowCrown.Client) reads both snapshots the units are drawn from: a missile is on the line between its two places; gone from the newer one, it struck or ran out, and flies its last tick on, an arrow to its target's edge and a skillshot straight ahead. Over the last 3 m an arrow bends to where its target is *drawn*, because the own Claimant is drawn ahead of the snapshots. A pool slot taken over is told by kind, side, ability, target, heading and how far a missile can have come. Widths come from content and radii from the wire, the numbers the sim hits with; `EffectLooks` gives each ability its caster's colour, never blue or red. `FieldView` draws them with two unlit shaders from pooled objects: the side's colour at the edge, the ability's inside; teeth harm, a double ring heals, dashes are a lantern's reach; what ripens first (seed, bramble) fills from the middle. |
| Casts, hits and raised walls on screen (as built, M7, protocol 12) | The sim keeps a `CastLog` and a `HitLog`; `Snapshot` carries what the player's team may see of them since the last one it confirmed, and Brakka's walls (`TerrainWalls`). `CastScene` turns casts into warnings (where, how wide, how far wound up) and a 0.4 s burst, `HitScene` hits into flashes, numbers and a shake, `FieldScene` holds the walls. `CastGroundView` draws a warning in the side's colour that fills outwards and is full as the blow falls, then a burst in the ability's colour; a cast on one body is a ring round its feet. `UnitViews` whitens whoever was hurt; `HitNumbersView` shows only the player's own hits, larger for big ones, with a kill's gold under it; `PlayerCamera.Shake` moves the view by 14 cm at most and only for the player's own big hits. A raised wall is of squared stones with battlements, 1.25 m high (`RaisedWallShapes`, as wide and long as what the sim stops people with), its side's colour only a strip along the top and an edge round the foot, so that the fight stays in sight; walls under 0.9 m thick (Fallen Stones) are a heap of boulders. It comes up out of the ground in 0.22 s and goes down in its last 0.25 s, never below a quarter, for it stops everybody from the first moment to the last. The wire does not say when it rose, so `FieldScene` remembers when it was first drawn. `ClientNavigation` walks round it. Not yet: a mark on somebody who carries a lasting oath, vow or hunt. Hit-stop (`StopScene`): as an ultimate that hurts at once hits a Claimant, caster and struck hold their pose for 0.09 s and make up for it in 0.16 s, and the struck one shivers by 7 cm at most. Only the drawing waits: places, bars, sounds and orders do not, and a wind-up is never held. Those that fall after a delay are not held yet. |
| What flies about (as built, M7) | `MoteScene` is told by the scenes already drawn (`UnitScene`, `FieldScene`, `CastScene`, `HitScene`), never by the server, and says nothing that is not told otherwise too: the circles on the ground stay the truth. What an ability throws goes by its caster's trade (`Matter`, docs/THEME.md §3). `MoteView` writes every mote as one square turned to the camera into one mesh: one draw however much flies about; light adds to the picture, chips and smoke cover it and go dark in the fog. `tools/unity.sh shot` draws motes-vesper.png and motes-others.png. |
| What a player alone is told (as built, playtest a and b, protocols 13 and 14) | `ClaimantPrivate`, sent for the own team's Claimants only: `AimedAtBy`, the enemy Bulwark that has it for a target, and `Stats`, nine stats in hundredths (`OwnStats`; a delta names only those that changed, eleven bits when one did). `OwnHud.Stat` gives every stat by its `StatId`, so `AbilityText` and `StatsText` reckon with the player's own numbers and need no rules of their own |
| Sound (as built, playtest k) | `SoundScene` reads from the frame that is drawn what begins to sound: a blow as it lands, a spell as it begins and as it goes off, whole within 10 m of where the camera looks and gone at 28 m, from its side; what the player alone is told is of no place. Each Claimant's own attack has its own sound, three times over (`SoundBook.OfAttack`). `SoundRank` orders it as THEME §6 does. `MusicScene` glides nine layers of one length: a tune in every third round of them (`Turn`), fight, minute 20, who wears the crown. `SoundView` has 24 voices, the least important gives way, and the lower ones are quieter while a higher one sounds (`SoundRoom`). Nothing goes over the wire for it. Silent in batch mode and without focus |
| Snapshot encoding | Delta against the last snapshot the client acknowledged; bit-packed, quantised positions (1 cm), angles (8 bit), health as integers. Target **< 12 kB/s per client** at 5v5, on average. **[Certain]** measured, payload: 8.2 kB/s over a whole Medium 5v5 (Bandwidth row). As built (M5 a): HollowCrown.Net packs bits low-first into caller-owned buffers; coordinates are 16 bits each over [−100, 300] m at 100 steps per metre (a whole scale, so 12.34 m comes back as exactly 12.34f, where `min + k * 0.01f` landed 2 µm off); facing is 8 bits; health is a whole number rounded up (0.3 shows 1, never a living 0). |
| Snapshots (as built, M5 b) | One `Snapshot` per team per tick, taken from the world: that team's own units always, any other unit only while `World.CanSee` says so (so an enemy in brush or fog is not sent at all), and purse, experience, skill points, respawn timer, ability ranks and cooldowns and Regalia for its own Claimants only. Each unit says what it is by `Unit.Archetype`, the content id it was made from (not hashed: no rule reads it), sent as a `WireContent` number: sorted content ids, 0 for none, the same on both ends when the content fingerprints agree. The Crown on the ground is public; worn, its place and wearer are sent only if the team can see the wearer (by the rules the Crowned one is visible to all, so this is defence in depth). The decoder refuses units out of slot order, unknown archetypes or Regalia, and private blocks that point at anything but the team's own Claimants. **[Certain]** measured over a whole Medium 5v5 (seed 4, 28.0 min; re-measured in M5 c, see the Deltas row for why), with projectiles and ground areas: 1,317 bytes on average for Team 1 and 1,400 for Team 2, 2,291 at most, about 17 bytes a unit. That is over one datagram and about 40 kB/s at 30 Hz, so full snapshots are for joining and reconnecting, over the reliable channel; play runs on deltas. A shot or area is sent to the other team while its position (an area's centre) is in that team's sight; it says which ability made it (`Projectile.Ability`, `GroundArea.Ability`, read from the effect's content path at load; "" for auto-attacks; not hashed) and its pool slot, but names its caster, or a homing shot's target, only if the team can see that unit: a skillshot out of the fog shows what it is, not who threw it. |
| Channels | Unreliable-sequenced for snapshots; reliable-ordered for the handshake, full snapshots, deltas over one datagram and the last tick's snapshot. **Inputs (as built, M5): unreliable, every command resent until acknowledged** (Client row), not reliable-ordered as first planned for buys and level-ups: one lost packet then stalls every later input behind it (measured, Chaos test row). Chat, when it exists, goes reliable. |
| Interest management | Fog-of-war culling (§2.2) + distance culling for visible units. |
| Lag | Hit detection is server-side on server state; projectiles are slow enough that no rewind is needed. **[Likely]** MOBAs do not need FPS-style lag compensation. |
| Reconnect | Server keeps the slot alive with the character idling (bot can take over after 60 s); the client asks for a full snapshot and resumes. **As built (M5 a, protocol 3):** the first welcome to a seat gives it a 64-bit token (from the OS's random source, not the match stream: it must not follow from the seed, and the sim never sees it); from then on only a hello carrying that token takes the seat, even from the bot, and it replaces a connection the server has not yet seen time out (that one gets `Refusal.Replaced`). When a seat's client drops, the server orders its Claimant to stop (recorded like any order, so the replay holds it) and the seat waits `ReconnectGraceTicks` (1,800 = 60 s; 0 = at once) before its bot and the team brain take it over. The welcome names the seat's last input frame applied, so a client coming back numbers its frames after it (a new session's frame 1 would read as old and be skipped); a new connection has acknowledged nothing, so its first snapshot is full and goes at once. **[Guessing]** that stopping is the right idle: a Claimant walking on into a tower is worse, but a recall might be better; to settle in playtests (M8). **(M5 b, protocol 4):** `ClientSession.Reconnect()` (only after the connection ended, never after a refusal, only with a token) keeps its pending frames and queued commands; `LiteNetClientTransport.Reconnect(abrupt)` comes back on the same socket, or, abrupt, drops the socket silently and opens a new one (a phone changing networks), so the server meets the token while the old connection is still up and replaces it. Frame numbers alone cannot say whose frames a seat holds: if another session with the same token played the seat meanwhile, its frames 1 and 2 look like ours. So each hello carries a random 32-bit session id, and the welcome says `Resumes` only if the seat's frames are that session's; otherwise the pending frames are given up and counted (`FramesLost`) instead of being mistaken for taken. The server keeps per-seat stats over every connection (`SeatStats`) and counts the stops it orders (`OwnCommands`). |
| Deltas (as built, M5 c) | `Snapshot.WriteDelta` / `TryReadDelta` against a baseline the client acknowledged. Units, shots and areas are walked in slot order: ones that left are listed as slot gaps, unchanged ones cost nothing, changed units send an 11-bit field mask and then only those fields (positions as signed centimetre steps, health, max health and resource as signed amounts, all zig-zagged into 4- to 6-bit groups); a slot reused by a new unit (new generation) or any shot or area change beyond its own movement or countdown is sent whole. Cooldowns, the respawn timer and area time left are taken to have counted down by the gap, so they are sent only when that guess is wrong. Private blocks send a 7-bit mask of what changed; unchanged they still cost 18 bits each. `SnapshotHistory` keeps 64 ticks on both ends: the server writes a delta only if the acknowledged tick is under 64 ticks back and still kept, else full; the client decodes into a spare and keeps it only if whole, and refuses a late or repeated tick (UDP reorders). The decoder refuses gone-from-nowhere, gone-and-changed, changes with no baseline, empty changes, steps off the map, negative amounts and unknown content, and never throws. **[Certain]** measured over a whole Medium 5v5 at 200 ms (acknowledgements 6 ticks late): mean 7.1 / 7.7 kB/s per client (Team 1 / Team 2), 95th-percentile second 10.0 / 10.9, worst second 12.7 / 14.0, largest message 639 bytes (one datagram), each message about 18 % of a full one; every decoded snapshot equal to the server's, field by field. Under the 12 kB/s target on average; the worst seconds (big fights) go over it, which the interest-management task can trim. Finding: `BotMatch.Run` builds a new `BotDriver` per call, so the first measurements, stepping one tick per call, had bots forget everything every tick (that match ran 34 min, not 28); tests that step a match now keep one driver (`LiveMatch`). |
| Server (as built, M5 a) | `HollowCrown.Server.MatchServer`: one match, the transport behind `IServerTransport`, one thread (the host polls the transport, then calls `Tick` 30 times a second). A client sends `Hello` (protocol version, content fingerprint, team and pick) and gets `Welcome` (its Claimant and the tick) or `Refusal` and a disconnect. Its inputs then become orders for that Claimant only, frame by frame (protocol 2, see the Client row): a frame already applied is skipped and counted, the first new frame must follow the last one applied or the whole message is refused, and a frame past the tick's 16-command allowance waits for a later tick (the tick's first frame always applies, so none is too big ever to apply); each snapshot carries `InputAck`, the last frame applied. Its snapshot acknowledgement only moves forward. Snapshots: one history per team, each client written against its own acknowledgement; deltas unreliable, full snapshots and deltas over one datagram reliable; until a client acknowledges one, a full snapshot every 15 ticks. Seats nobody holds are played by utility bots, which go quiet while a client holds the seat and play again when it leaves (reconnect rules come later). Every command goes through the replay recorder, so a networked match replays exactly. Over UDP (M5 b): `LiteNetTransport` (LiteNetLib 2.1.5, MIT) with the connection key `hollow-crown/<protocol version>` and a connection limit; deltas that fit one datagram unreliable-sequenced, the rest reliable-ordered; a refusal rides on the disconnect. `ServerHost` paces 30 Hz with `Pacer` (at most 5 ticks of catch-up, a longer backlog dropped and counted) and lingers a second after the end. `dotnet run --project sim/HollowCrown.Server -c Release -- [options]`: port, size, seed, bots, ticks, unpaced, replay file, simulated latency and loss (through `LinkProxy`: clients connect to the proxy on --port, the server listens behind it), content folder (an unknown option prints the usage). Waiting (M7): `--wait N` (`ServerOptions.WaitForPlayers`) holds the first tick until N clients are in seats at once, bots and all, so nobody finds their first gold spent; clients hear nothing after their welcome until then, frames sent early wait for the beginning, and a seat left before it is free for anyone. Once begun, the match waits for nobody. |
| Choosing a Claimant (as built, protocol 24) | Before the match there is no match: `Server.ChoosingServer` listens on the same transport, takes the same `Hello` with the same refusals, and gives the seat. It sends `Net.Choosing` (team size, seconds left or none, and for every seat whether it is held, who is chosen and whether that is the last word) to all, reliably, whenever something changes; a client answers with `Choice` (an archetype and whether it is the last word). The first to choose somebody has them, a choice that cannot be is answered with how things stand. Once everybody who is in is ready (and as many are in as `--wait` says), or the clock runs out, `Lineup.Fill` makes the two teams: the chosen keep their seat, the rest is drawn from the whole roster by the seed, of the roles still missing, the hunter last. `HandOver` then says every client's `Hello` again to the `MatchServer`, which welcomes it: one connection from the page into the match. The server's `--choose SECONDS` does it (0: no clock), not together with `--pick`. In the client `ClientState.Choosing`, `ChoosePage` (what the page says and what a click does), `ClaimantText` (a line on what is theirs alone and one against it, for each); in Unity `ChooseView` and `ClaimantPortraits`, which photographs the real bodies under the map |
| Client (as built, M5) | `HollowCrown.Client` (netstandard2.1 and net10.0, no UnityEngine, so the Unity client and headless bot clients share it). `ClientSession`: once the transport connects it sends `Hello` for the seat it was made for, then takes the `Welcome` (only for that seat) or the `Refusal` (as a message or as the disconnect's last data); states Connecting, Greeting, Joined, Refused, Disconnected. Joined, it keeps every snapshot in a `SnapshotHistory` (full or delta against its own copy; a late one fills its slot but never replaces the newest; a repeat is dropped and counted) and sends one `ClientInput` per frame or tick, **unreliably** (protocol 2): the newest tick it has as the snapshot acknowledgement, then every *frame* the server has not acknowledged, oldest first. A frame is the commands queued between two sends (at most 16, only commands with a wire form; their unit is ignored); its 16-bit number counts only frames that hold commands, so an idle client sends 5-byte acknowledgements and no frames. A message holds at most 16 frames and 32 commands; the client keeps up to 64 unacknowledged frames, and past that new orders wait in the queue (the acknowledgement still goes). Each snapshot's `InputAck` lets go of the frames up to it; an older one, or one naming a frame never sent, changes nothing. Why: inputs first went reliable-ordered, because a lost order would be lost for good. I called the head-of-line cost fine **[Likely]**; the chaos run refuted it **[Certain]**: at 75 ms each way and 5 % loss a client's inputs stalled for up to 69 ticks (2.3 s), past the 64-tick history. With redundancy, one lost message costs nothing: the next carries its frames. **[Certain]** measured, the same quiet paced 2-minute chaos run before → after: longest input stall 69 → 3 ticks, max lag after joining 14 → 7 ticks, datagrams down 57,877 → 38,414 (the server no longer acknowledges reliable inputs, **[Likely]** the cause), p99 lag 4 → 4, 1 full snapshot per client; 554 frames made and all applied once, 2,639 repeats skipped. `LiteNetClientTransport` is the UDP end (key `Protocol.ConnectionKey`, events only in `Poll`). **[Certain]** finding: LiteNetLib's link simulation (`SimulateLatency`, `SimulatePacketLoss`) is compiled only with DEBUG or SIMULATE_NETWORK, so the NuGet package ignores it (asked for 50 % loss and 300 ms, all 200 packets arrived in 6 ms). A lossy-link test that relied on it passed while proving nothing (a mutation that sent inputs unreliably survived it), so bad links go through `LinkProxy` (Link simulator row); a canary test fails if a package version turns the library's simulation on. **[Certain]** tested through the proxy at 20 to 40 ms each way and 10 % loss both ways, 30 Hz for 300 ticks with an order every other tick: all 150 frames applied exactly once and in the order given, repeats skipped, some messages lost, the client well inside the history. |
| Client match view (as built, M6 a) | `HollowCrown.Client.ClientMatchView`: one team's view from its snapshots alone, for the HUD and a bot that plays as a client, so both read one model. It holds every unit of the latest snapshot; each enemy Claimant out of sight as last seen (statuses and cast too, stale) until seen again or seen to fall; and every enemy structure: the map places them, so the view spawns them itself the way the server does (first, into an empty pool of the same capacity, in map order), which gives the same ids; never seen means full health and tick 0. Where it differs from the server's `TeamPerception` on purpose: the fallen in sight are kept, flagged dead (a Claimant waiting to respawn, a Levy's last tick), and a structure seen to fall stays listed as rubble; a bot drops what is dead. A snapshot no newer than the last is refused (the view only moves forward). **[Certain]** checked against `TeamPerception` every tick of Medium 5v5s, both teams, from encoded snapshots: 5 minutes in the ordinary suite, 20 minutes in the full run (115,044 remembered Claimants, 646,215 fogged structures, 17,223 rubble remembered, all agreeing); updating allocates nothing. *News (M6 b2):* `ClientMatchView.News` is a `MatchNews`, the type the bots read, so a bot plays from a client unchanged. The view lays the map out as the server does (structures, then camps, then the Crown, in a world of the same capacity) and calls `MatchNews.Update` on it once for the layout (pit and camp places, the Bulwarks with their lanes and tiers, the dais); each snapshot then sets what changes through `MatchNews`' client setters (`SetPit`, `SetCamp`, `SetBulwark` + `EndBulwarks`, `SetTeams`, `SetCrown`). The Crowned one's place is its unit's in the snapshot (both teams see it); before the Crown appears, the dais. The enemy half of the jungle keeps the layout's values: it is never on the wire and no bot reads it. A snapshot whose news does not fit the layout (other counts of pits, own camps, Bulwarks) is refused with an exception: another map. **[Certain]** the same as the server's `MatchNews` every tick of the Medium 5v5s above, both teams (positions to the wire's centimetre), and through a staged 1v1 where the Crown is worn and a Gaoler kill gives a siege. *Self (M6 c1):* a bot reads its own Claimant as a `BotSelf` (`BotContext.Me`), a copy and never the live `Unit`: id, team, role, place, health and its maximum, resource, dead, level, skill points, gold, the tick it was last hit, its order, mid-cast, free to cast, each ability's definition, rank and ready tick, and its Regalia by slot; everything a player sees of their own Claimant. The server copies it from the unit before each think (`BotSelf.CopyFrom`, no allocation); a client fills the same fields from its snapshots (M6 c2). The shop's checks take plain values (`Shop.CanShop(role, team, place, dead)`, `Shop.PriceFor` over the Regalia by slot), shared with the unit's path. **[Certain]** a pure refactor: both golden replays match unchanged; the copy equals its Claimant field by field on every tick of a 3v3 of Medium bots from level 6 (which casts the wound-up ultimates, dies, is stunned, holds spare points and Regalia), and no `Unit` is reachable from `BotContext` or `BotSelf`; a bot is told of itself as it is on the tick it thinks, and mid-cast it starts no other cast. |
| Marks (as built, protocol 23) | `Net/SnapshotMarks`, `Client.MarksScene`: what has been left on a unit and must be reckoned with, as whoever sees the unit is told it: Ysolt's prophecy, Lambert's hour (and where to), Aldous's acid, Ilse's threads, Wat's blows, Mordaunt's Sentence, Grael's oaths, Wren's vow, Tobias's bell, Hob's plates (bare is told too), Rolf's wound, Rafe's edge when it is not sharp, Joan's tub, Osric's heat, Isolde's thread (and to whom, if they see that one), Agnes's bees, Cuthbert's cask, Cecily's notes (one mark for each kind). That Linnet is unseen only her own team is told. Each says how much of how much and when it is over, so one that only waits costs one bit a message. Drawn as the ability's picture over the bar with pips or a line, a white rim when it is about to matter; the hour also as a circle where it throws back to |
| Public news (as built, M6 b1) | `Net.PublicNews`, `Snapshot.News`: what the server's bots read from `MatchNews`, as one team may know it: both pits, the Gaoler's and the King's Hound's (up, next spawn tick, the monster while up), only the team's own half of the jungle (the bots read no other; an enemy timer on the wire would be a gift to a modified client), every Bulwark standing or not, Claimants alive, both teams' Hounds by kind, Gaolers and until when each gift of theirs lasts, and of which kind the next monster of either pit is and whether it is an old one (protocol 22), the Crown's spawn tick and holder (where it lies and who wears it were in the snapshot's state already). The snapshot fills it from a `MatchNews` per capturing thread (`MatchNews.Update` is public now). A full snapshot carries it whole (about 30 bytes); a delta one bit, and the whole news only when it changed. **[Certain]** measured over a Medium 5v5, both teams, a delta 4 ticks back: the news changed in 2 % of deltas (344 of 17,992 in 5 minutes, 1,654 of 79,992 in 22). Checked every tick against the server's `MatchNews`, through full snapshots and deltas; the Crown's holder in the Crown tests and a siege in the Gaoler test, since Medium bots take neither. |
| Screen state on the wire (as built, M6 c2a, protocol 6) | What a player sees on screen that the bots read and the wire lacked. Every unit: its lane (`UnitView.Lane`, the map's lane index + 1 by `WireContent.LaneIndex`, 0 for none; Levies and Bulwarks), fixed for a unit's life, so sent only with the whole unit; and `Invulnerable` (an inner Bulwark while the one before it stands, a monster walking home to reset), a flag bit in the delta mask (now 12 bits). Own Claimants' private block: the order being carried out (type, slot for a cast, target, point quantised), sent whole when any part changes, and ticks since it was last hit (−1 if not since it spawned), taken to have counted up by the gap like the cooldowns count down. Private masks are 9 bits; an unchanged block costs 20 bits (was 18). The decoder refuses a lane the map does not have. **[Certain]** each field equal to the world's at 3:00 of a Medium 5v5, both teams (Levies in several lanes, Bulwarks both protected and not, orders and hits present), every decoded delta equal to the server's snapshot field by field, and the client view's lanes and in-sight protection equal to the server perception's every tick. Out of sight, a structure's protection still follows from which Bulwarks stand, so it is public (c2b: the view takes it from the news). **[Certain]** cost, the same Medium 5v5 at 200 ms as the Deltas row: mean 7.46 / 8.04 kB/s per client (was 7.1 / 7.7), 95th-percentile second 10.4 / 11.3, worst second 13.1 / 14.4, largest message 658 bytes; about 5 % more, still under the 12 kB/s average target. |
| Attack-move (as built, M6 input a, protocol 7) | `Command.AttackMove(unit, point)` gives `OrderType.AttackMove` (point, target). `AttackMoveSystem` (AI phase) picks the nearest fair body within attack range (`Targeting.IsFairForPlayer`: alive, seen, not hidden or invulnerable, not an ally; monsters included, unlike the brains' `IsHostile`), keeps it within attack range + `LeashMargin` 3 m, and otherwise walks on; `UnitOrder.IsAttack` makes movement chase and attacks swing while there is a target. **[Guessing]** the 3 m leash and acquiring at attack range (not a wider radius) are first values for playtests: genre clients also prefer the unit nearest the cursor at the click, which the player controls can do by sending an Attack instead. The order value is last in `OrderType`, so protocol 7 only widens the own Claimant's order range (`Snapshot.LastOrder`). |
| Aim (as built, M7) | `PlayerControls.Aim` gives an `AimPicture` for the ability being aimed: its reach round the caster, and a circle, a bar or both where it lands, read from the ability's own effects at its rank, so the picture and the server's hits come from the same numbers (a body is hit when any part of it is inside). States: Ready, TooFar (the Claimant walks there first), NotNow (not learned, cooling, no resource, silenced), NoTarget. An area effect is an `IAreaEffect`; a new kind of effect with a place needs a case in `AimPicture.At`, and a test over the content fails without one. A dash is drawn as on open ground: walls stop it sooner. `AimView` draws it with `HollowCrown/Aim`, one shader for box, capsule and circle with an outline as wide in metres at any size. |
| Player controls (as built, M6 input b) | `HollowCrown.Client.PlayerControls`: input in, commands out, no Unity. A frame gives the own Claimant (archetype, place; kept when not drawn), the ground point under the cursor and the `Pointed` unit (`UnitScene.Pick`: the living unit with the nearest body edge within `PickMargin` 0.3 m, so a small unit in front of a big one wins); then right click (Attack an enemy or monster, else Claim the Crown lying within `CrownPickRadius` 1 m of the click, else Move), level up by slot (keeps an aim), recall, attack-move key + left click (or `QuickAttackMove`), stop, cancel, ability down and up by slot with a `CastMode` each (Normal, QuickWithIndicator, Quick) and a self-cast modifier. Point and Direction spells aim at the ground, Unit spells need a fitting unit (Enemy = any other team, as `CastRules`), Self spells go at once. It sends what the player asked; range, rank, cooldown and resource are the server's to refuse (the HUD will grey out what cannot be cast). Each order click leaves a `ClickMarker` with a new serial for the view. **[Guessing]** defaults: Normal cast on every key, aimed attack-move, until playtests say otherwise. |
| Keys (as built, M6 input c1) | Input System 6.7.0 (built in), new input only. `HollowCrown.View.ControlBindings` builds the `Player` map in code, one readable place for the defaults: right button order, left button confirm, Q W E R D F ability slots 0-5, A attack-move, S stop, Escape cancel, Alt self-cast. Since M10 the keys are listed in `Client.KeyTable` and the player's own in `GameSettings`; the map is made anew from them (see Settings). `ControlsDriver` feeds `PlayerControls` once a frame, keys before clicks; `GroundPick` turns the pointer into the ground point (plane y = 0; the map has no heights). |
| Input in the client (as built, M6 input c2) | Per frame in `ClientRunner`: input first (`ClientControls`: ground pick, `PlayerControls` against the scene as last drawn, commands queued on the `ClientSession`), then the client frame (the input message goes out), then units and the `ClickMarkerView` drawn. The marker answers a click at once, before the server does; the Claimant moves when the server says so (prediction is the next task). |
| The player's panel (as built, M6 HUD a) | `HollowCrown.Client.OwnHud` (in `ClientLink`, updated with each newer snapshot): bars, level and the way to the next, gold, skill points, respawn time, the match clock, Regalia, and each ability's button: `AbilityState` (Empty, Unlearned, Cooling, Blocked, NoResource, Ready, the first that applies), rank, cost, cooldown and whether a skill point may go there. Ready means what the server means: its cast would start, aim and range aside; both are checked against the live units every tick of a bot match. The wire carries only what is left of a cooldown, so its whole length is remembered from its first snapshot (joined midway: the ability's own, haste not counted). `HudText` writes names from content ids ("brakka.chisel_strike" is "Chisel Strike") until there are texts to translate, the clock and the cooldown's number. |
| The panel on screen (as built, M6 HUD b) | `HollowCrown.View.OwnHudView`, UI Toolkit built in code, draws `OwnHud` at the foot of the screen, laid out for 1080 lines and scaled with the screen's height (`HudPanel` in Resources, made by `tools/unity.sh setup`). It writes only what changed: bars are scaled, not laid out anew, and a frame without news allocates nothing (tested). A button is gold-edged when ready, blue without the resource, red while stunned, silenced or displaced, white-edged while casting; `CooldownSweep` is its dark part. A channel (recall; the Crown once in reach) is timed on the client from its first snapshot, since the wire has the order and not its start. A mouse click on the panel is no order; keys still act, aimed at the ground behind it. `RuntimePanels` (editor only) calls Unity-internal methods by name to lay out and draw a panel in batch mode, so a Unity upgrade may break the shot and the layout tests, not the game. **[Guessing]** size, colours and places, until the playtest. |
| What a Claimant can by nature (as built, polish) | A picture on the edge of the level's ring (`TraitView`) for the 21 who have a `passive`; the pointer on it says its name and what it does. `StatsText.Trait` writes "Name: what it does." from the data, `TraitText` takes it apart and names the picture: `PictureBook.Traits`, or that of the ability the passive brings (`fulk.talons`). A test reads the content for who has a passive, so that a new one without words or picture fails. |
| The shop on screen (as built, M6 HUD c) | `HollowCrown.Client.OwnShop` (in `OwnHud`) asks the sim's own `Shop` about the own Claimant as the snapshot has it: each piece's price with the parts owned taken off, whether the gold and a slot are there, whether the shop is open (near the own fountain, or fallen), and what each piece held sells for. `ShopView` draws it: P opens and closes it anywhere, to plan; gold-edged is for sale now, a red price is too dear, a faded piece has no room. `HudInput` takes every click on the HUD before the orders, with either button: it asks only for what is shown as possible, the server decides, and the click is no order to the Claimant. UI Toolkit's own events are not used, so tests press the same Input System devices as the game and a rebound button works on the HUD too. A price worked out in floats is cast to float before it is cut to whole gold: Mono multiplies wider than .NET. **[Guessing]** one click sells, with no undo: a playtest question. |
| Last hits and the fallen (as built, playtest 10, protocol 19) | A Claimant's basic attack does 15 more to a Levy, before its armor (`claimantAttackBonus` in levies.json, `Unit.ClaimantAttackBonus`); 200 bot matches with it moved nothing. `Client.LastHit` reckons the player's next blow by the server's own rules (attack, piercing, the Levy's armor), and `UnitBarsView` puts a white rim round the bar of whom it kills. Whom the player sees killed is told apart from whom it only lost sight of: the sim's `FallenLog`, in every `Snapshot` for 12 ticks, only what the team saw. `UnitViews` lets those topple (0.45 s), lie (3 s) and sink (1.2 s), by `Client.Topple`; four-legged ones and engines onto their side, others onto their back. |
| Bars over the units (as built, M6 HUD d) | `HollowCrown.Client.UnitBar` reads a unit of the scene: side, health and shield as shares of the bar (as long as max health, or as health and shield together when they are more), a Claimant's level and resource. A unit nothing hurts now shows grey unless it is an ally's: a Bulwark behind another, a monster walking home. `UnitBarsView` puts each past the far rim of the unit's top as the camera sees it, a fixed size in HUD units, all in one mesh under the panel; Claimants lie over Levies and the own one on top. Colours are the player's, not the team's: the own side is blue and the other red on either team, bodies and map too (`GreyboxMaterials.SeenBy`). **[Guessing]** sizes and colours, until the playtest; no colour-blind set yet. |
| Minimap (as built, M6 HUD e1) | `HollowCrown.Client.MiniMap` lists the marks from the `ClientMatchView`, so it shows what the team knows and no more; an enemy Claimant lost from sight stays, faded, for six seconds. `MiniMapView` draws it bottom right at 2.2 HUD units to the metre: the ground once, the marks and the camera's outline each frame. Left button: look there while held (`CameraRig.Look`), or send an attack-move being aimed. Right click: walk there; it never picks a target, a mark is too small to hit on purpose. Not in it yet: pings. **[Guessing]** six seconds, sizes, and that a locked camera comes back when the button is let go: playtest questions. |
| When things come back (as built, the owner's notes, 2026-12-30) | `HollowCrown.Client.ReturnsClock` (in `ClientLink`) has a mark for every camp, both pits, the Crown and each knight: there, waited for, or not known. The own half, the pits, the Crown and the knights are in the news. Of the enemy's half nothing is sent, and it stays so: the client counts as a player would, from the map's first time, and again when the team saw every creature of a camp fall (`Snapshot.Fallen`); any other is "not known". `TimersView` writes the times on the minimap and on a small plate over the empty place while the camera shows it, brighter in the last 15 seconds; a camp that is there is a filled mark, one not known an open one. The Crown's time stands there only for its last two minutes: it is in the middle of the middle lane. |
| Events on screen (as built, playtest i) | `HollowCrown.Client.EventsHud` (in `ClientLink`) reads the public news alone: a line for each pit and the Crown (seconds until it appears, there now, who wears it), both teams' gifts and siege, and one announcement at a time, found by comparing with the snapshot before: a minute ahead, when something appears, who took it and what it gives (numbers from content), the Crown put on and fallen, a Bulwark fallen and the way to a Throne open. The first news is the baseline, so whoever joins late hears nothing old. Five seconds each, two while others wait. `View.EventsView` draws the strip under the clock and the announcement below it, behind the scoreboard while that is up. `MiniMap` marks a great monster that is up, seen or not (everybody knows), where it is seen or else in its pit. |
| Pings (as built, polish, protocol 31) | G calls the team to the ground or the place on the minimap under the pointer, V warns of it (`PingKind`). `World.Pings` keeps each seat's last one and refuses a fifth in ten seconds; the fallen may ping. It is not in the state hash: it changes nothing by itself, and what the bots make of it (§6.1) goes through commands. `Snapshot.Ping` tells the own team alone, for five seconds, whole when one comes or goes and else a bit. `PingsHud` adds the name; `PingsView` draws a sign over the place, at the screen's edge on the way there while the camera does not show it, and the same on the minimap: a ring with an arrow, or a triangle, so that no colour is needed; `ping` and `ping.danger` are heard wherever it is. |
| The client's fog (as built, M6 HUD e2, protocol 9) | The server sends no fog, only who is seen. `HollowCrown.Client.TeamFog` works out what the team sees with the sim's own `VisionGrid`, from its own units (always in the snapshot), their content sight less Nearsight (`UnitView.Dim`, percent) and its own lanterns (`Snapshot.Lantern`), on the server's ticks. It is for drawing only, never for deciding who is visible. The wire's centimetre can put a unit in the next cell, so about one cell in 7000 differs. `MiniMapView` draws it as a texture; M8 can use the same grid for the ground. |
| Score (as built, M6 HUD f1, protocol 10) | `Net.PublicScore`, `Snapshot.Score`: every Claimant's unit, team, pick, kills, deaths, assists and respawn tick, its six pieces of Regalia (protocol 16; an enemy's as this team last saw them), and the last eight deaths (tick, victim, killer or none, assists) with the number of deaths so far, so a client knows which it has shown. The same for both teams, seen or not. **[Guessing]** The enemy's respawn time is public, as in most games of the genre. Whole in a full snapshot (about 115 bytes at 3:00), one bit in a delta until a Claimant dies or returns. **[Certain]** Over a whole Medium 5v5 at 200 ms it costs 0.1 kB/s a client: 7.59 and 8.17 kB/s on average (7.49 and 8.07 before), against the 12 kB/s target. |
| What everybody carries, on the scoreboard (as built, polish) | `ScoreHud.Regalia(line, slot)` turns the numbers of `Net.PublicScore` into pieces; `ScoreView` draws six small pictures in each line, and the pointer on one has its name and what it gives said under the board (`HintView`, `HudInput`). An enemy's are those it carried when this team last saw it, and the words say so. Nothing new on the wire. The board stands under the kill feed at its longest, so the two do not meet on a 4:3 screen either. |
| What a unit does (as built, M7 art, protocol 11) | `UnitView.Act` (attack, cast, recall, claim), `ActSlot`, `ActTick`, `ActWindup`: what a unit last began, since when, and when its blow falls, so a client starts a clip on time however late it hears of it. `Unit.Act` in the sim, set by `AttackSystem` and `CastingSystem`, dropped when called off; no rule reads it, so it is not hashed. It takes the place of the cast slot (`UnitView.CastingSlot(tick)` works that out). Told until 2 s after the blow and no longer, or a client could read from an enemy stepping out of the fog what it cast there a while ago. `HollowCrown.Client.UnitClips` turns it into a clip and a time in it (`ClipSet` holds each model's lengths and blows): a wind-up stretches the clip's first part to its length, walking breaks off what follows a blow, the run goes round by the ground covered. **[Certain]** Over a whole Medium 5v5 at 200 ms it costs nothing to speak of: 7.46 and 7.75 kB/s a client. **Known limit:** the own Claimant's clips come with the network's delay too. |
| The score on screen (as built, M6 HUD f2) | `HollowCrown.Client.ScoreHud` (in `ClientLink`) turns `Snapshot.Score` into lines: the own team first, names without titles, whole seconds until the fallen return, both teams' kills, and a feed of the deaths of the last six seconds, five at most. A line keeps its death's number, so the view writes it once. `HollowCrown.View.ScoreView` draws the kills beside the clock, the feed at the top right and the board while Tab is held; orders go through the board to the ground, but a click does not reach the shop behind it. **[Guessing]** Six seconds and five lines: for the playtest. |
| Names and levels (as built, the owner's notes of 2026-12-29 and 30, protocol 41) | A player's name is typed on the start page, kept in `settings.txt`, and goes with the hello: `Net.PlayerName` allows 16 of the letters of western and central Europe, digits, space and `- _ . '`, cleaned at both ends, so nothing a label could take for a command. Who has typed none is "Guest"; a bot has none. The server tells everybody who is called what (`Net.SeatNames`, reliable) whenever a person takes a seat or a bot takes it over; the sim, replays and films know nothing of names. `Snapshot.Score` has every Claimant's level. Over a Claimant's bar stands its name, and over that its player's (`BarWords`); marks stand above both. Names are looked up by side and looks, never by the unit, or a likeness would give itself away. An enemy's level is lit with "+2" beside it when it is ahead of the player, dull with "-2" when behind. The tab on the panel says whom one plays, and for seven seconds after a level what that gave. There is no filter for rude names yet. |
| Notices and coming back (as built, M7) | `HollowCrown.Client.ClientNotice.Of(link, now)` is what the client tells its player while there is nothing to play, and how the match ended: constant texts, nothing while the match runs; the end stands whatever the connection does. `NoticeView` draws it on the document's root, since the HUD's screen is hidden before the first snapshot. `LiteNetClientTransport.Keep(now)`, each frame after `Poll`: once the connection ended (LiteNetLib gives up after 5 s of silence) it connects again at once and then every second, with the token or, never welcomed, as new (`ClientSession.Retry`); not after a refusal, nor once `ClientSession.IsOver`. The server answers a connection with another key with `Refusal.Version`. After a gap longer than the history the interpolator holds every unit at the first new snapshot until the render time is there. `SeatMemory` keeps the seat's token in a file from the welcome until the match is over, so the game started again after a crash has its seat back; a token the server does not take before the first welcome was another match's, and the session goes on as new. |
| Level up, recall, the Crown (as built, M6) | Ctrl held with an ability's key levels it up, B recalls, a right click on the Crown where it lies claims it (`ClientLink.CrownOnGround`, null unless it is on the ground; an enemy standing on it is attacked first). The server refuses what is not allowed. `HollowCrown.View.CrownView` draws the Crown (greybox) where it lies and over the head of the one who wears it. |
| The palace grounds (as built, M7) | *Where things stand* is `HollowCrown.Client.MapDressing`, worked out from the map the sim runs on, no Unity: some 4,000 pieces of sixteen kinds (`Dressing`), west half made and mirrored, one PCG32 stream a part, so it is the same everywhere. Its rules are tested: where people walk nothing is higher than 0.25 m except the tall grass, which is the sim's brush to its edge; what is high stands on a wall, against one, or beyond the grounds; nothing hides ground that a 3 m wall did not. *What it looks like* is Unity's: `PaintedMesh` puts colour, candlelight, glow and motion into the vertices, `PalaceProps` / `PalacePlaces` / `StructureShapes` paint, `PalaceGrounds` cuts it into 34 m squares of at most three draws (things, ground, stone: three materials of one shader, `Palace.shader`, made by `tools/unity.sh setup`). Grass, cloth, flames, petals, embers and ravens move in the vertex stage: no script runs for the map. Candlelight is worked out per vertex as the map is built and only flickers afterwards, so there are no real lights. **[Certain]** 84 draws and 215,534 triangles for the whole map, built in 1.5 s in the editor; at 1920 x 1080 with 4x antialiasing one picture costs 2.06 ms in the middle and 1.47 ms in the orchard on a GTX 1650, the map alone, without units (`tools/unity.sh shot` logs it). The built game's own frame count in `play.sh --check` is no frame rate: that window is not shown. |
| Bulwarks and Thrones (as built, M7) | `HollowCrown.View.StructuresView` draws every structure of `ClientMatchView`, seen or not, and no longer `UnitViews`: one stands until `HasFallen` (which hears of a fall in the fog), then shakes, sinks for 1.6 s and leaves a ruin 0.3 m high, since people walk over it. Whoever joins later finds the ruin. The side's colour is on the top, where the camera looks. |
| Camera (as built, M6) | `HollowCrown.Client.CameraRig` keeps the ground point in the middle of the view: it pans at 35 m/s while the pointer is within 1 % of the screen's height of an edge (speed eased over 60 ms), follows the own Claimant while locked (Y; locked at first) or while Space is held (a 100 ms lag, so a walk stands 0.35 m off centre and corrections are hidden), and stays on the map. Each step is the exact solution over the frame's time: the frame rate changes nothing, and uneven frames do not shudder. From farther than 15 m it cuts (recall, respawn). Dead, a locked camera pans; the respawn brings it back. `HollowCrown.View.PlayerCamera` puts the Unity camera there (56° down, 26 m away, 40° field of view: 16 m to each side, 15 m up, 9 m down on 16:9), after the client frame and before the units are drawn; a click is picked through the view as last drawn. The pointer is confined to the window. Speed, zoom and locked at first are guesses for the playtest. |
| Drawing the own Claimant (as built, M6 prediction c) | `OwnMotion` (in `ClientLink`; `UnitScene.Update` takes it) draws it at `PredictTick`, where the server will have it when what is sent now arrives, on the line between the `MovePredictor`'s places after two whole ticks, facing as after the later. Every jump of that place (a snapshot that disagrees, a new order, the clock learning) goes to `CorrectionBlend`: its own straight ramp over 100 ms, so a chase or a knockback, held on 30 Hz snapshots, still draws at an even speed (three ticks to a ramp). A jump past 1.5 m shows at once. At most 2 s past the newest snapshot. One source for the place in every case: switching to the interpolated place while chasing would slide it back 100 ms and more. |
| Prediction clock (as built, M6 prediction b2) | `PredictionClock` (in `ClientLink`) learns the lead from the frames sent: from the interpolation clock's reading at a frame's send to the tick of the first snapshot that acknowledges it, the least of the last 8 (a sample is never less than the true lead; jitter and loss only add). `ApplyTick` = ceil(reading + lead - 0.05). Starts over when the interpolation clock jumps. Over the loopback: on the tick for 98 % of frames without jitter, within a tick for 98 % with 40 ms of jitter and 5 % loss, early rather than late. |
| Client prediction (as built, M6 prediction b1) | `ClientNavigation` keeps the server's grid from content (footprints open as the view learns of falls); `MovePredictor` replays unacknowledged frames from each snapshot, stepping as `MovementSystem` steps a move. Routes are planned once per order and kept, then located on by later snapshots, since a search depends on its start cell. Exact to the wire's centimetre, but for the rare route starting at a cell's edge (a short miss, corrected by the next snapshot). Chases, casts, claims, dashes and knockbacks are held on the snapshot. |
| Prediction's inputs (as built, M6 prediction a, protocol 8) | Server movement reads no other unit, so the own client can step its Claimant with the sim's own `NavGrid` and path code. What it cannot know is sent in the private block: the move speed now (mm/s), whether it may walk, whether a dash or knockback moves it. Not predicted: dashes and knockbacks (their start and length are the server's), walls raised during play (not on the wire), anything another unit does; those reach the client as corrections. |
| Client perception (as built, M6 c2b) | `HollowCrown.Client.ClientPerception` fills the bots' `TeamPerception` from a `ClientMatchView` alone (new `TeamPerception.Begin` / `Append`, slot order enforced, and a public `Sighting` constructor). What the wire does not carry comes from content by archetype: brain kind, radius, attack range (a Claimant's from its own stats at its level, without what Regalia or a stance add, which no player sees as a number). The fallen the view keeps are left out, as the perception leaves them out; units go in slot order, as the server lists them. Out of sight, a Bulwark's or Throne's protection comes from the view's news (`MatchNews.BulwarkProtected`, `ThroneProtected`: the rules of `StructureRulesSystem` over who stands), so it is never stale. Finding, fixed on the server: the perception read a remembered enemy Claimant's maximum health and level live, though its own comment said as last seen; now both are remembered with its place and health (both golden replays still match; they replay commands, so this shows the sim unchanged, not the bots' choices). **[Certain]** every tick of a Medium 5v5 for both teams, the client's perception equals the server's sighting by sighting in order (ids, team, role, brain, lane, visible, tick seen, protection; place, health and maximum to the wire's precision; radius; Claimant level; attack range, a Claimant's short only of a modifier): 1,214,240 sightings over 5 minutes, 5,874,954 over 20 (360 Claimant ranges short of a modifier); a lane of each team broken far out of sight, one Bulwark at a time, down to the Throne's protection; a Claimant whose range grows by level (test content); filling allocates nothing. |
| Client self (as built, M6 c2c) | `HollowCrown.Client.ClientSelf.Fill(BotSelf, Snapshot, UnitId)` fills a bot's own Claimant from its team's snapshot alone, as `BotSelf.CopyFrom` fills it from the live unit on the server: place, health and its maximum, resource, dead, level, mid-cast (a cast slot shown) and free to cast (no stun, silence or knock-up shown) from the Claimant's view; gold, skill points, ability ranks and cooldowns, Regalia, the order being carried out and the last hit from its private block; ability and Regalia definitions from content by wire number. False, changing nothing, for a Claimant without a private block (another team's). A ready ability is known as ready from now, not since when (no bot reads that). **[Certain]** every tick of Medium 5v5s from level 6, all ten Claimants, the filled self equals the server's copy, exactly but for place, health, resource and the order's point (to the wire's precision): 5 and 20 minutes (43,551 dead, 304 mid-cast, 1,851 unable to cast); each kind of order by hand (Medium bots never claim the Crown); a wind-up on the first slot (test content); no allocation. |
| Client bot (as built, M6 c3a) | `HollowCrown.Client.ClientBot` runs the server's `IBot` on a client, fed only its team's snapshots: each newer snapshot updates its `ClientMatchView`, refills and records its `PerceptionHistory` (`Record()`, so the reaction delay reads the history as on the server), replans its own `TeamBrain` from that perception and the view's news, and fills its `BotSelf`; then `BotContext.Set` and `Think`. `Think(Snapshot?)` returns the tick's commands; `Think(ClientSession)` thinks on the session's latest snapshot and queues them for the next input, refusing all while not joined. Its clock counts on by one each tick and jumps to a newer snapshot's tick, never back, so with a late or lost snapshot it keeps thinking on what it last saw. Nothing before the first snapshot. **[Certain]** in-process, every bot a client: in the first 90 s all ten shop, learn and walk out (the server bots' own test); a Medium 5v5 (seed 5) plays to the end, Team 1 winning at 42.2 min with 13 of 20 structures down and 170 Claimant deaths, no allocation after the opening. Beside server bots for 15 min, a twin thinking on snapshots issues the same commands (kinds, units, targets, slots; points within 1 m) on 91.1% of the 5,954 bot-ticks where either issues any, and its team brain plans as the server's (duty, push lane, Gaoler pit) on all but 8 of 270,000 bot-ticks, 13,200 of them off the lane. **[Likely]** the rest is quantised health and positions and attack ranges without modifiers (c2b). Over UDP: c3b. |
| Snapshot bots (as built, M6 c3b) | `Harness/SnapshotBots` (`harness chaos --play snapshots`): a `ClientBot` per UDP client, thinking on its session's latest snapshot alone and queueing into its next input; nothing reads the server's world. `IClientBots` (also `RelayBots`) counts each command once: relayed, unsent (past a frame's room) or offline (session down). **[Certain]** whole Medium 5v5s over UDP at 10x through 75 ± 15 ms and 5% loss each way: Team 2 won at 37.1 min (223 s wall) with no drops, and at 30.0 min (190 s) with a client dropped every 30 s (59 drops, all back); every input applied once, every command recorded, every client ending on its team's last view, the replay matching; 8.4 kB/s down per client, the same as relay bots. A bot cut off thinks on the frozen view it last had, which rarely calls for a command (0 of 19 drops in 30 s of a 3v3, where relay bots issue 94 in 29). Found on the way, a harness fault since M5: a client that joined again just before a stopped run's end had no snapshot of the last tick (the server sends one full snapshot every 15 ticks until acknowledged), so the settle now steps on, with inputs, until every client holds it. |
| Snapshot interpolation (as built, M6 entity views a) | `HollowCrown.Client.InterpolationClock` turns the local frame time into a render tick: it learns the server's tick-to-local-time offset from snapshot arrivals (each arrival moves it 5 % of its difference, the difference capped at 50 ms), draws `DelaySeconds` (100 ms, three ticks) behind it, jumps forward when a snapshot comes over 250 ms early (the client stalled), starts over when one comes 5 s old (a new match), and never returns an earlier tick. `SnapshotInterpolator.Update(history, latestTick, renderTick)` gives the units of the snapshot at or before the render tick, each between it and the next kept snapshot (place on the line, facing the short way round), snapped over 1.5 m per tick of gap, held past the newest (`Starved`); everything else a view needs is read from `From[unit.Index]`. **[Certain]** 5 min of a 5v5 with a third of snapshots lost: every drawn unit on its line at its fraction; 60 fps over a 50–90 ms, 10 %-loss link: 13 of 10,789 frames starved, half a tick per frame every frame, no unit drawn faster than 21 m/s unless snapped; no allocation. **[Likely]** 100 ms suits links with up to ~40 ms of jitter; worse links want a longer delay (a setting, not yet exposed). |
| Client frame (as built, M6 entity views b) | `HollowCrown.Client.ClientLink` is the whole client per frame, for Unity and tests alike: after the caller polls the transport, `Frame(now)` takes in the newest snapshot (the clock learns its arrival, the `ClientMatchView` updates), sends one input per tick (frames are faster; after a hitch one input, never a burst), and fills the `SnapshotInterpolator` at the clock's render tick. In Unity, `HollowCrown.View.ClientConnection` puts it on a `LiteNetClientTransport` and `ClientRunner` runs it from a scene. Packages: the client is `com.hollowcrown.client` (`file:../../sim/HollowCrown.Client`), LiteNetLib the netstandard2.1 DLL of the NuGet version the csproj pins, as the embedded package `unity/Packages/com.revenantx.litenetlib` (hash in its README). **[Certain]** in Unity's runtime against the real server process over UDP on one computer: joined in 0.09 s, 30 snapshots and 30 inputs a second, frames drawn about 3 ticks behind, no clock jumps. |
| Unit scene (as built, M6 entity views c1) | `HollowCrown.Client.UnitLooks`: each wire archetype's kind (Claimant, Levy, Structure, Monster; Unknown for 0) and catalogue radius. `UnitScene.Update(interpolator)`: a `SceneUnit` per drawn unit (place, facing, snap; archetype, team, health 0 to 1, dead, hidden, invulnerable; kind, radius) and the units appeared and gone since the last update, so the Unity view pools by `UnitId` (a reused slot is gone then come). No allocation. Hidden is Kesh inside an allied Levy, only ever an own unit; brush is not on the wire. |
| Unit views (as built, M6 entity views c2, bodies M7) | `HollowCrown.View.UnitViews.Apply(scene)`: one pooled `UnitObject` per drawn unit, gone ones put away and reused first, so objects made = the most drawn at once. Placed by `MapSpace` (sim x, y = world x, z), turned by facing (`LookRotation(cos, 0, sin)`). A Claimant with a model from Blender (`ClipSet.ByUnit`) is that; every other Claimant, Levy and monster is a body painted in code (`BodyShapes`, `ClaimantShapes`; 68 to 560 triangles), one mesh per kind and side, the side's colour in its vertices. How it walks, strikes, flashes and pales is `HollowCrown.Client.BodyMotion` (no Unity): legs go round with the ground covered, the blow lands when the wind-up ends, all of it in the 32 bits of `MeshRenderer.SetShaderUserValue`, which `Palace.shader` reads; so all bodies share one material and are drawn together. A dead Claimant hidden. A Claimant nobody has painted yet is somebody in a coat. |
| Relay bots (as built, M5) | `Harness/RelayBots`: utility bots think on the world the server process holds, through a `BotDriver` whose commands go to a queue of its own (new overload), and each command goes to the `ClientSession` of the Claimant it names and crosses the wire with that client's next input. So the server sees the traffic of real clients (handshakes, sequences, acknowledgements, and on a bad link late and lost packets), and the match is the bots' own. A test and load tool, not a player: they see the live world, not their snapshots. **Why not a bot that plays from snapshots alone (yet):** it needs everything the HUD needs (fogged-enemy memory, the pit, camp and Crown timers, sieges, Bulwarks, which are not on the wire), so it is the M6 client match view, built once for both. **[Certain]** measured: a whole Medium 5v5 played by 10 relay clients (seed 4) ended Team 1 won at 33.6 min, 12,839 commands all relayed, taken and recorded, none refused or dropped, the server's replay matching, 5.0 kB/s per client on average; 10 clients over UDP on loopback for 900 ticks, every input and command taken. |
| Link simulator (as built, M5) | `HollowCrown.Server.LinkProxy`: a UDP relay on a thread of its own between clients and the server. Each datagram is held for a one-way delay drawn from [min, max] ms (jitter reorders them, as the internet does; with none, order is kept) and a share is dropped, each way, from a seeded PCG32. Each client gets its own socket towards the server, so the server sees one address per client. Conditions can change while it runs. Real packets are lost, so LiteNetLib's real resends, sequencing and acknowledgements are what get tested. Not for production: it copies each datagram. `--latency MIN-MAX --loss P` on the server put it in front. |
| Chaos test (as built, M5; `--play`, M6 c3b) | `harness chaos [--size --seed --bots --latency MS --jitter MS --loss P --speed N --ticks N --drop-every N --play relay|snapshots]`: a server, a `LinkProxy` in front, a UDP client in every seat played by relay bots, paced like the real host. It fails if a client does not join, an input never arrives or arrives twice or out of order, a command goes unsent, dropped or unrecorded, a client ends without exactly its team's last view, a client falls 64 ticks behind, the server refuses anything, the match finds no winner within an hour, or the server's replay does not play back. It reports lag (mean, p99, max), the longest input stall, snapshots full and delta, bandwidth and what the link lost. **[Certain]** measured, a whole Medium 5v5 at 75 ± 15 ms each way and 5 % loss each way, in real time (seed 4, 36 min wall): Team 1 won at 35.9 min; 646,760 inputs sent and taken, none refused; 19,089 commands relayed and recorded; 5.0 % of 706,038 datagrams up and 5.0 % of 1,036,910 down lost; 7.9 kB/s down per client; mean lag 3.1 ticks; the replay matches. Two findings: the last snapshot of a match went unreliable, so a client could miss the end (now reliable); and the reliable inputs stall up to 2.3 s (Client row). That run had no pacer and shared the machine with builds (9 full snapshots per client); a quiet paced 2-minute run: 1 full snapshot, p99 lag 4 ticks, max 14 after joining, inputs stalled at most 69 ticks. With unreliable inputs (Client row) the run also checks every frame applied once, no message refused, and fails on a stall of 32 ticks or more; the same 2-minute run now stalls at most 3 ticks. `--drop-every N` drops a client's connection every N ticks, in seat order, turn about a hang-up that comes back a second later and a silent loss of its socket that comes back at once from a new one; the run then also fails unless every dropped client came back with no frame given up, counting the server's stops in the recording. **[Certain]** measured, 5v5 for a minute at 75 ± 15 ms and 5 % loss, a drop every 20 ticks: 89 connections dropped, 89 came back, all 79 frames applied once, 0 refused, the replay matches; 15 s of a 3v3 with a drop every half second (29 drops) runs in the ordinary suite. 10 seconds of it run in the ordinary suite. `--return-until N` keeps a client that hangs up after tick N away until the end. A client away when the match ends is turned away on its return (`MatchOver`: the server closes an ended match), so the run then expects that refusal, once per such client, and does not ask it for the last view. **[Certain]** found by a verify that failed once in about seven runs: a client hung up 4 ticks before the end, inside its 30-tick return, and the harness wanted it back; over UDP the end tick moves from run to run, so it was chance. The whole 5v5 test now passes `--return-until` 30 min so every run ends with clients away. **[Guessing]** open for M8: a player away at the end sees no result from the match server; the lobby has to tell them. |
| Bandwidth (as built, M5) | `MatchServer` counts every client's payload bytes per second of match time, down (snapshots, welcomes, refusals) and up (every message, refused ones too), per seat across reconnects: a seat's second counts when a client held it at any tick of it, and the last, short second of a match counts too. `Bandwidth` keeps the sum, the worst second and a 64-byte histogram for the 95th percentile (never above the worst). `LiteNetTransport.TryGetWire` reads the library's own counters for a connection (bytes, packets, resent), and `WithIpHeaders` adds 28 bytes a datagram. `BandwidthLog` writes a line per seat (this interval, match mean, p95, worst, up, and the connection on the wire since it joined) and a summary against the target; the server logs it every `--stats-every` ticks (60 by default; 0 never) and at the end, the chaos run every 5 minutes and at the end. **[Certain]** measured with the chaos run at 75 ± 15 ms and 5 % loss each way, Medium bots, seed 4: a whole 5v5 (28.8 min of match time at 10x): 8.2 kB/s down per client on average, p95 at most 11.5, worst second 15.0, up 0.18; none of 10 over the target on average. The first 5 minutes in real time: 5.7 down (p95 9.5, worst 10.9), 0.13 up; on the wire with headers 6.6 down and 1.1 up, the library's acknowledgements most of the way up. **[Likely]** the late game is the peak: more units in sight and deltas less often empty. The worst second is over 12 kB/s, so a client on a link of exactly 12 kB/s would queue for a moment in a big fight; the target is an average, and M8 decides if the worst second needs a cap. |
| Interest management (as built, M5) | Fog of war is the interest filter: each team's snapshot holds its own units and only the enemies, shots and areas it can see (§3 Snapshots), and the server sends a client only its own team's. **[Certain]** checked end to end through the server for a whole 5v5 (every tick, every message decoded, deltas included): no enemy unit, shot, area, caster, target, private block or Crown wearer that the team could not see. No distance culling: a team's own units are few, and the heaviest seconds are fights in sight. The bots' team brain leaves a Claimant a person plays out of its crown plan (`BotDriver.SetHeld`). |
| Replays | Store seed + build ID + command stream. Re-simulate on the same build. Small files (≈ 1 to 3 MB per match); **[Certain]** measured as built: 11 KB (1v1, 23 min) and 88 KB (5v5, 37 min) gzip, with a content fingerprint in place of a build id (§10). |
| Settings (as built, M10) | `Client.GameSettings`: a few choices each for sound, picture, camera and orders, how each ability is cast, and a key for each entry of `KeyTable`. A key that is taken changes places with the one asked for, so nothing is ever without. Kept as words in `settings.txt` in the game's folder; a line that makes no sense leaves that setting at its default. `SettingsPage` is the page before it is drawn, `SettingsView` draws it, `SettingsDoor` opens it on a panel and a pointer of its own: from the start page, by Escape in a match (`MatchMenu`), or by a button on the page where one chooses and under a match looked at again, where Escape already leads out; all of it goes on meanwhile. Sound and camera go by a change at once; keys and colours when the page closes, by making what shows the match anew (`ClientRunner.Turn`), after which `UnitScene.TellAgain` says once more who is there. **Colours of the sides:** with the most common colour blindness the green of one's own bar and the red of an enemy's are nearly one (17 apart in Lab; 114 for other eyes), so one other set serves every kind: cream, blue, orange and grey, no two nearer than 38 (`SideColours`, tested with the simulation of Machado and others, 2009). **Size of the HUD:** 80 to 120 %. `HudSize` scales each part from its own edge of the screen, so nothing is laid out twice; `HudFit` moves the panel left as far as the small map needs, and on a narrow screen (4:3) makes both as large as fits, whatever is set. Under the shop and the recap it is 100 % at most. What floats over units keeps its size. A check of a build goes by the defaults, or by `play.sh --set NAME=CHOICE`. |
| Death recap (as built, M10, protocol 27) | `CombatService.Deal` is told which ability the damage is of: an effect knows it from its content path (`EffectOwner`), and burns, wounds, casks and summoned creatures keep it. `HurtLog` holds the latest 2,048 harms done to Claimants by others than their own side; nothing in the match reads it, so it is not hashed. When a Claimant falls the server adds up its last 15 s, of this life only, by source, ability and type (`Net.DeathRecap`, 32 lines at most, reliable) and sends it to that player and nobody else. It names an enemy the player never saw: by then they know. `RecapHud` puts it into words once: at most four sources by name, the most harmful in the most parts, the rest together as Others; `RecapView` draws it. A match looked at again has none |
| End of the match (as built, M10, protocol 28) | `MatchTally` counts for each seat as it happens: damage to enemy Claimants (what a shield took too), to buildings, taken from others than one's own side, health really given back, all gold paid, last hits. Nothing in the match reads it, so it is not hashed. When the match is over the server sends everybody `Net.MatchReport`, reliable, after the last snapshot: the result, the tick, and a line for each Claimant with level, kills, deaths, assists, those numbers and what they carry, seen or not. A client that missed the last snapshot learns from it that the match is over. `ReportHud` puts it into words once and marks the most of the match in each column; `ReportView` shows it 3.5 s after the Throne fell, so that one sees it fall, and it stays when the server is gone. From there: watch it again, or back to the start. Started without the start page, it offers to leave the game. A match looked at again has no such page |
| Messages (as built, M10) | Every `ClientNotice` where there is nothing to play has a title, a line with what the player can do, and where Escape leads (`Escape`, empty while joined: there it opens the settings, which have the way out). `MatchMenu.Leaves` is true in the frame of that Escape; `ClientRunner` then ends the game, or `HomeRunner` goes back to the start page, which shows the same line and "Escape: stop trying" while it waits. `LiteNetClientTransport` looks the server's name up without holding a frame, takes an address of the older kind first and keeps it; a try that never reached a server ends with `ClientSession.OnFailed(ConnectTrouble)`: no address, or no socket. The server refuses past its limit with `ServerFull`; for a session that had a seat or a place among the choosers that is no end, it keeps trying. `ClientNotice.Broken` is for a game that could not even begin (`PlayerLaunch.Mourn`, `HomeRunner`). What could not be written to the disk is told where it matters: `MatchShelf.Failed` on the page at the end, `GameSettings.Unkept` on the settings and the start page. |
| Why a key did nothing (as built, M10) | `PlayerControls.Asked` is what the last key asked for (aim, cast, cast at oneself, cast at nothing, rank, recall), with a serial number. `Client.WhyNot` (`OwnHud.Why`) hears it once a frame after the presses and answers from the own panel by the server's rules: constant texts, 1.6 s, counted by the match's time. What the server may still do is not called a failure: a cooldown within `HeldCast.WaitTicks` is passed over; a stun, silence or dash is said only after 0.3 s, and a cast that looked well is judged once more then, because the panel is a moment behind; the words go as soon as the ability winds up or its cooldown rises. Aiming says only what a click will not mend. Out of reach says nothing: the Claimant walks there. `OwnHud.Barred` is what keeps one from casting at all, `HudAbility.Barred` from casting this one: rooted, or behind the ballista, only what moves one is barred, and with no grave in reach Wilmot's Up Again. `WhyNotView` keeps its place over the panel while empty, so nothing moves; `AbilityButton.Shake` moves the button 5 px for 0.3 s. No sound, as it would come often. The rule that every press does something or is explained is held by `WhyNotTests` against a real server |
| Practice (as built, M10, protocol 29) | `Setup/PracticeGround` is a 3v3 on the ordinary map in which whoever has given no order is a dummy, so a friend who joins stops being one with the first order. A dummy never acts, has the level of the highest player, is left alone by Bulwarks and Levies, stands up 2 s after it falls, and after 3 s in which nothing happened to it is whole again at its place; beside a player only half whole, so that a healer has somebody to heal. What the player wants is a command like any other (`CommandType.Practise` with a `PracticeAsk`), refused in every other match: a level or all of them, 5,000 gold, full health, no cooldowns or mana cost, Levies, and the dummies brought here: seven metres ahead, or where there is room if a wall is there. The shop sells everywhere. The public news say how the match is set. `PracticeHud` counts the player's own hits until three seconds pass without one; `PracticeView` is the panel at the left. A `Hello` asks for it (the button on the start page), or the server is started with `--practice` (`play.cmd --practice`). It is not recorded |
| Tutorial (as built, M10) | Eight lessons in a practice match, each done before the next comes, or skipped: walk, attack, learn an ability, use it, buy, last hits, a Bulwark, recall. `Client/Lessons` reads off the snapshots what the player has done, so the server knows of no pupil; it only asks the match for Levies, once, when the lessons come to the shop. The words name the player's own keys. `LessonsView` stands at the top right, in the kill feed's place, clear of the shop and its advice. A button on the start page, or `play.cmd --learn` |
| Credits (as built, M10) | `licences/` has a file for each thing in the game that others made: its name, what it does, what its licence is called, and the licence as its makers wrote it. `tools/licences.py` gathers them from their own files (our packages, the notices of Unity's packages, the names in their shaders, and the libraries Unity compiles into `GameAssembly.dll`): run it again after an upgrade, `LicencesTests` fails until then. A build puts the folder beside the game, and `CreditsPage` / `CreditsView` (**Credits** on the start page) read those very files, so the page cannot differ from them. **[Certain]** the font, the network library, FXAA, FidelityFX, ACES, Brotli and the hash libraries ask for their notice to go out with a program. **[Guessing]** that nothing more is owed for what is inside `UnityPlayer.dll`: Unity's editor comes with no list of it; ask before the game is sold. |
| When something breaks (as built, M10) | **The game** (`Reports` in the client, `ErrorWatch` in Unity) writes a text file into `reports/` in its own folder for each error, once however often it comes and five at most in one run: version, computer, match and tick, the error, and the last forty things the game said. While it runs it holds a file open; one that nobody holds at the next start is of a game that broke off, or was ended from outside, and becomes a report too. The newest twenty are kept. The player's name on the computer is taken out of the paths. The start page tells of a new one and opens the folder; **nothing is sent**. A check of a build writes none. **The server** (`Failures`) keeps the error of a match that fails and, if it was recorded, the match until then, fifty at most: the simulation always plays the same, so `replay check FILE` of the harness runs into the same error on any computer, if the simulation made it. In a lobby the other rooms go on; a server of one match ends with 3. `tools/play.sh --reports` lets the built game fail, break off and end well, and looks at what it wrote. |
| Watching a match again (as built, M9, protocol 26) | When a match is over, and never before, the server sends everybody in a seat its `.hcr` file (`Net.Recording`, reliable, up to 1 MiB); `MatchShelf` keeps it in the game's folder `matches/`, named after when it was and the player's seat. The start page lists them (`MatchesPage`, `MatchesView`). A `Tape` plays the file again on a thread of its own and keeps what a server would have sent both sides in every tick, a whole snapshot every 5 s and deltas between; a `Film` runs it past an ordinary `ClientSession`, so everything that draws a match draws this one, and one sees only what that side saw. **[Certain]** measured in the container on the golden 5v5 of 27:35: all of it ready after 18.9 s, 39.2 MB, a jump reads its messages in 3.75 ms (28.6 at worst). In the built game on the owner's computer a jump holds the picture up for 0.12 to 0.14 s, for the panel is made anew, and one to the other side for 0.42 to 0.47 s, for the whole map changes colour. A file made with other content is listed but cannot be played; one from before a change of rules plays, and it says from when on it went another way (every checkpoint is compared) |
| Security | Server validates every command (cooldowns, range, cost, line of sight). The client is never trusted. As built: a client's commands name no unit; the server decodes them as orders for the one Claimant that connection owns, so no message can steer another unit. The decoder never throws: a message cut short, out of range, with an unknown type, over 16 commands, or with bytes or padding bits left over is refused whole. Encrypt the session with a per-match key issued by the matchmaker. |
| Test harness | LiteNetLib's built-in simulation: 0 to 250 ms latency, 0 to 10% loss, jitter. Bots play full matches through it in CI (§11.3). |

---

## 4. Performance budgets

| Target | Budget |
|---|---|
| Client frame rate | **144 fps** on a mid-range GPU at 1440p; **60 fps** minimum on integrated graphics (Iris Xe / Radeon 780M class) at 1080p low. **[Guessing]**: confirm the min-spec with real hardware. |
| Client CPU frame | ≤ 6.9 ms main thread at 144 fps; ≤ 4 ms for game scripts. |
| GC | **0 bytes allocated per frame** in steady-state gameplay (Profiler: GC Alloc column). |
| Draw calls / SetPass | ≤ 1,500 draw calls, ≤ 150 SetPass calls in a team fight. |
| Server tick | ≤ 5 ms per tick per 5v5 match, so one core hosts several matches. |
| Input latency | Click → move indicator → character turning in the same frame (predicted). |
| Load | Match load ≤ 15 s on SSD. |

Measured with `tools/play.sh --measure` (a staged fight that never ends, no window); method and results: [`PERFORMANCE.md`](PERFORMANCE.md).

### 4.1 Techniques that matter for this genre

Written before anything was measured. What M8 measured and therefore left out: [`PERFORMANCE.md`](PERFORMANCE.md).

- **Minions (up to ~100 on screen):** GPU instancing with **vertex animation textures (VAT)** or GPU skinning
  instead of 100 Animators. **[Likely]** The single biggest client CPU saving in this genre.
- **Characters (6 to 10):** normal Animator or Playables; layers for upper body casting while moving.
- **SRP Batcher** for all materials; shared shaders; texture atlases; LODs on map props; occlusion is mostly
  pointless for a top-down camera, so rely on frustum culling and LODs.
- **Fog of war on the GPU:** the team visibility grid uploaded as an R8 texture, blurred and reprojected in a
  full-screen pass or sampled in materials.
- **VFX:** VFX Graph only where GPU compute is guaranteed; otherwise Particle System with pooled instances.
  Hard caps per effect type.
- **UI:** UI Toolkit; split static and dynamic panels; health bars drawn as one instanced mesh, not as 100
  canvases.
- **Pooling everywhere:** projectiles, VFX, floating text, views, audio sources.
- **Burst + Jobs** for the client-side heavy hitters only (health-bar layout, fog upload, VAT updates). The
  sim stays plain C# so it can run outside Unity.
- **No** `GameObject.Find`, `FindObjectOfType`, `SendMessage`, `GetComponent` in per-frame code, LINQ or
  `foreach` over interfaces in hot paths, string concatenation per frame. The lint hook flags the obvious cases.

---

## 5. Game feel: what makes it smooth and fun

**[Likely]** In this genre "feel" is mostly **responsiveness + readability + feedback**:

1. **Zero perceived input lag.** Predict the local character's movement; show the click marker instantly;
   start the cast animation on key press.
2. **Input buffering (as built, M7).** A key pressed up to 5 ticks (167 ms) before its cast can start (cooldown, stun,
   silence, too little resource) waits and goes off on the first tick it can (`Unit.HeldCast`); one pressed during a
   wind-up waits for its end, however early. The last key counts. Until then, and if it never can, the Claimant goes
   on with what it was doing: a key pressed too soon stops nothing. **[Guessing]** Tune 100 to 200 ms in playtests.
   **Free feet:** an ability that moves its caster (`AbilityDefinition.NeedsFeet`, from its effects: `Dash`, `Rise`, `Reel`
   on oneself) is not cast while rooted or behind a ballista, as nothing is while stunned. Until 2026-12-27 it was, for
   the mana and the cooldown, and went nowhere. Spells do not need it: Candle Step is the way out of a root.
   **Nothing for nothing:** an ability that could only come to nothing is not cast either. Whom it is no use on it cannot
   be aimed at (`TargetFilter.OwnLevy` for Kesh's Turncloak, `Companion`, another than oneself, for Grael's Oath of Guard),
   and what else it needs is asked before it costs anything, and again when the wind-up ends (`INeedEffect`: a grave of
   Wilmot's in reach, somebody for Wren to be bound to). `Client.CastNeeds` judges the same from the snapshot, so the
   panel says what is missing. `NothingForNothingTests` puts every aimed ability on everybody it can be aimed at. A miss
   still costs what it costs.
3. **Going on after a cast, and attack timing (as built, M7).** After a cast the Claimant goes on by itself with the
   walk, attack or attack-move it was on (`Unit.AfterCast`); after walking into range for the cast only with a fight,
   not with the old walk. An instant cast costs a walk no step and an attack no wind-up. A click during an ability's
   wind-up does not break it (the last one counts); only Stop, crowd control or a lost target ends a wind-up early.
   An attack's *wind-up* is cancelled by a move, its *back-swing* never holds the Claimant.
   **On the way (2026-12-29, after the owner's third match: "the player stops and that is pretty annoying when you want to
   kill but cannot reach").** *Casting:* through the wind-up of a basic ability the Claimant goes on where it was going, at
   0.6 of its speed, its eyes on the aim (`CastRules.WalksOn`); a click turns that walk at once. It stands for its great
   ability and for what moves it. What it aims in a direction, and a circle round itself, go with it, and so does the
   warning on the ground. *Striking:* whoever chased somebody as fast as itself never landed a blow, for it was always one
   tick's step behind and each blow was called off. Now a Claimant begins a blow up to 0.15 m past its reach
   (`AutoAttack.Lunge`), a blow begun lands up to 1 m past it (`Leash`; a dash is further), and meanwhile it goes after its
   target at 0.8 of its speed with a weapon in hand and 0.5 from afar. So equal legs give one blow and faster ones all of
   them. The wind-up takes 0.2 of the time between two blows, 0.25 before. Levies, beasts and Bulwarks strike as they did.
   Legs run under a body that strikes or casts (`ClipPose.Legs`). The client draws all this
   without waiting for the server (`CastForecast` tells `MovePredictor` how long a cast stands, or slows: 0.2 cm off at the
   median with 120 ms each way, as for plain walking); casts that dash, hide or need a walk into range wait for a
   snapshot.
4. **Quick cast, quick cast with indicator, and normal cast** as per-key options; attack-move; self-cast modifier.
5. **Telegraphs** that are honest: the indicator equals the real hitbox. Enemy telegraphs are team-coloured and
   readable in under 200 ms.
6. **Hit feedback:** a hit flash on the target, a short impact sound, a small number pop, a micro camera shake
   only for the local player's big hits. Hit-stop of 30 to 60 ms on heavy ultimates only.
7. **Audio layering:** every ability has cast, travel, impact and an audible cue for enemies off-screen.
8. **Readability:** silhouettes distinct at default zoom; one colour language (allies blue/cyan, enemies red/orange,
   neutral yellow); characters readable at 50% screen-space size.
9. **Camera:** smooth edge-pan, locked/unlocked toggle, space to centre, no motion sickness from shake.
10. **Pacing targets:** first meaningful fight by minute 3, matches 25 to 35 min,
    comeback mechanics through bounties.

Reading list for this section: Steve Swink, *Game Feel* (2008); Jonasson & Purho, "Juice it or lose it"
(GDC Europe 2012).

---

## 6. Bots

**[Certain] Bots send exactly the same `Command`s as human players.** That is what lets one bot codebase do
four jobs: fill matches, run headless soak tests, generate balance data and act as network test clients.

### 6.1 Architecture: utility AI with a thin behaviour layer

- **Perception:** a per-bot view filtered by its team's fog of war (bots must not cheat; cheating bots teach
  players wrong habits and make balance data useless).
  *As built (M4, `Bots/Perception.cs`):* `IBot.Think` gets a `BotContext`: its own Claimant, its team's
  `TeamPerception`, the shop and the command queue. There is no `World` in it; a test checks that by reflection.
  The perception copies, never references, each unit: own living units; enemies and monsters the fog shows;
  enemy structures always (they are on the map), with health as last seen (full if never seen) and gone once
  seen fallen; enemy Claimants lost from sight, at the place, tick and health of the last sighting, until seen
  again or seen to die. `BotDriver` refreshes both teams once a tick. **[Likely]** Known by real players too:
  structure positions. Not known: anything else in the fog, including whether a fogged Claimant has died.
- **Considerations → scores:** each candidate action (last-hit, harass, retreat, use ability X on Y, buy, recall,
  take objective, group up) scores 0 to 1 from curves over inputs (health %, enemy health %, gold, cooldowns,
  wave state, distance to tower, numbers advantage). Highest score wins, with a small commitment bonus to avoid
  dithering. Reference: Dave Mark's GDC talks on infinite-axis utility AI.
  *As built (M4, `Bots/Utility/`):* a `ResponseCurve` (polynomial or logistic, Dave Mark's m/k/b/c parameters,
  input and output clamped to 0..1, NaN scores 0) turns one `Consideration`'s input into a score. A
  `UtilityAction` multiplies its considerations and its weight, each first lifted by Mark's compensation
  s + (1 − s)·(1 − 1/n)·s so that more considerations do not by themselves sink a score; any zero vetoes it.
  A targeted action is scored once per candidate in the perception. `UtilityReasoner` runs the best
  (action, target) pair; the one it is already doing, on the same target, gets ×1.25; ties go to the action
  listed first; 0 bytes a think. `UtilityBot` weighs four actions: heal (in the fountain, until about 98%), retreat
  (logistic around 30% health; recalls, or walks when an enemy Claimant is within 8 m, and drops a recall when
  one walks up), fight each foe within 8 m that no enemy Bulwark covers (nearness, kind: Claimant 1, Levy 0.45,
  structure 0.35, how wounded it is, the odds as the share of visible Claimant health within 10 m on its side, each
  Levy within 7 m of the target counting for a fifth of the bot's own full health, its own health; a Claimant under
  his Bulwark never, Levies there or not, since hurting him draws its fire), and hold the lane (a flat 0.15). Shopping and learning are not decisions: as the Dummy.
  *Pings (`TeamBrain.Hear`, `UtilityBotHeeding`):* called by a person, the three nearest healthy bots within 70 m come for
  twelve seconds (0.55: over the team's plan, under a good fight; whoever claims the Crown stays at it) and strike the
  enemy Claimant or the great monster there; warned, those within 12 m of the place walk home until they are out of it or
  five seconds are over (0.8). Bots never ping, so matches among themselves are as before. A bot that plays from
  snapshots alone (`ClientBot`) does not listen.
  **Measured, not assumed:** against Dummies over twelve 5v5 matches (three line-up splits, each brain on each
  line-up and each side) it won 7: no better than a coin. Two lessons from the first weights, which won 1 of 4:
  odds must guard every target, not only Claimants (else an outnumbered bot farms Levies while it dies), and a
  wounded Levy must not outrank a Claimant trading with it. The ladder test (`BotLadder`, run by name) is the
  yardstick for the tiers. **[Certain]** Nothing in combat is random, so a bot match is the same for every seed:
  only line-ups, sides and bots vary it.
- **Execution:** short state machines per action (e.g. Retreat → path to tower → recall when safe).
- **Team brain:** a lightweight coordinator assigns lanes, calls objectives and groups for fights.
  *As built (M4, `Bots/TeamBrain`, `Bots/MatchNews`; how many go, and which bots, changed in playtest i, below):* `MatchNews` is what every player knows from the screen
  (when and where the crown appears, whether it lies on the ground, who wears it and where: the Crowned one is
  seen by all). One `TeamBrain` per team plans each tick from the news and its own team, never the enemy's fog,
  and gives each living Claimant a `Duty`: Lane (default), Contest or Claim. From 30 s before the crown appears,
  everyone at half health or more gathers at the dais; once it lies there the healthy one nearest it claims and
  keeps the job until below 35% or dead; once anyone wears it, everyone goes back to the lanes. Duties from an
  older plan read as Lane, so the dead hold none. Bots whose profile `FollowsPlan` (Hard only: objective timers
  are Hard's) weigh two actions: contest (walk to the crown, 0.45, above holding and below most fights) and claim
  (0.9, only with no enemy Claimant close, since any hit breaks the channel).
  **[Certain] Measured:** Hard bots take the crown within seconds (9 s after it appeared in the probe), but Hard
  still beat Medium only 5 of 12. **Pacing finding:** in that probe the match was decided by minute 17 (Hard had 4
  structures, Medium 8), and bot matches end at 17 to 34 minutes, so a crown at 20:00 mostly arrives after the
  game is decided. Whether it should come earlier is a design call for playtests (owner), not a bot fix; the
  Gaoler (8:00) and the jungle are the bots' next levers.
  *The Gaoler (coordinator b):* `MatchNews` adds both pits (up or not, next spawn tick: **[Guessing]** public, as
  timers are in the genre), each team's siege end, and how many Claimants each team has alive (the scoreboard).
  With no crown plan, the brain picks a pit (the one nearest its living Claimants' mean position, since both pits
  are as far from either Throne; kept once chosen), and only when it is up or due within 15 s, the team is not
  sieging, its Claimants at half health or more average level 6, and it is ahead (more Claimants alive than the
  enemy) with four healthy (once committed: one down and three healthy still hold). Then every healthy Claimant
  gets the Gaoler duty, which a bot acts on only if its profile `TakesGaoler`: **no tier does today** (below). A bot on it
  waits 6 m from the pit on its own side until three allies are within 10 m, or the Gaoler is already hurt, then
  fights it. A bot hit in the last 2 s, or with an enemy Claimant within 8 m, walks home instead of recalling (a
  monster's next hit would break the channel anyway).
  **[Certain] Measured, five Hard bots at full health with no enemies:** level 4 never killed it in two minutes,
  level 6 in 34 s, level 8 in 30 s, nobody dying. In a real Hard v Medium match the Hard team averaged level 4 at
  8:00 and 6 at 15:39, when it first went. **Pacing finding:** with today's experience the Gaoler waits half the
  game for bots; a level-4 team at 8:00 cannot take it. Either experience is slow or the Gaoler is tuned for later
  than 8:00 (owner, with the crown finding above).
  **[Certain] Measured, 64 matches each (every split of the ten Claimants, both line-ups and sides):** Hard beat
  Medium 25 of 64 leaving the Gaoler, 18 taking it when ahead, 11 taking it when not outnumbered. One standard
  deviation is about 4 of 64, so taking it is a loss for these bots: five of them leave the lanes around minute 16
  for a 3-minute siege that does not pay for it. So `TakesGaoler` stays off until the bots can defend lanes while
  they take it (coordinator d) or the pacing changes. **And Hard is worse than Medium (25 of 64, 39%)** even
  without the Gaoler: the open "Hard stronger than Medium" task is a real gap, not noise. The twelve-match ladder
  cannot see this (it cannot tell 7 from 9); `Wide_ladder_*` (64 matches, about 8 minutes) is the yardstick now.
  *The jungle (coordinator c):* `MatchNews` adds the camps with their side, up or not and respawn timer;
  **[Guessing]** a team knows its own half's camps (its jungler cleared them), and bots read only their own side's.
  A bot seated as the Jungle role, if its profile `Jungles`, weighs "clear a camp" (0.3: above holding the lane,
  below any fight, the crown or the Gaoler): the nearest camp up on its side, kept until cleared, weakest visible
  member first, started only above half health and finished down to the retreat share. **No tier jungled at M4 (every tier's hunter does since 2026-12-24, §13):**
  over 64 matches against Medium, Hard won 29 laning and 24 jungling, and Medium jungling won 28 against Medium.
  **[Guessing]** Why: these bots did not gank then (they do now, §13), so a jungler in its camps left its mid laner alone against two,
  and the camps' gold and experience do not make up for it.
  *Grouping and pushing (coordinator d):* `MatchNews` adds every Bulwark (team, lane, tier, standing: falls are
  announced), how many each team has lost per lane, and how many outer ones are down. Once two outer Bulwarks have
  fallen (either team's) and the team is ahead on Bulwarks, the brain names a push lane (the one where the enemy has
  lost the most; ties keep the current lane, then the lane nearest the centre line) and gives every healthy
  Claimant the Push duty. A bot whose profile `Groups` then stands behind its front Levy on that lane (0.35: above
  holding and clearing camps, below any fight), so its fights there are fought together. The crown and the
  Gaoler come first. **No tier groups today:** over 64 matches against Medium, Hard won 29 holding its lanes, 14
  grouping whenever the laning phase was over, 19 grouping only when ahead (17 with jungling too, 8 with the
  Gaoler too); its games got shorter (19 v 24 minutes). **[Guessing]** Why: five bots on one lane leave two lanes
  to the enemy's five, and nobody comes back to defend, so the base race is lost.
  *Finishing (playtest h):* the one push every tier makes. While the enemy has a lane open and the team has no fewer
  alive, `TeamBrain.Finishing` puts everything else aside and all healthy bots push that lane together. Before it, bots
  with a lane open went on holding their own. Over 60 mixed line-ups, from a lane open to the end (median): 147 s
  without guards or finishing, 720 s with the guards alone (mean match 40 min), 275 s with both (32.9 min).
  *Events (playtest i), what holds today:* the brain sends a party and the rest hold the lanes: four to the crown, four
  to the Gaoler (mean level 6), three to the King's Hound (level 4), the healthy ones nearest, those already on their way
  before others (30 m). It sets out with nobody missing that the enemy has and four healthy, and stays until two are missing
  or fewer than three are healthy (`CanSpare`). A person counts as one of the healthy and is never sent. Every tier goes
  (`BotProfile.TakesObjectives`, the one flag left of three; `LeavingObjectives()` is for measuring).
  **[Certain] Measured, Hard against Hard, both sides of the same line-ups:** with the monsters against without 21 of 40,
  with the crown too 13 of 24. So the old finding, that objectives lose games, was about whole teams leaving their lanes.
  A match has some 4.5 Hounds and 2.2 Gaolers, the crown is put on about twice, in all of 24 matches. Hard beat Medium
  15 of 24, Medium beat Easy 23 of 24.
  *Casting on oneself (playtest i):* what strikes around the caster is cast only on somebody it reaches
  (`BotSkills.SelfReach`). Bots had cast everything of the kind at 6 m, so Solar Wind (3 m), Stave (2.5 m), Toll (3.5 m) and
  Last Bell (5 m) mostly met nobody. **[Certain]** The same 200 matches before and after: Ysolt 38 % to 45 %. Still open: bots
  aim what lands late (Falling Star, Conjunction) at where a walking enemy is, not where it will be, so Ysolt is worth
  more in a person's hands than her 41 % says **[Likely]**.
  *A stance (`BotStance`, with the forty):* Rook's bots plant the ballista for a Claimant or a structure in its long reach, at half
  health or more and with no enemy Claimant within 6 m, and pack it up for one within 3.5 m, at 35 % health, or with nothing left to shoot
  at. Planted they cast only at what stands 2 m inside the reach, or the bolt throws it out. `BotSelf.Reach` is the attack range with
  everything in it, the same on the server and from a snapshot. **[Certain]** The same 200 matches: she won 58 % with it and 50 %
  without, 4.8 kills a match instead of 3.7. **[Likely]** that it helps: the wins alone could still be chance.
  *A bait (`BotSkills.Baits`):* Pell's bots lay the box while the trick is ready, then change places, so that it opens under whoever
  stands there now; with mana for one alone, or the box not ready, they change all the same.
  **Reading a balance run:** a Claimant's rate is against the others of its role, so a weak one lifts the rest: look at the
  pairs. **[Certain]** Its bare rate also holds the luck of whom it was seated with: of the same 118 matches Hedda won 61 %,
  and 56 % once everybody's strength is fitted together (a logistic model, all 50 at once, shrunk towards even). Tune by the
  second number, and not before some 250 matches of each. **[Certain]** Between bots stone decides: over 240 matches, how often
  a mid or a carry wins goes with its damage to structures (correlation 0.87 and 0.92). So a kit that reaches past a Bulwark's
  8 m, or clears a wave well or not at all, weighs more than its damage. And 200 matches are few: the left side won 86, 89 and 84 of 200 in three runs, 210 of 400 in the next; and in
  900 matches cut at 8 minutes it was 0.04 +- 0.10 kills ahead.
  **Finding of M4, about whole teams going:** the crown, the Gaoler, the jungle and grouping are all built,
  tested and measured, and none makes Hard win more: every one takes bots out of lanes they then lose. Whatever
  makes Hard stronger has to come from fighting (focus, kiting, dodging, wave and tower judgement), not from
  objectives, until bots can defend while they take them.
  **[Certain] Correction (found after coordinator d): the ladder was measuring Quill.** Grouping each line-up's
  four games showed every one won on both sides or lost on both (Hard without the plan against Medium: 16 line-ups
  2 of 2, 16 line-ups 0 of 2), and the team with Quill won 32 of 32. Medium against Medium: Quill 58 of 64, Vesper
  6. A bot change showed up only when it flipped one of those games, so every measurement above is mostly "who
  had Quill"; the losses (grouping, the Gaoler) are still losses, but the near-even results say little. Cause, by
  zeroing one part of his kit at a time (Medium mirror, Quill's wins of 64): no fire-glyph damage 42, no combo 54,
  no Blot 60, no ultimate 64. So the fire glyph's waveclear (six pulses of 20 over 3 s, every 5 s, at rank 1) and
  the fire and binding combo carried him, and Vesper (one damaging basic spell) had nothing to answer with. Fix:
  fire pulses 8–24 (was 20–60), combo 100–240 with a 1 s stun (was 150–350, 1.25 s), and Vesper's Snuff now burns
  5–13 a quarter second. Medium mirror after it: Quill 34, Vesper 30, every Claimant 26–38 of 64. Every ladder
  prints each Claimant's wins now, so a line-up that decides matches shows at once.

### 6.2 Difficulty tiers

| Tier | Behaviour | Purpose |
|---|---|---|
| Dummy | Holds a lane, fights what it sees, casts what is ready, shops, recalls when low | Smoke tests, tutorial |
| Easy | Last-hits poorly, slow reactions (planned 400 ms; built 800, see below), no combos | New players |
| Medium | Trades, retreats, basic combos, planned 250 ms reactions (built 500) | Co-op vs AI |
| Hard | Wave management, objective timers, focus fire, 150 ms reactions | Practice, balance data |

Reaction time is an **artificial delay on perception**, not on execution, so bots feel human.

**Tiers as built (M4, `Bots/BotProfile`, `PerceptionHistory`):** a `BotProfile` holds the reaction (ticks of
delay on the team's perception), the least time between casts, the health share it retreats at, and a focus 0..1
(how much a wounded target outranks a healthy one: 0 is no last-hitting). `PerceptionHistory` keeps a ring of
copied frames per team; `BotDriver` sizes it to the slowest bot and hands each bot the newest frame at least its
reaction old (its own Claimant it always sees live). 0 bytes a tick.

| Tier | Reaction | Between casts | Focus | Retreats at | Five a side |
|---|---|---|---|---|---|
| Easy | 36 ticks (1200 ms) | 6 s | 0 | 30% | loses 61 of 64 to Hard, 59 of 64 to Medium |
| Medium | 15 ticks (500 ms) | 2.5 s | 0.35 | 30% | beats Easy 59 of 64 |
| Hard | 5 ticks (167 ms) | none | 0.7 | 30% | **beats Medium 101 of 160**, Easy 61 of 64 |

**[Certain] The table is measured on matches that differ (M7, 2026-12-22).** Neither the rules nor the bots roll
dice, so until then a soak's second match of a line-up was its first one again, and a soak of 96 was 32 matches three
times over (a wide ladder's 64 do differ: each line-up twice, the brains on either side). A seed now says when each seat's bot thinks (`Soak.Phases`, the same
for both teams). An even match goes to Team 1 83 times of 160. Compare tiers over 160 matches: 32 cannot tell 15 from 20.

**[Certain] Tuned again (M7, 2026-12-22, `soak --bots A --vs B`, both sides, seeds not used for tuning except half of
Medium against Easy):** the first numbers (Easy 800 ms and 4 s, Hard retreating at 40%) were tuned while Levies
never let go of a Claimant (§13). That punished whoever fought most and hid how good Easy was: once fixed, Hard at
40% won 15 of 32 against Medium, and Easy won 13 of 32 against Hard. Hard at 30% won 23, at 20% 13; contesting the
crown (16), grouping (17) and jungling (14) are still losses. Making Easy ignore Levies and Bulwarks as a beginner
does was tried and dropped: 17 of 32 for Medium, no better than nothing. (Hard
beating Easy less often than Medium did went away when kills began to pay.)

**[Certain] How Hard got to 40% before that (2026-12-20, after the Quill fix in §6.1):** Hard as it was (30% retreat, going for
the crown) beat Medium 21 of 64; leaving the crown 35; retreating at 40% and going for the crown 34; both, 41.
So Hard follows the plan but acts on none of it: contesting the crown is its own profile flag
(`ContestsCrown`, then off for every tier; since playtest i a party goes and every tier is in it, §6.1). **[Likely]** Retreating earlier
pays because a bot that lives keeps its lane and its Bulwark, and Hard's quicker reactions and chained casts
let it leave before it is caught. Tried and dropped (no gain on the Quill-skewed ladder, not shipped): kiting
(a ranged step away between attacks never opens distance on a faster melee chaser), keeping spells for
Claimants, the crown only when ahead. **[Guessing]** 41 is one deterministic run: about two standard deviations
above even, not a margin; dodging is the next skill if Hard must pull further ahead. The twelve-match numbers
below are history.

**Aiming ahead (`BotSkills.Ahead`, `BotProfile.Leads`; Hard alone):** a spell on the ground or in a line goes where a
walking target will be when it arrives, after what the bot sees late, the wind-up and the flight or delay, at most 4 m
ahead. What it knows of the walk is what its team saw (`Sighting.Moved`), nothing across the dark or a dash.
**[Certain]** On the wider map Hard beat Medium in 46 of 64 matches with it, 32 of 64 without: the largest gap measured
between the two. A player gets out of it by turning.

**[Certain] The table's first numbers (400/250/150 ms) made no difference:** Hard beat that Easy 6 of 12. Taking
Easy's traits one at a time onto Hard, none mattered at that size (each won 6 to 8 of 12 against plain Hard), but at
the extremes they do: a 2 s reaction won 2 of 12, never casting 3 of 12. **[Likely]** The reason is that these
bots react to nothing (no dodging, kiting or interrupting), so seeing late costs little; human reaction times
will matter once they do. Until then Easy and Medium are as slow as they must be to lose. Twelve matches of a
chaotic game separate only big gaps (9 of 12 happens by chance about 7% of the time), so treat 6 to 8 of 12 as
equal. Retreating at 20% (bravery) neither helped nor hurt.

**Dummy as built (M3, `Bots/DummyBot`, `Bots/BotMatch`):** thinks 5×/s, staggered. It spends one skill point a
think (ultimate first, else the lowest basic; from M4 it reads only its team's perception), buys the next piece of its Claimant's build at the shop or while dead (`BotShopping`, below),
waits in the fountain until 95% health, and below 30% recalls (or walks home if an enemy Claimant is the
nearest threat). Otherwise it fights the best enemy it can see within 8 m (Claimants, then Levies, then
structures; never monsters) with the first ready ability that reaches, then auto-attacks. It never picks a
target an enemy Bulwark covers unless an allied Levy stands in that Bulwark's reach. With nothing to fight it
stands 2 m behind its lane's front Levy. Lanes go by role, the same for both teams. Known limits: its walking
is not tower-aware (it can graze a Bulwark's reach on the way back), it ignores the Crown, the Gaoler and camps,
and it never plants Rook's ballista. Seed 3 results: 1v1 ends at 17 min, 3v3 at 22, 5v5 at 28. A 5v5 with ten
bots runs at about 0.16 ms a tick in Release (9 s for 28 minutes).

### 6.3 What bots test

- **Soak:** 1,000 headless matches per night at max speed. Invariants: no exceptions, no NaN positions,
  no unit stuck > 10 s, every match ends in < 60 sim-minutes, gold and XP totals are conserved.
- **Balance:** win rate per character and per item across Hard-vs-Hard matches; flag anything outside 45 to 55%.
- **Network:** 10 bot clients play through LiteNetLib with 150 ms latency and 5% loss; the match must finish and
  final state hashes on server and replay must match.
- **Performance:** the Harness reports server ms/tick p50/p95/p99 for every soak run; fail CI on regressions > 10%.

**Harness as built (M4, `sim/HollowCrown.Harness`):** `dotnet run --project sim/HollowCrown.Harness -c Release --
soak [--matches N] [--size 1|3|5] [--seed N] [--bots dummy|easy|medium|hard] [--vs ...] [--minutes M] [--parallel P]
[--content DIR]`. Five a side walks the 16 role splits, each also swapped (32 matches play every line-up once and
every Claimant 16 times a side); match `i` uses seed `seed + i`, which
says when each seat's bot thinks, so two matches of one line-up differ. Each tick's wall time (bots thinking and the sim
step) is recorded; the summary gives p50/p95/p99/max over every tick of every match, team wins, and per match the
result, length, state hash and bytes allocated while it played. Checked every tick: no exception (caught per match
and reported, not a crash), every position and health finite, no living Claimant held 10 s on a move order without
getting 0.5 m (stunned, rooted, knocked up and casting do not count), and every match won within `--minutes`
(default 60). Exit 0 pass, 1 a broken invariant, 2 a bad command line. `tools/verify.sh` runs 20 Medium 5v5s
(`SOAK_MATCHES` to change, about a minute on four cores). **Not checked yet:** gold and experience conservation (the
sim keeps no ledger to check against) and the regression gate (no stored baseline yet). **[Certain] First numbers
(2026-12-20, one match at a time, 5v5 Medium, Release):** p50 0.047 ms, p95 0.60, p99 2.48, max 30 (the first tick,
JIT); 41 KiB allocated over a 37-minute match, the harness's own bookkeeping included, so the sim's
zero-allocation rule holds in play. **[Guessing]** The p99 spikes are path searches (a bot's new move order);
2.5 ms is 7.5% of the 33 ms tick, fine for one match per core, worth profiling before a server hosts many.

**Balance report as built (M4, `Harness/Balance`):** `... -- balance` plays the soak's matches (default 32: every
five-a-side line-up once, Hard against Hard) and reports win rates for the map side (Team 1's), each Claimant (its
team's wins over its matches) and each Regalia (Claimant-matches that ended with it, once per Claimant). Unfinished
matches do not count. A rate is **flagged** only when it is outside 45 to 55% *and* more than two standard
deviations from a coin flip (|won − played/2| > √played: with 32 matches, 22+ or 10−); outside the band but inside
that it is listed as noise. It is a report: flags never fail verify. **[Certain] First report (2026-12-20, 32
matches):** Team 1 won 10 of 32, **flagged**: on a mirrored map with every line-up played from both sides that is a
bias of the sim, not of a Claimant (open task in PROGRESS). Claimants: Grael and Wren 22 (flagged), Ilse 20, Kesh
and Vesper 18, Mordaunt and Quill 14, Rook 12, Brakka and Sorrel 10 (flagged); each role pair adds to 32, since a
Claimant always meets its pair's other half. Regalia said little then: every bot bought the dearest piece it
could afford. Since 2026-12-23 bots buy for their Claimant (Regalia and the shop, below). **[Likely]** What the table
says of a piece is still mostly who wins: a late finished piece is held by those ahead, a part by those behind.

**Map-side fairness (M4, fixed 2026-12-20).** **[Certain]** The 10-of-32 above was the sim, in seven places, each
found by a probe that played the same Claimant and bot on both sides and compared every unit with its mirror twin
tick by tick (now `MirrorMatchTests`):
1. The map was point-symmetric while seats go to lanes by role, so a seat's lane was not its opposite's mirror:
   the Hollow Court is now a reflection (`MapSymmetry.Reflection`; east walls, brush and camps redrawn).
2. Fountain spots were turned for Team 2 on both axes; they now follow the map's symmetry (`MirrorOffset`).
3. **Nav cells:** every integer map point (spawns, lane ends) sits on a cell boundary, and `Math.Floor` sends a
   point and its mirror into non-mirror cells; on a boundary the cell on the map centre's side is taken, and a
   sight line's end exactly on the centre line takes the cell facing the other end (the dais and both pits are on it).
4. **A\* ties** (heap, lazy check, nearest open point) went to the lower cell index; they now go to the lower key in
   the start's own frame (columns, and under a 180° turn rows, counted from the start's side), and the nearest open
   point is the nearest by distance, not by ring of cells.
5. **Chases and cast walks** judged the gap from where an earlier slot had already walked the target this tick;
   both now aim at where the target stood when movement began.
6. **Target ties** (Levies, Bulwarks) went to the lower pool slot, and the twins' slots differ (Levy waves alternate
   which team spawns first); they go to the lower `Unit.TeamSerial`, the how-manieth unit of its team.
7. **Bot think phases** were numbered across both teams, so every Team 2 bot thought a tick after its opposite; the
   phase is now the seat within the team.
Result: in the mirror (`balance --mirror`) Team 1 wins 16 of 32; in the ordinary report 17 of 32. A 1v1 mirror stays
mirrored to the centimetre through the first Levy clash (tick 2600 with Medium Vesper, 2700 with Dummy Grael).
**Still open, [Likely] harmless to the side:** two units landing killing blows on the same tick resolve in slot order
(the lower slot's victim never swings back), and kill credit between two hits on one tick goes the same way; Levy
waves alternate which team spawns first, so neither side owns the low slots. Fixing it means resolving a tick's hits
simultaneously. Exposed by the fix: with both teams arriving exactly together, contesting bots stood on the dais
for 40 s without a blow (the fight thinks little of an unhurt enemy), so a contester now attacks the nearest enemy
Claimant within 8 m of the crown.

---

## 7. Multiplayer services

| Need | MVP | Later |
|---|---|---|
| Identity | Steam auth tickets or Unity Authentication | Own account service |
| Lobby / parties | As built (M9): `HollowCrown.Server --lobby ROOMS`, many private matches in one program on one UDP port. A hello without a room opens one and hears its five-letter code; friends join by the code on any free seat, before the match or during it (in a bot's place). **[Certain]** measured with 12 matches and 24 players over loopback: a tenth of one core, 300 MB, no tick dropped. In the game a start page (`HomePage`, `HomeView`, `HomeRunner`): open, join by code, or back to the match the game was closed in; the server knows a returning player's seat by the token alone. **Started without a word** (`LaunchOptions.Alone`), the game brings its own server: `OwnServer` runs the same lobby on a thread of its own, bound to this computer alone, with its own copy of the content, begun with the first match and ended with the game. Practice and the tutorial are always played on it, matches too unless `server.txt` beside the game (`ServerFile`) names a server for friends. Unity compiles the server as the package `com.hollowcrown.server`; its programs stay out of it by `#if NET`. **[Certain]** measured over the first 60 s of a match on the owner's computer: no slower than with the server beside it (99 of 100 frames within 4.1 ms, 4.7 beside), 40 MB more managed memory, and collecting all of it at once takes 4.4 ms instead of 2.4 | Parties, invites, friends |
| Matchmaking | Private lobbies + "fill with bots" | Glicko-2 or TrueSkill-style MMR, role queue |
| Hosting | One VPS with one program in Docker for all matches (docs/HOSTING.md). As built (M9), all but the machine: `deploy/Dockerfile` and `compose.yaml`; limits for one address (`Crowd`, `NetAddress`: connections, open matches, wrong codes) and one connection (floods; `WholeOnly`: messages in pieces, which the library would keep room for); a gentle stop on SIGTERM that plays the matches out (`Lobby.Retire`); `--probe`, answered by the loop that plays the matches. This computer itself is never counted, so nothing changes for a server at home | Edgegap / AWS GameLift / Agones on Kubernetes **[Guessing]**: compare pricing when you get there |
| Persistence | Match history: as built (M9), each player's own matches as files on their computer (§3, Watching a match again), without a server or an account. Postgres only when something needs all players' matches together, a rank for one | Stats, progression |
| Telemetry | Match summary JSON uploaded per match | Dashboards for balance |
| Crash reporting | As built (M10): files on the player's own computer and on the server's, sent nowhere (§3, When something breaks) | Unity Cloud Diagnostics or Sentry, when there are more players than can be asked: an account, the players' consent and a privacy notice come with it **[Likely]** |

---

## 8. Content pipeline

- Characters: concept sheet → greybox capsule with correct radius → gameplay tuned on greybox → final model.
  **Gameplay is finished on greyboxes before art is spent.**
- Abilities authored in ScriptableObjects, exported to JSON by a menu command and by CI; JSON is the source the
  sim and server load. A schema version number in every file.
- The sim reads JSON with its own strict, dependency-free reader (`HollowCrown.Sim.Data`), so Unity and the
  server load content identically. Loading reports **every** problem at once, each with the content id and field
  (missing fields, misspelled properties, unknown effect types, rank arrays of the wrong length, duplicate ids),
  and a library that loaded is safe to use.
- **Maps** (`content/maps/*.json`) hold the boundary, walls, brush, lanes, spawns, structures, camps and objectives.
  Designers draw **walls**, never the navigation mesh: the mesh is generated from the walls at load, so it can
  never disagree with them. A map names its symmetry: `"Point"` (a 180° turn about the centre) or `"Reflection"`
  (across the vertical centre line, top stays top: the Hollow Court, so each lane meets its own mirror and a seat's
  lane is the same for both teams). The loader checks it with the teams swapped (every wall, brush patch, camp,
  objective, structure, spawn and lane) and rejects an unfair map before anyone plays it. The two teams'
  structures must also be **listed in matching order**, since they spawn in list order and target ties go to the
  earlier spawn (§6.3, map-side fairness).
- Localisation keys from day one (Unity Localization package).
- Audio: FMOD or Unity audio with mixer groups for ally, enemy, UI and ambience.

---

## 9. UX and polish checklist (release blockers)

- Tutorial vs a Dummy bot; practice tool with cooldown reset (done: §3, Tutorial and Practice).
- Settings: key rebinding, quick-cast per key, camera options, colour-blind palettes, UI scale, audio sliders,
  frame cap, V-sync.
- HUD: ability bar with cooldown sweep, health/mana, gold, item slots, minimap with pings, scoreboard, kill feed (done: §3).
- Death recap; end-of-match stats; reconnect button; graceful server-full and version-mismatch messages (done: §3, Messages).
- Accessibility: subtitles for voice, no information conveyed by colour alone.

---

## 10. Milestones

See [`PROGRESS.md`](PROGRESS.md) for the live checklist the loop works through. Summary:

| ID | Milestone | Needs Unity? |
|---|---|---|
| M0 | Decisions (name, scope, repo, Unity access) | No (needs **you**) |
| M1 | Sim core skeleton + determinism tests | No |
| M2 | Combat, stats, abilities, effects, economy | No |
| M3 | Map, minions, towers, core, win condition, full bot-vs-bot match headless | No |
| M4 | Utility-AI bots, soak harness, balance report | No |
| M5 | Network server + protocol + bot clients over simulated bad networks | No |
| M6 | Unity client: view layer, input, camera, HUD, prediction | **Yes** |
| M7 | Game-feel pass, VFX/SFX hooks, first human playtest | **Yes** + humans |
| M8 | Performance pass against §4 budgets | **Yes** |
| M9 | Online services: lobby, hosting, reconnect, replays | Partly |
| M10 | Polish, onboarding, settings, release candidate | **Yes** + humans |

M1 to M5 are fully automatable in a cloud loop. M6+ need Unity on an attached machine or GameCI.

---

## 11. Testing strategy

### 11.1 Pyramid

1. **Sim unit tests** (NUnit, `dotnet test`): stats, damage maths, each effect, each status, pathing cases.
2. **Property tests** (FsCheck): "damage is never negative", "health stays in [0, max]", "cooldowns never go below 0".
3. **Determinism test:** run the same seed + command stream twice → identical state hash at every tick.
4. **Golden replays:** recorded matches re-simulated on every commit; a changed hash means a gameplay change
   that must be intended (update the golden file in the same commit, with a reason).
   **As built (M4, `Sim/Replays`, `Harness/ReplayCommands`):** a replay (`.hcr`, gzip) holds a format version, the
   content fingerprint (`GameContent.Fingerprint`, 64-bit FNV-1a over every content file's path and text), seed,
   line-ups, a note, every command with the tick it was applied on, the state hash every 10 s and at the end.
   `ReplayRecorder.Step()` replaces `Match.Step()` while recording; `ReplayPlayer.Check` replays the commands on a
   fresh match **with no bots** and reports the first checkpoint that differs ("went another way by 12:40"), or
   "content changed since recording" first. Harness: `replay record --out FILE [match options]` (the options are
   kept in the note), `replay check FILE...` (verify.sh runs it on `replays/golden/*.hcr`; exit 1 on a difference),
   `replay rerecord FILE...` (records each again from its note; byte-identical when nothing changed, so an
   unintended rerecord shows no diff; that holds on one runtime: Linux with .NET 10 and Windows with .NET 11 record the
   same content but gzip packs it differently, so compare unpacked). **[Certain]** Golden set: a 1v1 Medium mirror of roles (Vesper v Quill, 23:36,
   13 KB) and a 5v5 Hard v Medium (22:13, 7,145 commands, 46 KB); checking both takes about 20 s. Every gameplay
   or content change now needs `replay rerecord replays/golden/*.hcr` in the same commit.
5. **Bot soak + invariants** (§6.3).
6. **Network chaos tests** (§3).
7. **Unity EditMode tests:** content export validates every ScriptableObject; no missing references.
   **As built (M6, `ContentTests`):** the content is JSON that the sim's own tests check, so Unity checks what it must show:
   every archetype has a look, every ability, Regalia and Claimant name fits its place on the HUD in letters the font
   has, and no asset under `Assets/HollowCrown` points at something that is gone.
8. **Unity PlayMode tests:** load the map, spawn views, run 60 s of a bot match in a scene, assert no errors.
   **As built (M6, `BotMatchTests`):** the greybox scene with a `ClientRunner`, on the real server in its own process,
   bots in the other nine seats; a test mouse and keyboard sell, buy, open the board, walk by the minimap, cast and
   attack-move for a minute. Every logged error or warning fails it. `tools/unity.sh test` runs it after EditMode.
9. **Performance tests** (as built, M8): `tools/play.sh --measure`, a staged team fight in the built game without a window;
   fails when a budget of §4 is broken. By hand, on a machine with a graphics card (docs/PERFORMANCE.md).
10. **Human playtests** (§11.6). Nothing replaces them.

### 11.2 Definition of done for any task

- Tests written first for sim work, and they pass.
- `tools/verify.sh` exits 0.
- No new allocations in hot paths (checked by test or profiler capture).
- `PROGRESS.md` updated with the evidence (test counts, timings).

### 11.5 CI

- `push`: build sim, `dotnet test`, 50-match bot soak, golden replays, lint.
- `nightly`: 1,000-match soak, balance report, network chaos, server perf trend.
- `unity` (GameCI, needs `UNITY_LICENSE` secret): EditMode + PlayMode + performance tests, Windows build.

### 11.6 Playtests (the only test for fun)

- **The owner alone first (2026-12-22: no other testers to be had):** one Claimant played by hand, bots in the other nine
  seats, for controls, camera and feel; then a second window in another seat, for joining, leaving and coming back.
  **[Certain]** one person steers one window at a time, so people against people stays untested until there is at
  least one other. Started with `play.cmd` (docs/PLAYTEST.md). First round when input buffering, clicks in their own frame and hit feedback are in; again before
  release.
- With others, when there are any: every two weeks; 3 to 6 people; record screen + voice; a short questionnaire (most fun moment,
  most frustrating moment, which character felt bad, did you understand why you died).
- Results go into `PROGRESS.md` as tasks. The loop does not mark M7 or M10 done without a logged playtest.

---

## 12. Automation: skill, loop, goal and hooks

Files in this repository:

| File | What it does |
|---|---|
| `.claude/skills/moba-dev/SKILL.md` | One disciplined iteration: read progress, pick one task, test-first, implement, verify, log, commit. |
| `.claude/hooks/moba-context.sh` (SessionStart) | Injects the current milestone, the next tasks and open blockers into every new or resumed session. |
| `.claude/hooks/moba-lint.sh` (PostToolUse on Edit/Write) | Flags Unity references in the sim, unstable randomness/time sources, and known per-frame performance traps in C# you just edited. |
| `.claude/hooks/moba-stop-gate.sh` (Stop) | If the repository has uncommitted changes and the gate is ON in `PROGRESS.md`, runs `tools/verify.sh` and refuses to stop while it fails (one retry per turn, so it cannot loop forever). |
| `tools/verify.sh` | Runs whatever exists: lint, `dotnet test`, bot soak, Unity tests (if `UNITY_PATH` is set). Reports SKIPPED steps clearly. |

### How to drive it

- **Self-paced loop:** `/loop /moba-dev`: one task per iteration, self-paced.
- **Fixed cadence:** `/loop 30m /moba-dev`.
- **Goal-driven (runs until a condition holds):**
  `/goal Every task under M1 in docs/PROGRESS.md is checked, tools/verify.sh exits 0 and the output shows the test count, or stop after 30 turns`
  ([Certain] `/goal` is a session-scoped Stop hook judged by a small model; it cannot run tools, so the skill
  always prints its evidence.)
- **One iteration by hand:** `/moba-dev`.

**[Certain]** The loop stops itself and writes a `Blocked:` line in `PROGRESS.md` when it needs a decision
from you, Unity access or a playtest. It never invents those.

---

## 13. Naming and identity

**Name: HOLLOW CROWN** (decided 2026-12-16, decision D1). **[Guessing]** One web search found no game by that
name, but it is a common English phrase (Shakespeare; the BBC series *The Hollow Crown*). Before spending money on
it, run a trademark search (EUIPO, USPTO, classes 9 and 41), a Steam search and a domain check. A common phrase
is easy to remember but harder to own and to find in search, so plan on a distinctive logo and a subtitle if needed.

**[Certain]** WIPO Global Brand Database, checked by the owner 2026-12-21: "hollow crown" UK00003444459, H C Music Holdings Ltd, registered 2020-02-21, class 41; "HOLLOW CROWN" US 97832927, an application pending since 2023-03-10, class 41. Class 41 can include providing online games. **[Likely]** the UK one is a music act's entertainment services; whether either covers games is in their goods and services lists. **[Certain]** read by the owner 2026-12-21, the US application 97832927's list is music only: live musical performances, composition for others, production of sound recordings, live visual and audio shows (musical, variety, news, comedy), recording and post-production in music; no games. Its status line is not read yet. **[Likely]** a weak conflict for a video game, though marks also reach related goods. Not a legal opinion: before money goes into the name (store page, logo, art), a trademark lawyer's check, or a more distinctive name while renaming is still a find-and-replace.

Words we avoid because they are strongly tied to existing MOBAs or games: *Legends, Rift, Summoner, Champion,
Nexus, Inhibitor, Baron, Runes, Ancient, Radiant/Dire, Heroes of…, Wardens, Hollow Knight*.

### Setting

The Hollow King ruled for three hundred years and was found dead on his throne with his crown cracked and empty.
Every noble house, guild, cult and outlaw with a drop of a claim to the throne raised an army. The war is fought
in **the Hollow Court**: the ruined palace grounds where the crown waits for whoever is strong enough to wear it.
Every playable character is a **Claimant** with a personal reason to want the throne, which gives each one a
built-in story, rivalries and voice lines for free.

Tone: **dark court fantasy with a gothic edge**: candlelit ruins, banners, masks, executioners and jesters.
Grim, but with wit; readable bright team colours on top of a muted world.

### Glossary (replaces genre terms)

| Genre term | Hollow Crown term |
|---|---|
| Hero / champion | **Claimant** |
| Base core | **Throne** (destroy the enemy Throne to win) |
| Tower | **Bulwark** |
| Lane minions | **Levies** (conscript soldiers each house raises) |
| Jungle | **The Hollows** |
| Jungle camps | **Wolfwardens** (wolf pack), **Stone Golems**, **Ravens**, **Boar Pens**, **Hollow Harts** (content/monsters/camps.json) |
| Items | **Regalia** |
| The way out of a base | **The servants' passage**: a stair at home, a grate on the lane |
| Map | **The Hollow Court** (three roads: **King's Road** in the middle, **the Moat** and **the Orchard** on the sides) |
| Big objective | **The Hollow Crown** (see below) |
| Siege objective | **The Gaoler**: a giant jailer in the dungeons; three kinds of him, each with a gift of 3 minutes; the third gives all at once |
| Lasting objective | **The King's Hound**: the dead king's dog, still waiting; five kinds of it; whoever puts it down has its **loyalty** for the rest of the match, and five make a pack |

### Levy rules (sim: `Ai/LevySystem`)

A Levy walks its lane toward the enemy base. Every 8 ticks (and at once when its target is gone) it looks for
enemies within 7 m and picks, in order: **(1)** an enemy Claimant who hurt an allied Claimant near it in the last
2 s (call for help), **(2)** the nearest enemy Levy or other expendable unit, **(3)** the nearest enemy Claimant,
**(4)** the nearest enemy structure. Ties: nearer body, then the earlier spawn of its team (`Unit.TeamSerial`, never the pool slot: §6.3). It keeps its target until the target dies
or is more than 10 m away, with two exceptions: a call for help takes over at once, and a Claimant is let go for any
Levy in reach once the call is over. Levies keep to their lane: nobody more than 7 m from its middle is attacked or
followed (the owner's second playtest), but in the enemy's base, within 14 m of the lane's end, a Levy without a target
makes for the nearest structure there that can be hurt, wherever it stands, and fights whoever is in that base: before,
a wave whose own guard was down stood idle before a Throne the other guard still protected (the owner's list of
2026-12-24). **[Certain]** Without the second, one trade turned a whole wave on a Claimant
all the way home (they walk as fast as he does): Levies struck 54% of the killing blows between Medium bots, 24%
after. A structure is kept: Levies that turn from a Bulwark to an arriving wave made matches 6 minutes longer and
changed nothing else. Neutral monsters are never targeted. After a
chase it walks on along the lane and never turns back for a waypoint it is already past. **[Guessing]** These
numbers are first guesses for playtests; the order (defend Claimants, fight Levies, then heroes, then towers) is
what makes "don't hit a Claimant inside their Levies" a lesson players learn.

**Denying (sim: `Economy/Denying`; the owner's list of 2026-12-24).** A Claimant may strike a Levy of its own side that
is down to half its health. If it falls to its own side the enemy gets no gold for it, whoever struck the blow a quarter of
it (the owner, 2026-12-29: "a minor money when killing your own lane creatures"; `EconomySystem.GoldFor`, by which the player
is told as well), and the enemy's Claimants near by share half the experience. A right click denies only a Levy that the next blow kills (its bar has the same white rim as an
enemy's), so whoever flees through the own wave never stops to strike it; an aimed attack (A, then a click) takes any
that may be denied. Hard bots deny what one blow finishes, when an enemy Claimant is near enough to learn from it, and
never in reach of an enemy Bulwark, whose blows that Levy may be taking for them. **[Guessing]** Half and half are first
guesses for the playtest.

**Fewer and lighter (the owner's fourth playtest, 2026-12-28: "too strong, especially mages; reduce the numbers and their
health; easier to last hit").** A wave is two footmen and two bowmen, with a mangonel in every third; it was three and three.
A footman begins with 340 health, not 450, a bowman with 200, not 290, a mangonel with 700, not 900, and a wave hits a
Claimant with 36 damage a second where it was 89. A wave is worth the same gold and experience as before, shared by fewer. Between the
blow that would kill it and its death by others a footman now leaves 1.7 s (the middle of 486), it was 1.0, and a bowman
4.2 s, it was 2.2. **[Certain]** the counts, over 48 matches between bots. Lighter waves took too long over the Bulwarks (33
minutes a match for 27.7), so each strikes structures harder; with 2.4× for footmen and bowmen a Bulwark fell to a wave nobody led before
8:00, so the mangonel does most of it: 29.3 minutes.

**Three and three again, and more gold (the owner's notes of 2026-12-29).** "3 knights and 3 bowmen as the normal, with the
sling every 3rd round"; "17 kills and not full build after 25 minutes, which I should be"; "more gold because then the items
matter more". A wave is three footmen and three bowmen, a mangonel in every third. What made them easy to last hit stays as
far as three and three allow: each strikes softer (5.5 and 8, not 8 and 12), and between the blow that would kill it and its
death by others a footman leaves 1.6 s, a bowman 3.2 (1.7 and 4.2 with two and two, 1.0 and 2.2 when they were called too
strong). A wave teaches as much as before, shared by more. Gold: a footman 35 (30), a bowman 26 (22), a mangonel 75 (60), so an ordinary wave 183 where it was 104;
camps pay half as much again and have 15 % more health; 3 a second for nothing (2); a kill 325 and its assists 175. Bulwarks have
15 % more health, or matches had ended after 25 minutes. **[Certain]** 96 matches between Hard bots on the same seeds, before
and after: whoever had 13 kills or more had earned 12,300 at 25 minutes and 16,700 now; boots and five finished pieces cost
about 13,200, and none of them was full before, half of them now (a bot shops only when it is home); a Carry 8,550 and 12,400;
a match 28.5 and 26.3 minutes; the side ahead at 15 minutes won 76 % and 75.

### Bulwark and Throne rules (sim: `Ai/BulwarkSystem`, `Structures/StructureRulesSystem`)

A Bulwark shoots enemies within 8 m (body to body), a Levy before a Claimant, and keeps its target while it stays
in range. An enemy Claimant who hurts an allied Claimant inside its range takes over at once. Structures and
neutrals are never targeted; damage grows 4 per minute. Against a Claimant it is ×1.25 at once and ×0.35 more for every
second without a pause, up to ×3.25 (the owner's second and third playtests); whoever leaves its reach starts over. Bulwarks fall in order, outermost first (an inner one is
invulnerable while an outer one stands on its lane). Two more, the guards, stand before each Throne on no lane (tier
4: 2200 health, 150 damage, 100 gold; the map loader wants them within 12 m of it). They and the knight (below) are invulnerable until one of
their team's lanes has lost every Bulwark, and the Throne is until then and while a guard or the knight stands. Brains never pick invulnerable targets. Structures shut their footprint in the walking
grid until they fall. Footmen and Bowmen deal 0.85× damage to structures, the Mangonel 4×, so siege
waves are what take Bulwarks. Acceptance (tested): with no Claimants, Levy-only lanes stay contained for 15
minutes (no structure falls before 8:00, both Thrones stand, each team keeps ≥ 6 of 10 structures, Levy counts
never differ by more than 70; with the keep they came to 57).

**The keep and the Empty Harness (the owner's notes of 2026-12-29: "the crown should be more protected with walls and more
space from the last lane bulwarks. Make a knight who protects the crown which shall be killed first. Make the knight spawn
again after a great amount of time"; sim: `Structures/KnightSystem`, content `guard.empty_harness`).** Two walls run beside
each Throne from its guards, who are the gateposts now, back past the fountain, where only its own side has a use for the
gap. All three roads end in the yard before the gate, and the last Bulwark of the king's road stands 27 m from the Throne
(20 before), the middle one 47 (43). In the gate stands the Empty Harness, a suit of armour with a candle in it: 4,200
health and 90 more a minute, 150 damage and 5 more, armor and resist 50, 200 gold. It strikes at whoever comes within 8 m
of its post, first at one who struck it or hurt a Claimant of its team there, then at Levies, then at Claimants; lets go
of whoever is further than 10 m from it, walks back, and mends 5 % of its health a second once nobody has struck it for 6 s.
It gets up again 5 minutes after it fell, and the Throne is safe again while it stands. Both teams are told when it falls and when it is back.

### Jungle rules (sim: `Jungle/CampSystem`, `Ai/MonsterSystem`)

Fourteen neutral camps (five kinds, mirrored west/east with their layouts turned 180° on the east) first spawn at 1:30
and respawn 2 to 2.5 minutes after the last member dies; monsters grow per minute. A camp is peaceful until hurt;
then every member attacks whoever hurt the camp most recently and sticks to that target while it is valid. Past
8 m from home a monster walks home taking no damage, heals fully and forgets the fight. When its target gets more than
12 m from home, or has led it 8 m from there, it turns on whoever else hurt the camp in the last 2 s from within that
distance (each monster remembers its last eight attackers), and only with nobody there does it walk home (one attacker
walking off must not reset a great monster for the four still fighting it).
Levies and Bulwarks never attack monsters; Claimants earn the gold and experience.
**A hart beside each long road** (the owner's notes of 2026-12-29: "a jungle camp or two more and maybe close to the lane"):
one by the Moat and one by the Orchard on each side, in a pocket off the road between the outer Bulwark and the middle, out
of the Bulwark's reach. A Hollow Hart is alone (820 health, 72 gold), back after 2 minutes, and gives whoever strikes it
down 18 % of their max health and 25 % of their mana back at once (`mends`, `fills`): something for the two on the road
to fight over, and a reason to stay a little longer.
**Jungle viability target (M4, tested in `JungleBotTests`):** from level 3 either jungler (Mordaunt, Kesh) clears
any of its camps alone in under 35 s and stays above 40% health; at level 1 it clears the ravens. The first camp
numbers failed it (at level 1 only the ravens fell, in 57 to 96 s; golems needed level 5, and Kesh could not take
them even then), so camp monsters were cut to ×0.75 health and ×0.6 damage (growth the same). Gold and
experience are unchanged. **[Guessing]** that the genre's norm is a level-1 jungler clearing its first camp; to
be checked in playtests.

### The hunter (sim: `Items/Hunting`, content `hunts` and kind `Hunt` in `content/regalia/regalia.json`)

Asked for by the owner after the third playtest: the camps need a purpose, and a role that lives by them. Every Claimant
begins the match with the role it is made for and may take any of the five at the shop (`Command.Serve`, protocol 21; five
buttons in the shop's middle window). Two of a team may share one. The role itself does nothing but open the hunt's shelf:
Regalia sold to the hunter alone, one piece at a time. Whoever holds one keeps the role until it is sold.

| Piece | Price | Against monsters | Else |
|---|---|---|---|
| Skinning Knife | 450 | 25 % more damage, 10 % of it back as health | goes into each of the three |
| Boar Spear, Moor Lantern, Wolf Mantle | 2300 | 35 % more damage, 12 % of it back | for blows, for power, for hide; grows with every camp the holder clears or helps to clear, 20 at most |

A monster is worth half as much gold and experience again to whoever holds one, the great ones too. A camp counts once, when
the last of it falls, for every holder of the team near by. **[Guessing]** All numbers but what the bots measured.

*Bots:* every tier's hunter hunts now, buys the knife first and its finished piece next. Over 16 line-ups of 25 minutes Hard
hunters cleared 24.0 camps a match (12.9 before), were level 6.3 at ten minutes (3.4) and none fell to a monster. Over 64
matches a team whose hunter hunts won 35 against the same bots leaving the camps; Hard against Medium 42, was 36. A team
without a middle seats its hunter there. **[Certain]** The counts.

*Helping a road* (`UtilityBotHunting`): a hunter in its camps left the roads quieter. Over 16 Medium matches 5.0 fell in
twelve minutes, 2.0 of them in the first six; before there was a hunter it was 8.2 and 4.4. So it comes out: to an enemy
Claimant in sight with an ally beside it, up to 60 m away, the rather the nearer and the more wounded it is, the farther
from its own Bulwark and the better the odds; round behind it, on its way home (coming straight at it, two of them beat it
down to a fifth of its health and it walked off before them). The team's orders come first, it weighs little more than a
camp it has begun, and it rests 40 s between visits. **[Certain]** Eager and restless it lost: level 4.3 at eight minutes
against 5.3, 26 of 64 matches won against the same bots keeping to their camps. As it is it won 32 of 64
at Medium and 27 at Hard, and 6.2 fall in twelve minutes, 2.9 in six (32 matches). **[Guessing]** At Hard it may still cost a
little; Hard beats Medium 41 of 64 with it, 42 without.

### The two pits (sim: `Jungle/PitRules`, `Jungle/Boons`, `CampSystem`; content in `content/monsters/camps.json`)

The King's Hound wakes in the pit on the Orchard's side at 5:00 and is back 2.5 minutes after it falls; the Gaoler walks in
the one on the Moat's side at 10:00 and is back 3.5 minutes after he dies. Both pits stand as far from either Throne. Each
comes in kinds, and each kind gives something else. Which comes next is drawn from the match's own stream when the last one
falls (the first at the start), and everybody is told at once: the strip under the clock names it. Of the kinds seen least
one is drawn, never the same twice running, so no kind is a rarity.

| The Hound of | gives the team for the rest of the match |
|---|---|
| Ember | 5 % attack damage and ability power |
| Barrow | 5 % max health |
| Thorn | 6 armor and 6 resist |
| Gale | 6 % attack speed and 5 ability haste |
| Moor | 1.8 health and 1.4 mana a second |

| The Gaoler of | gives the team for 3 minutes |
|---|---|
| Rams | Levies that do twice the damage to Bulwarks |
| Lashes | 12 % attack damage and ability power |
| Keys | 0.4 m/s of speed and 15 ability haste |

**Many.** Five Hounds make a pack: 8 % attack damage, ability power and max health and 0.2 m/s more on top, for good. The
third Gaoler, and any after him, gives what all three give, at once. **Old ones.** From 25:00 the Hound comes as an old one,
from 30:00 the Gaoler: more health (×1.6, ×1.4) and harder blows (×1.3, ×1.25). An old Hound counts for two, in what it gives
and for the pack; an old Gaoler's gift lasts 4.5 minutes.

Whose hand fells it (Claimant, Levy or Bulwark) decides the team; no hand, no gift. Every Claimant of the team has it, dead or
alive, and what health is gained is full. Gifts of a kind add up and do not multiply; seven Hounds of a kind count at most. A second
Gaoler of a kind starts his minutes again, never shortens them. All of it is in the state hash and the public news (protocol
22). **[Certain] Measured** over 32 matches of Hard bots: with 4 and 5 minutes between them a team had its pack in 4 matches
and three Gaolers in 5; with 2.5 and 3.5 minutes in 14 and in 14, the pack at 23 minutes, and won 10 and 9 of those. The team
of the first Hound wins 24 of 32, which says as much about who can take it as about what it gives.

### Regalia and the shop (sim: `Items/`, content in `content/regalia/regalia.json`)

Six slots per Claimant. A Claimant shops within 9 m of its team's spawn point, or anywhere while dead. A piece
lists the pieces it `buildsFrom` (only pieces above it in the file, so build paths cannot loop); buying it uses up
one owned copy of each listed component and counts their prices toward the full price; for a component not held, the
parts of that component count (a Regicide from two Iron Bands and two Quick Gauntlets, with no Kingsbane between). It
needs a free slot only after they are gone. Selling pays back 70% of the full price. Stats are
modifiers under one source per slot, so selling removes exactly that piece. A Claimant who loses max health by
selling has health clamped to the new maximum. **[Guessing]** All prices and stats are starting points.

**67 pieces of eight kinds, and the two devices (below)** (32 of six at first, schema 2, 2026-12-23, after the owner ended a match with six Ashen
Scepters and 3,508 gold): `draught` (below), `part` (ten, cheap, held as often as one likes), `blade`, `candle`, `guard`, `aid`, `boots`, `hunt` (for the hunter alone). Of a finished piece one
holds one, and one pair of boots, whichever (`RegaliaDefinition.Excludes`; the shop says so). A test weighs every
finished piece by what its stats cost as parts: from 1.04 to 1.5 times its price, growth counted in full.

**Pieces that grow** (`Items/RegaliaGrowth`, called by the economy system, which knows who felled whom): `grows` says
with what, how often at most and by how much. `blows`: a Levy or monster its owner strikes down (Notched Axe, Hollow
Heart, 60 times); `falls`: a kill or an assist (Black Ledger, 10 times); `minutes`: each whole minute held, dead or
alive (Lasting Taper, Pilgrim's Almanac and Weathered Stone, 10 times; King's Portion, 14); `duels`: a Claimant of the other side harmed, or harmed by one, at most once in
8 s (Patchwork Hide, 40 times). Hangman's Tally grows with falls, 12 times. The count is kept in the slot, is part of the state hash and goes over the wire
(protocol 15, a byte only for a piece that has grown); what it gains is full, as at a level-up; it is lost when sold.

**Six slots full** (`Items/Deal`, the one place that says what buying would come to: the server buys by it, the shop
shows it, bots reckon with it): one click hands in the cheapest piece held at its selling price, if it costs less than
the new one and is no pair of boots; one that grows only when there is no other. Other boots that cost no less take the
place of those worn. A swap never pays out. The shop writes "swap" at the price and rims the piece that would go.

**Searching** (2026-12-30, the owner: "make search bars"): one bar (`SearchBar`, `SearchLine`) on the choosing page, where it
hears whatever is typed, and in the shop, where the keys are spells and so it hears only after a click on it
(`ControlsDriver.Hush`). A piece is found by its name, its uses, what it gives and does, and by other games' words for that
(`ShopSearch`). The saved matches have none yet: they are few.

**Undoing** (`Items/Trades`, protocol 30): the last eight trades of a visit to the shop can be undone, the newest first, by the button
above the slots, which names what it takes back. Before each trade the slots are noted as they stand, so a piece comes back as
grown as it was, a swap gives both pieces back, and several parts bought with one press go back with one. Nothing may be won by it: it is all
forgotten with a cast, a blow given or taken, a draught or a device bought, another role taken, or a step out of the shop. The notes
are part of the state hash; the owner's client is told only which piece the last was about and whether it was a sale.

**Draughts** (`Items/Draughts`; three, 500 gold, from level 9): drunk where they are bought, no slot, at work for three
minutes, through a fall too; one at a time, the next in the last minute. Part of the state hash; its owner's client is
told which and how long yet (protocol 16).

**Piercing** (`StatId.ArmorPierce`, `ResistPierce`): percent of a target's armor or resist that does not count against
the source's hits, at most 60 (Gate Breaker and Silver Snuffer, 30 each). It never makes armor below nought worse.

**Life steal** (`StatId.AttackSteal`, `AbilitySteal`; asked for by the owner on 2026-12-30): so many percent of the health an attack, or an ability,
takes comes back to whoever dealt it. It is health lost that counts, not what a shield took or what was more than there was to take; nothing
comes from a structure, and a likeness steals nothing. It adds to what Lenore takes by herself. Butcher's Cleaver 12 % of attacks, Crimson
Chalice 12 % of abilities, Bloodletter's Basin 10 % of both, and the Leech Jar (900 gold, 5 % of attacks and abilities) they are made of.

**Against healing** (`Items/Festering`, `Units/FesterState`; the same wish): whoever its owner harms, by attack or ability, heals 40 % less for 3 s, from
whatever it is: spells, life steal, regeneration, rest and rally (`festers`: Rusty Nail, 800 gold; Rusted Saw, Wormwood Censer, Salt and
Vinegar). With `festersBack` so does whoever strikes its owner with an attack (Thorn Collar, 800; Briar Mail). Only Claimants; of two the
worse counts; all the bodies of one share it; it ends with a fall. A mark over the head tells both sides (protocol 40).

**Much health** (asked for by the owner on 2026-12-30: "items and counter items for this, like max health +2000"). Not all at once: a Claimant starts
with some 550 to 700, so 2,000 from one purchase would end every fight before it began. The King's Portion (2,900 gold) gives 500 and 12 % of all one has, and 50 more
each minute, 14 times: some 1,700 for a Tank with a full game behind it. The Quarryman's Yoke (`brawn`, `Items/Brawn`; 2,600) gives 500, and 1.5 % of its
owner's max health as attack damage and 3 % as ability power, wherever the health comes from: weighed anew each tick.

**Against much health** (`bites`, `Items/Biting`; the same wish): a blow takes a share of its target's max health besides, as part of the blow: of its kind,
less by armor or resist, and stolen from as the rest. Flensing Knife: 3 % with every attack; Rendering Cauldron: 4 % with an ability, once in 3 s, of
all that is struck in that tick; Steelyard, for one who takes the blows: 6 % with an attack, once in 4 s. Of a monster at most 30 a blow, or the Hound
would be nothing to them; nothing more of a Levy, a Bulwark or the Throne; a likeness bites nobody.

**What a piece is for** (`Items/RegaliaUse`): fifteen uses, read from what the piece gives, so there is no second list to keep; most have
two to four. The shop shows them as a row of buttons over the shelves: a click leaves only the pieces with that use bright, another brings all back.

**Pieces that heal** (`Items/Healing`, called by the economy system; the owner's note of 2026-12-29). `rests`: once nobody has
struck its owner for 6 s, a share of max health comes back each second (Traveller's Cloak, 900 gold, 2 %; Banked Hearth, 2,500,
5 %). `rallies`: below 30 % health a share of max health comes back over 4 s, then not again for 75 s, whichever such piece one
holds (Surgeon's Needle and Guttering Candle 25 %, Last Ember 30 %). Of two that rest, or two that rally, the better one works. Of a
Claimant with several bodies any that has a health of its own may be the one nearly down, and all are healed. One felled at a
single blow is not saved. Whoever fights it sees a mark over it and hears an ember blown on; its owner sees on the piece how many
seconds until it may again (protocol 39). A test weighs `rests` at 10,000 gold and `rallies` at 3,200 for the whole of max health.
**[Guessing]** the numbers: bots buy the two that rally only when they keep falling, so a table of who won says little of their worth.

**Builds and advice:** `builds` names six pieces and a draught in order for each first strength a Claimant can have.
`Items/BuildAdvisor` bends that to the match, by what the scoreboard tells (`Items/Muster`), with the pieces the content
names under `answers`: guard and boots against what the enemies deal most (each weighed by its abilities, its kills and
what it bought); for one that has fallen four times and more often than it had a hand in a kill the piece that rallies, third, in the place of the last of its own (`savesBlade`, `savesCandle`), or, if its build has two pieces of guard, those sooner; and,
from 60 armor or resist on average, a piercing piece for the last of its own, at the first place where a plain reckoning
(`Items/Reckoning`) says it does more than what stands there. Against enemies who heal, or hold what heals (1 from there on counts as one who lives by it), the third piece is one against it, unless a mate has one; against enemies who have bought 600 health each on average (what grows counted half grown) whoever lives by its blows gets the one that takes a share of it, third.
It keeps to what is begun, so it does not turn as it is followed; and whoever buys something else is advised on that way (`BuildAdvisor.Held`): what they hold
takes the place of the last piece they do not. The same advice for the player's shop (`Client/OwnAdvice`, the reasons in `AdviceText`) and for bots
(`Bots/BotShopping`: the next whole if the purse reaches, else its dearest part that it does, else they save). Of an
enemy's Regalia a team knows what it last saw (`MatchScore.Shown`), player and bots alike.

**Other ways** (`Items/ChoiceAdvisor`, the player's shop alone; the owner, 2026-12-30: "you do not need to tell the whole build, just advice, which can be in different
builds; look at the enemies and tell which one is best"): beside the best piece stand two that go another way. There are eight ways: hit harder, take
less, against healing, against big health, life steal, stronger later, through their armor, stay alive. Each has a need, 0 to about 1, read from the match: how much of what they deal is of one kind, how
much they heal, how tough they are, how early it is, how often one has fallen, whether one of them makes healing less. The two most needed that the best
does not go are told, each with the first piece for this buyer (`ways` in the content) and one sentence why. **[Guessing]** the weights.

**What the advice is worth, measured:** Hard bots that follow it against Hard bots that buy the fixed list: 75 matches to
77. Without the rule about falling 71 to 89, so the rule stays. **[Certain]** The count; **[Likely]** it makes nobody
stronger by more than a few points: the lists were good already and it changes one or two pieces of seven, late. A first
version (piercing always second) had 67 to 68. Its worth to a player is that nothing has to be read.

**The shop** (`ShopView`, left) has what one holds on top and under it a shelf for each kind. One thing is bright: the piece to buy next (and the part of it to buy now),
on a light ground with dark letters, the same as the card "BUY NEXT" (`NextCard`) in the advice. What one holds is quiet, with a tick; the other ways say "or". (Until 2026-12-30 "yours" and "next" were
two warm grounds, and the owner could not tell them apart.) How far one is with the next piece
(`Client/NextPiece`: paid in parts, in the purse, still wanting) is a bar in the advice, and stands on the panel at the foot beside the
six slots, so that one knows without opening the shop when it is time to go home. `AdviceView` (right) says what is best now, why, and buys the
next step in one click; under it the two other ways, the words about the piece under the pointer, and its buying
tree (`Client/RegaliaTree`): every part down to the cheapest, what is held, what is left to pay; a click on a part buys it.

### Devices: what is set down (sim: `Devices/`, content in `content/devices/devices.json`)

Asked for by the owner after the first playtest: a ward and a trap, cheap, in a slot of their own. Two so far, both
sold at the fountain on the draughts' shelf, carried apart from Regalia, at most two of each, set down within 4 m (keys
D and F). Three of each a Claimant may stand; the oldest goes for a fourth. **[Guessing]** All numbers.

- **Watch Candle** (60 gold): sees 7.5 m for its side for 150 s and shows it the traps in its light. Enemies see it
  as they see anything, so a bush is the place for it. Three blows put it out.
- **Rusty Shackle** (80 gold): armed after half a second; the first enemy Claimant within 0.8 m takes 50 physical
  damage, cannot walk for a second and is seen for three. Enemies see it only from 3.5 m or in a light of theirs. It
  stands for 120 s; two blows break it.

*How it is made:* a device is a unit of its own role (`UnitRole.Device`), so vision, the wire, the fog and the click on
it are those of any unit. Only auto-attacks touch it, one blow each however hard, by who means to (no attack-move, no
Bulwark, no Levy); breaking one pays 15 gold. What sets one down is an ability in one of the two spare slots whose
*rank is how many are carried* (`AbilityDefinition.IsCarried`): aiming, casting, cooldown, prediction, HUD and wire
needed nothing new, and buying one is learning a rank. `DeviceSystem` (phase Areas) ends their time and springs traps;
what a trap does is its owner's doing, alive or fallen. Protocol 17.

*Bots* (`Bots/BotDevices`) buy them with what is left once nothing they are saving for can be had, set one of each down
in every bush they come by that has none of theirs, and drop a trap at their feet when chased. In ten minutes of a
Medium 5v5 a team sets down about twenty candles and twenty-five traps; three traps of four are gone before their time. 200 Hard
matches with them: sides 105 to 95, Vesper from 47% to 51%, nobody else moved by more than luck does (seed 5151, before
and after). Flagged and left for the new map: Tobias 61, Brakka 39. **[Certain]** The counts.

**Balance with bots that buy for their Claimant** (200 Hard matches a run, each run another seed): win rates of
Claimants ran from 28% to 72% at first, since those who scale with ability power had never had any. After five rounds
of tuning, 40% to 61% and 101 matches to 99 between the sides (seed 31337). Still out: Tobias 61, Linnet 59, Kesh and
Brakka 40. **[Certain]** A run of 200 puts a Claimant some 4 points off by luck alone; finer tuning waits for the new map.

### Spells of one's choice (sim: `Spells/SpellCatalogue`, content in `content/spells/spells.json`)

Asked for by the owner after the third playtest: a portal, burn, heal, slow, stun, a small wall, speed, a heavy blow at
monsters and some more, two at a time, chosen in the shop, with long cooldowns that no choosing wins back. They are free,
cost no resource, take no skill point and no haste; what has ranks gets them at levels 1, 6, 11 and 16. Keys 1 and 2.
**[Guessing]** All numbers.

| Spell | What it does | Again after |
|---|---|---|
| Servant's Door | 3 s standing still, then beside the own Bulwark nearest to the spot aimed at, anywhere on the map; seen at both ends (Those who are about to be elsewhere, below) | 240 s |
| Candle Step | at once 4.5 m away, through walls and bodies, rooted or not | 240 s |
| King's Brand | an enemy Claimant burns: 80, 180, 280 or 400 true damage in 4 s | 180 s |
| Mending Prayer | heals 90 to 310, oneself and allies within 6 m | 210 s |
| Funeral Bells | slows by 40 % for 2.5 s, 2.5 m round | 180 s |
| Gaoler's Grip | stuns one enemy Claimant for 0.8 to 1.1 s | 210 s |
| Fallen Stones | a wall 3 m long for 3 s | 150 s |
| Rider's Haste | 30 % faster for 6 s | 180 s |
| Second Skin | a shield of 110 to 390 for 2.5 s | 180 s |
| Headsman's Due | 350 to 950 true damage to a monster or a Levy, never to a Claimant | 75 s |

*How it is made:* two more ability slots (6 and 7), so aiming, casting, prediction, HUD and wire are an ability's.
`Command.Choose` carries spell and place in one number and is good where the shop is. A new spell waits out what the old
one in its place had left; one that changes places takes its own time along, so the sum of what is left never shrinks,
whatever is chosen. A cast asked for with the spell put away goes with it. Protocol 20: a Claimant's own team is told
which two it has. A left click on the minimap casts an aimed spell that reaches across the map.

*Bots* (`Bots/BotSpells`) take the two advised for their role and keep each for its moment: step, haste or stones when
an enemy is near and they have 30 % health left; shield and prayer at 45 %; brand, grip and bells on an enemy at half his
health; the blow when it fells the monster; the door back to a lane 50 m off once healed. Hard bots with spells against
Hard bots without: 32 of 64, so they gain bots nothing yet; Hard against Medium, both with them: 36 of 64, was 46
before the spells and before denying and the Levies' new targets. As many fights and falls as without (24 line-ups, 20
minutes each: 14.6 falls to 14.8). **[Certain]** The counts; **[Guessing]** that it is the steps out of danger that save
the worse side more often.

**Gold income and recall** (`Economy/IncomeSystem`, `Economy/RecallSystem`, `content/economy/economy.json`):
Claimants in the match on tick 1 get 500 starting gold, then 2 gold every whole second from 1:30, alive or dead.
`Recall` channels 8 s standing still, then puts the Claimant on its respawn point. It breaks like the crown channel:
any enemy or monster damage (including on the tick it starts), stun, silence, knock-up, displacement or another
order. Pressing Recall again does not restart it. **Fountain** (`Economy/FountainSystem`): a Claimant whose centre
is inside its own team's spawn circle regains 20% of its max health and resource a second; enemies, Levies and
anyone just outside get nothing. An enemy (Claimant, Levy or beast) inside it loses 30 % of its max health a second, half of that twice a second,
whatever its armor (`fountainBurnPerSecond`; the owner's notes of 2026-12-29: "buying and healing zone: the enemies take damage"). Low flames at its rim say so, and bots do not follow anybody in.
Bodies that share one health burn once.

**Mana** (the owner's notes of 2026-12-29: "more mana or mana regen or both, some of these should not use mana"). It comes
back 1.6 times as fast as it did, and with each level 1.75 times as much more. Twelve Claimants have none and need none, only
their cooldowns: Kesh, Mordaunt, Rolf, Hedda, Tibb, the Duke, Osric, Hugh, Florian, Hob, Grael and Fitch, those who fight with
their hands or a craft of the body (Lenore pays with her health, as before). The choosing page says so ("Needs no mana."). Without
mana there is no brake on whoever presses keys without a pause: Florian won 70 % of 120 matches of bots with it gone, had to be made weaker for it, and wins 51 % now.

**The servants' passages** (`Maps/Passage`, `Economy/PassageSystem`, `passages` in the map, `passageSeconds`; the owner's
third playtest: "not that long of a walk or make portal"). A stair beside each fountain, one towards the Moat and one
towards the Orchard. A Claimant who stands on it for 1.5 s, unhurt and free to act, comes out by the grate beside the
team's own second Bulwark of that lane. Only its own team, only outwards, never Levies, and shut for good once that
Bulwark has fallen: a way to the front itself would make dying cost nothing, and the Bulwark is worth more for it. To
the middle of the Moat it is 41 s on foot and some 25 s through the passage, of the Orchard 35 s and some 22 s. Everybody knows whether one is
open, since it follows from which Bulwarks stand (`MatchNews.IsOpen`), so nothing new is on the wire. Bots take it for
a long way it shortens by 35 m or more (`BotSkills.Travel`). Drawn by `PassagesView`, boarded up when shut; the own ones are on the minimap.

**Those who are about to be elsewhere** (the owner's note of 2026-12-29: "better way to other player can see u are teleporting"; protocol
42). `JourneyLog` says who is on a recall, a stair or a Servant's Door, since when, from where and to where, and keeps the
last sixteen made; nothing in the match reads it. The snapshot tells a team both ends of its own, and of the other
side's each end it sees by itself: who goes, and also **where one is about to come out**, so whoever waits there
has the 1.5 s of the stair or the 3 s of the door as a warning. It does not say who comes. The own side alone is told who,
and nobody of the other where a door was aimed: until protocol 42 whoever saw the cast was sent that spot. Whoever only
walks over a stair is not told of. On screen (`JourneyScene`, `JourneysView`): a ring in the side's colour that fills up until
the time has come, under a stand of candlelight that grows and is seen over walls; the light rises where one leaves
and sinks, on a broken ring, where one comes out, and there is a ring on the small map there too. Heard by all near: a hum
as it begins, three slow knocks where one will come out (not at home), and the thump as it is made.

### Signature mechanic: the Hollow Crown itself

At minute 20 the crown appears on the dais in the centre of the map. A Claimant who channels on it for 3 s
becomes **Crowned**:

- the whole team gains an aura (bonus damage and faster Levies) while the Crowned one lives;
- the Crowned one is **visible to the enemy at all times** and moves 10% slower;
- on death the crown **drops where they fell**, and anyone can pick it up.

**Sim rules (`Objectives/CrownSystem`, numbers in `content/objectives/crown.json`):** a Claimant takes the crown
with the `Claim` command: it walks to the crown, and once within 2.5 m it channels. The channel is broken (the order
is dropped and must be given again) by any damage from an enemy or a monster, by stun, silence, knock-up or a
displacement, or by any other order. Several Claimants may channel at once; the first to finish wins (ties go to
the lower unit slot, a known bias). Picking up a dropped crown takes the same channel as the first claim
(**[Guessing]** an instant pick-up would make the drop a coin flip). The Crowned one moves 10% slower and is seen by
both teams on every vision update; the crown leaves with its slow when they die. While the crown is worn, the
wearer's team has the aura map wide: +10% attack damage and ability power for its living Claimants (the wearer
included) and +15% move speed for its Levies (**[Guessing]** starting numbers). It ends the tick the wearer dies.

**[Likely]** This turns the late game into a readable fight over one object that everybody can see, ties the
name to the gameplay, and is not a copy of any existing MOBA objective. **[Guessing]** All numbers are
starting points for playtests.

### MVP roster: ten Claimants (5v5 needs ten for no mirror matches)

| Claimant | Role | Signature mechanic (what makes the kit unique) |
|---|---|---|
| **Brakka, the Royal Mason** | Solo lane tank | Raises stone walls that become real terrain for 4 s: they block paths *and* projectiles for both teams. |
| **Sir Grael, the Oathbound** | Solo lane fighter | Swears an oath at the start of a fight ("I will not retreat", "I will guard my ally"). Keeping it powers him up; breaking it stuns him. |
| **Kesh, the Turncloak** | Jungle assassin | Hides inside an allied Levy and bursts out of it; counter-play is killing the wave. |
| **Mordaunt, the Headsman** | Jungle fighter | Hits fill a visible **Sentence** bar on the target; when the Sentence exceeds their health he can execute. The Sentence decays out of combat, so victims can escape and reset it. |
| **Quill, the Court Scribe** | Mid control mage | Writes glyphs on the ground; overlapping glyphs combine into a third, stronger effect. |
| **Lady Vesper, the Lamplighter** | Mid vision mage | Lights and snuffs lanterns: enemies standing in her darkness lose their own vision range. Plays directly with the fog-of-war system. |
| **Ilse, the Huntmistress** | Ranged carry | Each attack threads a tether to the target; three tethers let her reel the target in or herself out. |
| **Rook, the Siege Engineer** | Ranged carry | Deploys a ballista: huge range and damage while deployed, nothing while packing up. Positioning carry. |
| **Sorrel, the Dead Queen's Gardener** | Support | Plants seeds that bloom into heals after 2 s; enemies can trample seeds, so placement is a skill. |
| **Mother Wren, the Abbess** | Support | Binds two allies with a vow: damage is split between them, and if the vow holds for 4 s both are healed. |

**Kits as built** (data in `content/abilities/claimants.json`; each signature mechanic has its own tests):

- **Brakka** (`Terrain/`, `RaiseWall` effect): Q Chisel Strike (physical hit + 30% slow), W Mortar Skin (shield
  scaling with max health + armor), E Raise Wall (5 to 7 m wall across the aim line, 1 m thick, 4 s), R Collapse
  (magic blast, 1 s knock-up, and a wall). Raised walls shut the ground around them (grown by the navigation
  clearance, like static walls) and stop line projectiles of both teams at the stone. Homing shots and sight pass
  over (**[Guessing]** blocking auto-attacks would make the wall a hard counter to ranged carries).

- **Sir Grael** (`Oath` effect, `Abilities/OathSystem`): Q Shield Bash (hit + 0.75 s stun), W Oath of Advance
  (sworn to an enemy within 5 m: stay within 6 m for 4 s, or until it dies, for +20 to 40% attack damage and
  +20% move speed for 4 s), E Oath of Guard (sworn to an ally: stay within 5 m for 4 s for a shield on both; the
  ally dying breaks it), R Last Stand (big shield + attack damage). A broken oath stuns him 1.5 s. Outcomes are
  self-casts where he stands; a new oath replaces the old with no outcome; his death ends it with none.

- **Kesh** (`HideInLevy` effect, `Abilities/HideSystem`): Q Knife Flurry, W Smoke Step (dash + speed), E
  Turncloak (climb into an allied Levy within 4 m for up to 6 s; any order or the time running out bursts him out
  with damage and a 40% slow in 2.5 m; the host dying throws him out stunned 1.25 s), R Betrayal (big hit +
  silence). Inside he moves with the host, the enemy cannot see him, and no damage, effect, attack command or
  bot targeting reaches him.

- **Mordaunt** (passive `Sentence` in claimants.json, `Execute` effect, `Abilities/SentenceSystem`): every point
  of health he takes from an enemy is added to its Sentence (shield damage does not count; one Headsman per
  victim). Q Cleave, W Shackle (skillshot root), E March to the Block (move and attack speed), R Execution: if the
  victim owes more than it has, it dies outright through shields; otherwise a heavy blow. Four seconds after his
  last blow the Sentence fades by 15% of max health a second; death wipes it.

- **Quill** (`Glyph` effect): Q Glyph of Fire (burns in 2.2 m for 3 s), W Glyph of Binding (slows), E Blot
  (skillshot + silence), R Final Edict (big delayed blast). Writing a glyph over one of his own of a kind it
  combines with erases both and casts the combo at their midpoint: Fire + Binding = a 3 m blast with a
  0.75 s stun. Glyphs of one kind, or of another scribe, never mix. Combos are listed on both glyphs.

- **Lady Vesper** (`Reveal` effect and `Vision/VisionSources`, `Nearsight` status): Q Wick Bolt (skillshot), W
  Lantern (her team sees a 7 m circle for 6 s, through fog, whoever stands there; since anybody can buy a candle it
  also puts out every enemy candle and trap in it and slows enemies there by 20-40% for 1.25 s), E Snuff (a 3.5 m darkness for
  4 s: enemies inside keep 30% of their sight and take a little magic damage each quarter second), R Lights Out (an 8 m darkness around her: 10% sight, 20% slow,
  and a blast). Nearsight works like Slow (strongest counts) and scales the sight the vision system uses.
- **Ilse, the Huntmistress** (passive `{"type":"Tether","max":3,"seconds":4}`, `Reel` effect): every auto-attack
  that lands (melee or arrow, through `AttackSystem.Hit`) threads a tether to the target, up to 3, and refreshes all
  of them for 4 s. A target holds one huntress's tethers at a time: a rival starts over at one. Death cuts them.
  Q Piercing Arrow (skillshot through 3), W Slip the Line (3 tethers: she leaps 5 m straight away, otherwise a small
  slow), E Reel In (3 tethers: the target is hauled to her as a knockback, stopping when their bodies meet,
  otherwise light damage), R Grand Hunt (+30-50% attack speed and +1.5 m range for 6 s). A reel spends all the
  tethers; a fallback spends none. Rooted, Slip the Line is not cast (§5, free feet).
- **Rook, the Siege Engineer** (`Deploy` effect; a stance on Rook herself, not a summoned unit): R Deploy toggles
  a ballista. Setting up: rooted at once, +3/4/5 m attack range and +25/35/45% attack damage, but no shot may start
  for 0.5 s. Deployed: rooted (move orders do nothing, and her own dash is not cast), firing at 8 to 10 m (at first no farther than a Bulwark, which shoots back). Packing: the bonuses go
  at once and she can neither move nor shoot for 1.25 s; pressing again then does nothing. Death packs it.
  Two fields carry it all (`BallistaDeployed`, `BallistaReadyTick`, read by `CanMove`/`CanAttack`); no system.
  Q Bolt (skillshot with a 1.5 m knockback), W Caltrops (a 2.5 m slowing field), E Recoil (a fixed 4 m dash: her
  way out, which only works packed). A knockback still moves a deployed ballista: forced movement wins.
- **Sorrel, the Dead Queen's Gardener** (SpawnArea `trampleRadius`): W Seed plants a 2.5 m area that pulses
  once, after 2 s, healing allies 60-160 (+35% AP). Until it blooms, any enemy body within 0.75 m of the seed
  (Levies and monsters included; hidden units do not count) destroys it: plant behind your line, not in the
  enemy's path. 4 s cooldown, so several can be in the ground at once. Q Thornwhip (skillshot, slow), E Bramble
  (a root that lands 0.75 s after the cast), R Dead Queen's Garden (a 6 m healing field around her for 4 s).
- **Mother Wren, the Abbess** (`Vow` effect, `Units/VowState`, `VowSystem`): W Vow binds the aimed ally to the
  nearest other allied Claimant within 6 m of it (Wren herself if she is the nearest, or nobody is; Levies never). For 4 s, half
  of the damage either takes, after its own mitigation, lands on the other as it is: not mitigated again, never
  passed back, and Mordaunt's Sentence still counts it. If both still stand within 8 m at the end, each is healed
  95-275 (+50% AP, Wren's cast); a death or straying apart breaks it with nothing. A shared blow can kill both.
  Q Rebuke (targeted damage and a 1 s silence), E Sanctuary (a shield on an ally), R Last Rites (an 8 m heal and
  shield around her).

### The bigger roster: fifty Claimants in all

The owner wants forty more. They come in groups of five, one of every role, each with one mechanic nobody has yet.
Rules, data, tests and bot matches first; all fifty have their models from Blender since 2026-12-28. The
standard line-ups and every tuned number stay with the first ten; `soak`/`balance --roster all` plays everybody
(`Soak.Pairing`: every pair of a role meets once before any meets again), and a match with somebody in particular
comes from `MatchConfig.WithPicks` (the server's `--pick`), or from what the players choose in the game (`Lineup.Fill`, `--choose`).

**Group 1**

| Claimant | Role | Signature mechanic |
|---|---|---|
| **Tobias, the Bellringer** | Solo lane tank | Every blow he takes rings up in the cracked bell on his back; he lets it all out at once, and a full bell stuns. |
| **Linnet, the Whisperer** | Jungle assassin | Hits far harder when the enemy does not see her, or has only just seen her. Counter-play is vision. |
| **Ysolt, the Stargazer** | Mid mage | Foretells that an enemy will lose 15% of its health within 4 s. If anyone makes it come true, the stars strike too. |
| **Gawen, the Longbowman** | Ranged carry | The further away he looses, the harder the arrow hits. Counter-play is to get close. |
| **Blaise, the Herald** | Support | Plants a standard that serves whoever holds the ground: outnumbered it is dumb, enemies alone tear it down. |

- **Tobias** (passive `{"type":"Peal","ratio":0.3,"cap":0.2}`, `Units/PealState`, `Toll` effect, `PealSystem`): 30% of
  every enemy blow, after mitigation and shielded or not, is stored, up to 20% of his max health. Five seconds
  without a blow and it dies away by a quarter of what it holds a second. Q Clapper (hit and slow), W Bronze Hymn (a shield for allies within 4 m), E Toll
  (the store hurts every enemy within 3.5 m, each in full; full, it stuns 1 s), R Last Bell (three rings over 2 s, each lifting enemies off their feet).
- **Linnet** (`Unseen` effect, `Unit.SeenSinceTick` kept by the vision system): unseen means the other team does not
  see her, or has seen her for less than 1.5 s without a break. The Crowned one is always seen; without fog everybody is.
  Q Stiletto (unseen: about +50% and a 0.75 s silence), W Slip Away (dash and speed), E Pinch the Wick (the target
  keeps 15% of its sight for 2 to 3 s, so she can step out of it), R Word in the Dark (a leap to the target and a heavy blow, heavier unseen).
- **Ysolt** (`Foretell` effect, `Units/ProphecyState` on the victim, `ProphecySystem`): any health lost counts, whoever
  deals it; what a shield takes does not. True: magic damage and a 1 s stun at once. Time out: a small slow. One
  prophecy a victim; it dies with the victim and outlives Ysolt's death. Q Falling Star (lands after 0.5 s), E Solar Wind (pushes all around her 3 m away), R Conjunction (three blasts).
- **Gawen** (passive `{"type":"LongShot","from":3,"perMetre":0.06,"max":0.24}`, `Combat/LongShot`): attacks only,
  measured edge to edge when the arrow leaves the bow. Q Clothyard Shaft (13 m skillshot), W Stave (pushes all around him 3.5 m away),
  E Draw to the Ear (+1.25 m range and attack speed for 4 s), R Arrow Storm (3 s of arrows on a 4 m circle, with a slow).
- **Blaise** (SpawnArea `"contested": true`): W Standard is a 4 m circle for 6 s that gives allies attack damage and
  armour. At each pulse Claimants inside are counted: fewer allies than enemies and it does nothing, only enemies
  and it is gone. Levies gain from it but do not count. Q Proclamation (skillshot with a push), E To Me! (shield and
  speed for allies within 6 m), R King's Silence (damage and silence for enemies, a shield for allies, within 6 m).

**Group 2** (made 2026-12-25; numbers are set by the bot matches)

| Claimant | Role | Draws on | Signature mechanic |
|---|---|---|---|
| **Bram, the Tanner** | Solo lane tank | thick hides, spikes, bludgeoning | Every blow loses the same few points in his hide: many small ones hardly mark him, one great one goes through. Counter-play is a heavy blow, or magic he has no hide against. |
| **Maud, the Ratcatcher** | Jungle fighter | small creatures, poison, slashing | Lets rats out of a sack; they run at what she strikes and gnaw it. They are weak and die to anything that strikes an area. |
| **Aldous, the Alchemist** | Mid mage | acid, burning, magic | His acid eats armour and resistance a little more for every moment one stands in it, and what is eaten burns harder. Counter-play is to walk out. |
| **Lenore, the Bloodletter** | Ranged carry | blood, piercing | Has no resource: her cuts are paid for in her own health, and won back from what she strikes. Counter-play is to strike when she has just paid. |
| **Perrin, the Glazier** | Support | light, blinding flashes, stuns | Stands a looking-glass on the ground; a beam that meets it leaps on to the nearest enemy, and mends the friend it passes. A blinded enemy's attacks miss. The glass can be broken. |

- **Bram** (passive `{"type":"Hide","flat":5,"perLevel":0.6,"most":0.28}`, `Combat/Hide`): each physical blow by an enemy loses
  5 points and 0.6 more a level after armor, never more than 28% of itself; magic and true damage go through. Q Fleshing Beam (a line of
  4 m, with a slow), W Salt Cure (mends him, armor and resist for 4 s), E Tenterhooks (4 s of hooks on a 2.5 m circle), R Strip the
  Bark (stuns all within 4 m and takes 15 to 30 of their armor for 5 s).
- **Maud** (`Summon` effect, `Summons/SummonSystem`): rats run at what she attacks, else at what they were let out at, else at the
  nearest enemy within 6 m of her, never more than 10 m from her; six at most, each worth 6 gold. Their bites are hers: her kill, and her
  quarrel with a Bulwark. They leave structures alone. Q Sack of Rats (two), W Tainted Knife (a cut that poisons for 3 s), E Scurry (a dash and
  a faster hand), R The Reckoning (four to six stronger ones and a slow).
- **Aldous** (`Corrode` and `Sear` effects, `Units/CorrosionState`): every half second in his acid eats 3% of armor and resist, up to 30%;
  3 s out of it and all of it is back. Sear does 5% more for each splash and leaves them there. Q Vitriol (a pool), W Fire Pot (sears), E Fumes
  (a cloud where he stands, slow and acid), R Aqua Regia (a 4 m pool that eats and sears for 5 s).
- **Lenore** (`"paidIn": "Health"` on an ability; passive `{"type":"Leech","share":0.1}`): no resource. A cost can never be her last
  health, and no shield pays it. She wins back 10% of the health she takes, not from structures nor of what a shield took. Q Lancet
  (through four, and they bleed), W Open Vein (attack speed), E Cupping Glass (a slow), R Bleed White (4 s on a 3.5 m circle).
- **Perrin** (`"leap"` on a missile, a `Glass` summon, `Blind` status): a shot that meets his own glass goes on at the nearest enemy in
  sight within 7 m that it has not struck. The glass stands 14 s or three blows; one at a time. Attacks of the blinded land on
  nothing, abilities work. Q Shaft of Light (hurts enemies, mends friends), W Looking-Glass, E Dazzle (blinds on a 2.5 m circle), R Burning Glass (stuns after 0.6 s on 3.5 m).

**Group 3** (made 2026-12-25; numbers are set by the bot matches)

| Claimant | Role | Draws on | Signature mechanic |
|---|---|---|---|
| **Wat, the Miller** | Solo lane tank | bludgeoning, thickness | Every third blow on the same enemy is heavy and stuns. Counter-play is to leave, or to send another in, before the third. |
| **Corvin, the Chimney Sweep** | Jungle assassin | darkness, invisibility | Lays soot nobody outside sees into, as if he carried a bush with him. It is short, and whoever steps in sees him. |
| **Lambert, the Clockmaker** | Mid mage | magic, stuns | Marks where an enemy stands; when the hour strikes it is thrown back there. Counter-play is to be somewhere harmless when marked, or a wall between. |
| **Piers, the Fletcher** | Ranged carry | arrows, piercing, bludgeoning | Three arrowheads in turn: one eats armour, one leaves a bleeding wound, one slows; for a few seconds, all three on one shaft. |
| **Edith, the Draper** | Support | darkness, piercing | Hangs a curtain one can walk through but not see through, and which stops the enemy's shots. Counter-play is to walk round it, or through. |

- **Wat and Piers** (passive `Blows`, `Combat/BlowRota`, `Units/BlowState`): attacks that land on an enemy, not a structure, take the
  next of a row of blows, each the effects of an ability of its own, a rank higher every five levels. With `"sameTarget"` another
  enemy or 4 s without a blow starts the row over (Wat); without it the row goes on whoever is struck (Piers). `AllBlows` makes every blow all of them.
- **Wat**: Q Millstone (rolls 7 m through six, and slows), W Sackcloth (a shield and armor), E Grind (attack speed), R The Mill Turns
  (`Knockback` with `"toward"`: three turns on a 5 m circle, each draws all in 1.6 m, never past the middle).
- **Corvin** (SpawnArea `"dark": true`): the circle is a bush until it ends (`VisionGrid.Shroud`): seen into only from inside, and
  not seen through. Enemies are told of it while they see its rim. Q Flue-Brush (a sweep of 3 m), W Soot (3 m for 3 to 4 s, and a slow),
  E Up the Flue (soot where he stood and a dash of 4.5 m), R Chimney Fire (4.5 m of soot that burns after 2 s).
- **Lambert** (`MarkHour`, `Units/HourState`, `HourSystem`): after 2.5 s a knockback toward the marked place, 5 to 7 m at most; walls stop it, death ends
  it. Q Pendulum (a missile with `"returns"`: it swings back to where he stands and strikes everyone once more), E Wind the Spring (a shield and speed),
  R The Clock Stops (stuns after 0.8 s on 3.2 m).
- **Piers** (missiles with `"count"` and `"fan"`): Q Fan of Five (five arrows, each into the first it meets, so more of them the nearer), W Fletch (attack
  speed), E Side Step (a dash), R Three on a String (all three heads for 5 to 7 s).
- **Edith** (RaiseWall `"cloth": true`, `VisionGrid.Curtain`): it shuts no ground, blinds both sides alike and stops only the other side's
  skillshots; attacks go through. Q Pin (holds the first it meets), W Curtain (5 to 7 m for 4 s), E Bolster (an ally's shield and armor),
  R Drop Cloth (5.5 m of darkness for 4 s, and a shield each second for friends in it).

**Group 4** (made 2026-12-25; numbers are set by the bot matches)

| Claimant | Role | Draws on | Signature mechanic |
|---|---|---|---|
| **Hob, the Potter** | Solo lane tank | thickness, bludgeoning, burning | Wears plates of fired clay; each swallows one enemy ability whole, great or small, and is gone; a new one is fired every 14 s. Counter-play is to spend something small on it first. |
| **Rolf, the Butcher** | Jungle fighter | blood, slashing | His wounds open with every step: they hurt by the metre walked, not by the second. Counter-play is to stand and fight. |
| **Emeric, the Steeplejack** | Mid mage | lightning, flash, stuns | Sets up to three rods; the lightning runs along the lines between them. Counter-play is to break a rod, or not to stand between two. |
| **Rafe, the Knife-grinder** | Ranged carry | slashing, piercing | His edge dulls with every blow and is ground sharp again while he does not strike. Counter-play is to come when he is blunt. |
| **Joan, the Laundress** | Support | poison, acid and the like, turned round | Washes what ails a friend off into her tub, and empties the tub over the enemy: what was in it, they have. Counter-play is to give her nothing to wash. |

- **Hob** (passive `Plates`, `Units/PlateState`): two plates. One swallows all that one enemy's abilities do to him in half a second, asked in
  `EffectTargets` and by the effects that find their target themselves (execution, prophecy, marked hour, reel); blows, and what the blows of others
  carry, go past. Q Thrown Pot (into the first it meets, and slows), W Kiln (one plate more and a shield), E Potter's Wheel (throws all in 2.8 m back),
  R Shatter (stuns in 4 m, and hurts the more for each plate he wears; then he is bare).
- **Rolf** (`Wound`, `Units/WoundState`, `WoundSystem`): 8 damage at first (20 at the last rank) and 8 % of his attack damage for every whole metre walked, for 4 s; being thrown,
  dashing and hiding are no walking. A new cut renews his own; another butcher's takes its place only if it is deeper. Q Cleaver (a line of 3 m), W Leather
  Apron (a shield and attack speed), E After Them (a dash), R On the Hook (holds one, and the deepest wound, for 6 s).
- **Emeric** (`Arc`, `Summons/ArcEffect`): rods are devices, struck twice and gone, 20 s at most, three at most. Lightning runs along every line of up to
  8 m between him and his rods and from rod to rod, and strikes each enemy on them once. Q Rod, W Lightning, E Flash (blinds and throws back in 3 m),
  R Thunderhead (three rods in a ring, and a stun within it after 0.7 s). The lines are drawn for both sides (`Client.ArcScene`). Bots let it loose only
  at somebody on a line.
- **Rafe** (passive `Edge`, `Units/EdgeState`): 30 % more on attacks when sharp, an eighth of that less with each, whole again 4 s after the last. Q Thrown
  Blade (through four), W Whetstone (sharp at once, and speed), E Sparks (blinds and slows close by), R Keen Edge (`rafe.the_great_wheel`: nothing dulls it for 5 to 7 s).
- **Joan** (`Wash`, `Slops`, `Units/TubState`): takes off slows, stuns, silence, blindness, poison, acid, wounds and what an enemy took from the stats, not
  a throw into the air; what is a status goes into the tub, four at most, for 12 s. Q Slops gives all of it to every enemy in 2.3 m for as long as was
  left, 1.5 s at most. W Wash (and a heal), E Starch (a shield and resist), R Great Wash Day (all friends in 6 m).

**Group 5** (made 2026-12-25; numbers are set by the bot matches)

| Claimant | Role | Draws on | Signature mechanic |
|---|---|---|---|
| **Osric, the Smith** | Solo lane fighter | burning, bludgeoning | Every blow heats his iron; at five it is white hot, and the next hammer or apron does far more and quenches it. Counter-play is to break off before it glows. |
| **Wilmot, the Gravedigger** | Jungle tank | thickness, darkness | Where somebody dies near him a grave lies open; the first enemy Claimant to set foot in one falls in, and he comes up out of any of his own. Counter-play is to walk round them, or fill them in with two blows. |
| **Isolde, the Weaver** | Mid mage | magic, stuns | Ties two enemies with one thread: what hurts one hurts the other a little, and drawn tight they are thrown together. Counter-play is to walk apart until it snaps. |
| **Fulk, the Falconer** | Ranged carry | small creatures, slashing | His hawk sits on whom he loosed it at, sees for him there and strikes with each of his attacks. Counter-play is to strike the hawk down: two blows. |
| **Agnes, the Beekeeper** | Support | poison, small creatures | Her bees go with the friend she names and sting whoever hurts that friend. Counter-play is to change the target. |

- **Osric** (passive `Heat`, `Units/HeatState`): attacks alone heat it, stone and set-down things do not; five seconds after the last it cools by one a
  second. `Heat` adds, `Quench` holds what only white-hot iron does and spends it, so of two such abilities only the first gets it.
- **Wilmot** (passive `Graves`, `Units/BurialState`, `Summons/GraveSystem`): a grave is a set-down thing in nobody's way, three at most, the oldest goes.
  One opens for the dead of either side within 9 m of him, at most every ten seconds, a Claimant's before a creature's. Nobody falls into one dug under
  their feet for ¾ s. `Rise` takes the nearest of his own to where he aims, in 14 m; rooted, he cannot cast it.
- **Isolde** (`Tie`, `Units/ThreadState`, `ThreadSystem`): the share is of what got through armor, as true damage, and never comes back along the thread or
  goes on along a second one. Further apart than 8 m it snaps. The great loom ties all in it in a ring, each to the next. Both sides see the threads
  (`Client.ArcScene`), and to whom only while they see that one.
- **Fulk** (`Summon` of a `Hawk`, passive `Talons`): the hawk goes where its quarry goes and is gone when that one dies; loosed at another it leaves the first.
- **Agnes** (`Swarm`, `Units/SwarmState`, `SwarmSystem`): bees answer the last who hurt the friend since they came, one sting for one hurt, not
  further than 8 m off, and stone they leave alone.
- **Bots** (`Bots/BotSkills`): Kesh's climbs only into a Levy so near the enemy that bursting out hits it, Isolde's draws tight only while her own thread is fresh, Wilmot's goes down only for a grave within 3 m of the enemy
  that is further than 3.5 m from him.

**Group 6** (made 2026-12-25; numbers are set by the bot matches)

| Claimant | Role | Draws on | Signature mechanic |
|---|---|---|---|
| **Cuthbert, the Cooper** | Solo lane tank | thickness, bludgeoning | Three tenths of every enemy blow run into his cask and drip out over five seconds; staved in, nine tenths of what is in it go over the enemy instead. Counter-play is to press on while it is full, or to stand off once it is. |
| **Dunstan, the Ploughman** | Jungle fighter | slashing, spikes | His plough leaves furrows: friends run along them faster, enemies stumble in them, and his harrow holds whoever stands in one. Counter-play is to fight him on unbroken ground. |
| **Cecily, the Organist** | Mid mage | magic, stuns | Each of her abilities is a note, and the last three make the chord that her great organ plays: low ones hurt, middle ones stun, high ones shield. Counter-play is to watch which notes she has played. |
| **Tamsin, the Tinker** | Ranged carry | piercing, small objects | Her nails spring on from the one she strikes to the nearest other enemy, with less than half the damage. Counter-play is to stand apart, and away from the Levies. |
| **Beatrice, the Baker** | Support | burning, small objects | Sets loaves down that mend the first hurt friend to come by. Counter-play is to tread on them: an enemy who gets there first spoils them. |

- **Cuthbert** (passive `Cask`, `Units/CaskState`, `Combat/CaskSystem`): the share is of what got through armor and is his attacker's doing when it
  drips, as true damage every half second. Another blow does not make it last longer, only drip faster. `Broach` staves it in, `Brim` opens it wide.
- **Dunstan** (`Plough`, `Units/FurrowState`): a furrow is a row of ground areas; whoever is in several at once gets what one gives, twice a second.
  `Bog` asks for a furrow of his own, not another ploughman's. Drawn as broken earth without an edge (`EffectLook.IsFurrow`).
- **Cecily** (`Note`, `Chord`, `Units/ChordState`): three notes stay, a fourth drives the first out, the organ or her death clears them.
  How much a kind of note does goes by how many of it there are, not by the rank of the organ. Both sides see them as marks.
- **Tamsin** (passive `Spring`, `Nails`): the nail that springs on is no attack: it neither brings what attacks bring nor goes on to stone. In her great
  ability it may come back to the one it came from.
- **Beatrice** (passive `Bread`, `Summons/LoafSystem`): a loaf is a set-down thing in nobody's way. It cools for half a second; then the nearest
  Claimant within 0.9 m has it, an enemy whole or hurt, a friend only if hurt.
- **Bots** (`Bots/BotSkills`, `Bots/BotBaking`): Cuthbert's staves in from 5 % of his health in the cask, Cecily's sounds the organ with three notes,
  Beatrice's sets each loaf under the friend with the least health. None goes looking for bread or for a furrow.

**Group 7** (made 2026-12-25; numbers are set by the bot matches)

| Claimant | Role | Draws on | Signature mechanic |
|---|---|---|---|
| **Godwin, the Turnkey** | Solo lane tank | thickness, bludgeoning | Chains an enemy to himself: one who gets further from him than the chain is long is jerked back. Counter-play is to stay within it, or to dash: that breaks it. |
| **Hedda, the Furrier** | Jungle fighter | slashing, blood | Skins the last beast she killed and puts the skin on: a wolf's, a golem's, a raven's or a boar's (a hart's is as good), each of which does something else. Counter-play is to see which she carries, and to take her camps. |
| **Griselda, the Dollmaker** | Mid mage | magic, piercing | Makes a doll after an enemy; what strikes the doll, that enemy feels, wherever they are. Counter-play is to tread on the doll, or to go far from it. |
| **Ambrose, the Moneylender** | Ranged carry | piercing, small objects | Whoever he strikes owes him, and what is owed grows until he calls it in, or it lapses. Counter-play is to strike him: that works it off. |
| **Gisela, the Alewife** | Support | stuns, magic | Her strong ale makes enemies tipsy: what they aim goes wide, to one side and then the other. Counter-play is to aim beside it, or to use what needs no aim. |

- **Godwin** (`Chain`, `Units/ChainState`, `ChainSystem`): 4 m, from middle to middle; a jerk is a knockback toward him and brings its own damage, once a second at
  most. Nobody is jerked in the middle of a dash; 3 m past its end the chain breaks. He drags whoever is on it along by walking.
- **Hedda** (passive `Pelts`, `Units/PeltState`, `Summons/PeltSystem`, `Don`): the skin stays until she kills a beast of another kind, through her own death too.
  Hounds are wolves of a kind; a Gaoler has no skin. Her great ability puts on all four at once, two ranks finer. Before her first beast she has homespun.
- **Griselda** (`Summon` of a `Doll`, `Summons/DollSystem`): the doll stands on the enemy's side, so that all that strikes enemies strikes it; a share of
  each blow goes to its original through that one's own armor. Nothing holds, heals or ties a doll. A Claimant of its side who treads on it breaks it, after half a second.
- **Ambrose** (passive `Usury`, `Units/DebtState`, `Combat/DebtSystem`, `Lend`, `Collect`): a fifth of each attack is lent, 12 % interest a second, never more than 80 and 15 more a
  level; written off six seconds after the last loan. One lender at a time.
- **Gisela** (status `Tipsy`, `Abilities/Drink`): what is aimed at a place or a way goes off by 18 degrees, left and right by turns; the caster faces where it goes. What is cast at somebody
  or about oneself goes where it should.
- **Bots** (`Bots/BotSkills`): Ambrose's calls in once somebody owes half of the most he lends, Griselda's strikes the doll when its original is out of reach. No bot looks for
  dolls to tread on.

**Group 8** (made 2026-12-25; numbers are set by the bot matches)

| Claimant | Role | Draws on | Signature mechanic |
|---|---|---|---|
| **Hugh, the Wheelwright** | Solo lane fighter | bludgeoning, thickness | The further he runs straight on, the faster he is and the harder his next blow; from a full run his spoke stuns. Counter-play is to slow him, to throw him, or to stand where he must turn. |
| **Nell, the Poacher** | Jungle assassin | piercing, small objects, invisible | Sets snares the enemy does not see: the first to tread in one is held, and she strikes harder whoever cannot walk. Counter-play is a candle or a careful step: within 3 m they are seen, and one blow breaks them. |
| **Pell, the Jester** | Mid mage | magic, stun | Changes places with whoever his trick hits, and shuffles all who stand together. Counter-play is to sidestep it, and to watch where he stands. |
| **Osmund, the Drover** | Ranged carry | slashing | Hurts more whoever has their back to him, and his whip turns them round. Counter-play is to go at him, or to leave sideways. |
| **Mabel, the Chandler** | Support | lightness, burning | Lights a candle for a friend that mends more the longer it burns. Counter-play is to strike that friend: any Claimant's blow puts it out. |

- **Hugh** (passive `Roll`, `Units/RollState`, `Abilities/RollSystem`, `Crash`, `Grease`): 10 m at most, each worth 5 % on his next attack and 1 % speed. His heading
  follows where he goes, so a wide bend keeps it; more than 45 degrees off, 0.8 s of standing, or being thrown loses it. Greased he may turn and stand; in his great ability he has all of it and no blow uses it up.
- **Nell** (passive `Snares`, `Summon` of a `Snare`, `Summons/SnareSystem`): 0.6 s to set, 45 s to live, eight at most. Claimants and beasts are caught, Levies not. A quarter more on who is stunned, held or thrown.
- **Pell** (`Swap`, `Shuffle`): a Claimant or a Levy, never a beast or stone. In his great ability each goes where the next stands; one alone changes with him. Whatever was carrying them ends.
- **Osmund** (passive `Backs`, `Knockback` with `turns`): the back is what looks away by no more than 60 degrees to either side; three tenths more, his attacks only.
- **Mabel** (`Taper`, `Units/TaperState`, `Abilities/TaperSystem`): every half second, each time 15 % of the first more. Levies, beasts and Bulwarks do not blow it out. Those of her great ability burn on whatever comes.
- **Bots** (`Bots/BotSkills.Crafts`): Pell changes places only with a friend beside him and nobody else beside the other, Mabel's candle goes to who needs it most, Nell sets her wire ahead of who walks. No bot
  runs up for Hugh, turns to face Osmund or looks for wire.

What the seven groups after the first are to cover between them, so that nothing of the owner's list is left out or used
twice over: thick hides, spikes, small creatures, poison, acid, burning, blood, piercing, light and flashes (group 2);
darkness, arrows, bludgeoning, invisibility, stuns (group 3); then mixtures of these. One Claimant in ten at most hides from sight.

Later idea: **Odo & Fen, the Twin Heirs** (two bodies, swap control); they became the Sawyers.

### The ninety after the fifty: 140 in all (asked for by the owner 2026-12-28)

Begun when the fifty all have their models and clips. What the owner asked for:

- **Races and sizes.** Different races, some Claimants of more than one, and bodies of different sizes. D&D 5e may be looked
  at for inspiration; what goes in is common folklore (dwarves, giants, goblins, beastfolk) or our own, made to fit the
  palace (docs/THEME.md), never a creature that belongs to that game. Every group of new Claimants has at least three races
  and three sizes in it. The size of the fifty may be changed too.
- **Harder ones to play.** Two or three bodies under one player; illusions; pets; twins; more abilities by pressing two keys
  in turn (Q and Q, Q and W); and ideas of our own. Some of the fifty may be made harder as well. Every role keeps easy ones.
- **A page to choose from that can be scrolled and sorted**, by role, race, difficulty and name, and searched.

In this order, because each step carries the next:

1. *Size as a rule* (done 2026-12-28). `"size"` in the content, 0.6 to 1.6 and 1 if left out, sets how tall the model and its portrait
   are, how high its bar and the Crown stand, where it can be clicked on and how long its strides are. What the rules go by
   stays the `"radius"`, a number of its own: being larger must never cost a Claimant matches unseen. Tests keep the two in
   step. The fifty lie between 0.83 and 1.2, their radii between 0.45 and 0.6 as before.
2. *The page* (done 2026-12-28). `"races"` in the content, one or two with the one that shows first, and `"difficulty"`, Easy,
   Medium or Hard; both say nothing to the rules nor to the bots. The page is sorted by role, name, race, size or difficulty,
   asked by role, difficulty, size and race (of one kind any will do, every kind has to be met) and searched by typing; it
   scrolls when there are more than its window shows, and "Surprise me" falls on one of those shown. Of the fifty, 41 are
   human and five more half human: they were modelled so before races were asked for. A race is in the list once three show it first, so
   the ninety bring the rest. The difficulty is a judgement by hand, for the playtest to correct: every role has at least two
   easy ones and one hard one, and a test keeps it so.
3. *Two keys in turn* (done 2026-12-28, protocol 33). `"pairs"` in the content, three abilities or none: what Q and W, Q and E, and W and E
   make. The first press only begins and sends nothing; the second casts: the same key twice is that key's own ability, two
   different ones in either order are the pair. The great ability, traps and spells stay one press. What is begun waits
   through walking, fighting and other casts, and Escape drops it. A pair has a slot of its own (8 to 10, after the spells),
   its own cooldown and cost, takes no point, and its rank lies halfway between the two, rounded down; until both are
   learned there is none. The server knows nothing of the first press: it is told a slot, as ever. On the panel the keys show what they
   would finish once one is begun, and the three pairs stand under them with their waits. Bots cast by slot, so they play it
   without knowing of keys. The first who has them:

   | Claimant | Role | Signature mechanic |
   |---|---|---|
   | **Ursel, the Cook** | Mid mage, a giant, hard | Q is fire, W is fat, E is salt, and any two of them make a dish: a flame that goes through three, slippery ground, a friend packed in salt; fat in the fire burns on, a spitting pan throws back whoever is close, broth mends all around her. Her great ability burns a place and makes all the dishes ready again (`Refresh`). Counter-play is to be on her before the second key. |

4. *Several bodies* (done 2026-12-28, protocol 34). `"bodies"` in the content: what the first is called, what share of the attack
   damage a blow of one does, how far they may part, and one or two others with a name, a radius and a size. Every body is a
   unit of its own: it stands, walks, strikes, casts, is seen, slowed and stunned by itself. What makes the person is there
   once, in the first body, and the others look it up there (`Unit.Whole`): health, shields, mana, level and stats, abilities,
   gold, Regalia, the seat, and whether they live. So nothing has to be kept in step; what strikes both strikes the one twice,
   and what helps in a circle helps once. With `"health"` said for every body each has a health and shields of its own instead,
   that share of the whole (`Bodies.Apart`; the owner's wish for the Sawyers after he had played them, not for every pair to
   come): growth and mending reach each by its share, what one heals or shields oneself with goes to each, a circle helps
   whoever stands in it, and whichever falls, all fall. Bodies that fall one by one are not built yet. Whoever counts Claimants counts `IsPerson`. An order says for which body it is, 0 for
   all; which body casts is written in the ability. One too far off comes back whatever it was told (`BodySystem`), and one
   left behind by a recall or a passage is beside the first at once. The player leads both at first; C goes from one to the
   other and X back to both, a pale ring lies round the feet of those led, and a locked camera keeps to them, to the middle between them while all are led. Bots lead them
   apart only to stand the second behind whom they fight. The first who has them:

   | Claimant | Role | Signature mechanic |
   |---|---|---|
   | **Odo and Fen, the Sawyers** | Solo fighter, a giant and a dwarf, hard | One long saw with a man at each end, up to 13 m apart, a health of his own each and one mana. Drawn, it cuts whoever stands on the line from the one to the other (`Arc` between bodies). The dwarf splits a wedge into the ground, they change ends in a blink, and at last the tree comes down along the line and lies there as a wall. Counter-play is not to stand between them, and to strike Fen: he has less health, and if one falls both do. |

   Bots light her stove once half of what she has learned is still to wait for, more than 1.5 s each (`Bots/BotSkills.Crafts`).
5. *Illusions* (as built, `Units/Likenesses`, `Units/Unit.Likeness`). The server must not tell the enemy's game which body is
   the true one: whatever is sent can be read. So for the enemy each body goes by a *guise*, an id dealt out anew by lot whenever
   a likeness is called, and everything he is sent (units, targets, shots, areas, casts, blows, marks, falls), in the order of
   those ids, is in terms of it. What is over already keeps the id it was told by. His commands and his bots mean whom he sees
   under the id. A trade swaps all that can be seen, guise included, so his game is sent the same, byte for byte, whether she
   traded or not; two matches alike but for that are compared in `SidonyTests`. What clings to her (a slow, a burn, a mark) stays
   on her. An ability may be `"secret"`: free, at once, and not told to the other side.

   | Claimant | Role | Signature mechanic |
   |---|---|---|
   | **Sidony, the Court Painter** | Ranged carry, a human or the first of her own portraits, hard | Her self-portrait steps out of its frame: a likeness that walks, shoots and casts as she does, deals 25 % and takes double. Q one likeness, W Spatter (paint thrown by all of them, a slow), E The Other One (she *is* the likeness, and it is she; nobody sees it), R Full Gallery (paint all round, and two likenesses at once). Counter-play: slow her or burn her, that shows on her alone; a likeness breaks at half her health. |
6. *One Claimant of each harder kind*, played by the owner before more are made of that kind.
7. *The rest, in groups of five*, one of each role, as with the forty: kit, tests, bot matches until none wins far more than
   half, model, clips, sounds.

**Group 9** (2026-12-29; with all five in each of 144 bot matches they won 45 to 52 %). The first three of a new race, the *Beastfolk*: out of the
margins of old books, where hares carry letters and otters keep a ferry. Nobody drew them for long, so they are hollow too.

| Claimant | Role | Signature mechanic |
|---|---|---|
| **Ingram, the Night Watchman** | Solo tank, a giant, easy | Every 0.8 s he holds his ground, within 2 m, is a watch kept, and each takes 4 % off whatever enemies do to him, five at most (`Units/PostState`). His man-catcher brings the first it meets to him, Stand Fast gives him every watch at once, and Nobody Passes roots all round him. Counter-play is to throw him off his post, or to fight somewhere else. |
| **Tibb, the Letter Carrier** | Jungle fighter, a hare, medium | A blow on somebody else than the last, or after four seconds, brings his three basic abilities 0.8 s nearer (`Units/RoundState`). His satchel strikes all round, a black-edged letter slows from afar, and after The Last Post every blow counts. Counter-play is to meet him alone. |
| **Gerta, the Founder** | Mid mage, a dwarf, hard | Two keys: Q is copper, W is tin, E is lead. Copper and tin make bronze, a stroke of the bell that stuns along a line; copper and lead make pot metal, that flies apart in five; tin and lead make pewter, a shield for herself. Her broken mould throws up and goes on burning. Counter-play: bronze takes a third of a second to pour, along a line. |
| **Alard, the Fisherman** | Ranged carry, a heron, medium | His tide turns every six seconds: at the flood he reaches 1.25 m further, at the ebb he strikes quicker (`Units/TideState`). He may turn it himself, casts a net that roots, and the Spring Tide is a wide wave and both tides at once. Counter-play: the tide is shown over him; go in at the ebb. |
| **Barnaby, the Ferryman** | Support, an otter, medium | Takes the nearest friend along when he crosses, 5 m, both shielded; one who is rooted or casting stays (`FerryEffect`). A bow wave slows, an oilskin shields, and at last everyone near is aboard for 8 m. Counter-play: hold the friend, and he crosses alone. |

**Group 10** (2026-12-29; with all five in each of 144 bot matches Florian won 64 %, Capel 53, the Duke 50, Fitch 49 and Mags 44; good bots wait for
Florian's beat to the tick, which people cannot, and his shield was made smaller after that). A new race, the *Goblins*: they lived behind the
skirting boards all along and moved up when the palace emptied. Small, 0.7 to 0.75, and three of them at once. Every one of
the five asks something of the player that nobody before did.

| Claimant | Role | Signature mechanic |
|---|---|---|
| **Florian, the Dancing Master** | Solo fighter, made (a clockwork dancer), medium | *Timing.* A beat runs over him, one each 1.5 s, drawn as a ring that closes. An ability cast on it (within 0.2 s, by the server's clock) is in step: it does more and comes back sooner; three in step in a row are a flourish. Out of step he is an ordinary fighter. Counter-play: push him, stun him, break his count. |
| **The Duke, Lord of Nowhere** | Jungle fighter, three goblins in one coat, hard | *Three bodies.* The first with three to lead (`"bodies"` with two others). They strike hardest round one enemy from three sides, and run through each other's legs; the great ability puts the coat back on: one large body for a while (drawn 1.6 times as big, `UnitScene.InOneCoat`; what hits it is judged by the first one's radius as before). One health for all. Counter-play: circles, that hit all three. |
| **Mags, the Bird-catcher** | Mid mage, a goblin, medium | *An echo.* Her magpie sits where she sends it and says every ability of hers again, 1 s later, from there, weaker. So each cast is aimed twice. Counter-play: the bird is seen; stay out of the line between it and you, or chase it off with a blow. |
| **Fitch, the Firework-maker** | Ranged carry, a goblin, easy | *Loading.* Four rockets, then he loads for a moment; the fourth bursts on all around whom it hits. Counter-play: go in while he loads, it is shown over him. |
| **Capel, the Scapegoat** | Support, a goat, medium | *Taking and passing on.* Takes what holds a friend (slow, root, silence, burning) on itself, shorter, and gives it to the next enemy it butts. Counter-play: hold nobody beside it with your best, and stay out of its reach when it carries something. |

### Earlier name candidates (kept for the record)

Spireborn (dropped: "Spire" is strongly tied to *Slay the Spire*; *Spirebound* exists), Lanternfall, Sundergrove,
Ashgrove, Tidewright.

---

## 14. Sources and further reading

- Unity 6.7 LTS announcement: <https://unity.com/blog/unity-6.7-lts-is-now-available>
- Unity, "How to choose the right netcode for your game": <https://unity.com/blog/games/how-to-choose-the-right-netcode-for-your-game>
- Riot Games tech blog, "Determinism in League of Legends" series: <https://technology.riotgames.com/>
- Gabriel Gambetta, "Fast-Paced Multiplayer": <https://www.gabrielgambetta.com/client-server-game-architecture.html>
- Valve, "Source Multiplayer Networking": <https://developer.valvesoftware.com/wiki/Source_Multiplayer_Networking>
- Glenn Fiedler, Gaffer on Games (snapshot compression, networked physics): <https://gafferongames.com/>
- LiteNetLib: <https://github.com/RevenantX/LiteNetLib>
- GameCI: <https://game.ci/>
- Claude Code `/goal`: <https://code.claude.com/docs/en/goal>; hooks: <https://code.claude.com/docs/en/hooks>
- Tim Ford, "Overwatch Gameplay Architecture and Netcode", GDC 2017 (ECS + netcode in a shipped competitive game).
- Dave Mark, utility AI talks at GDC (infinite-axis utility systems).
