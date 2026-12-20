# HOLLOW CROWN: progress

Stop gate: ON
Current milestone: M3

<!-- The moba-dev skill and the hooks read this file. Keep the headings and the checkbox format. -->

## Blocked

(none)

## M0: Decisions (owner)

- [x] D1 Name: **Hollow Crown** (2026-12-16; trademark/Steam/domain check still to do, BLUEPRINT §13)
- [x] D2 MVP scope: **5v5**, one map with three lanes + jungle, ten Claimants, bots, private online matches (2026-12-16)
- [x] D3 Unity access: **the owner's computer attached to the session** (Remote Control) with Unity 6.7 LTS installed; needed from M6 (2026-12-16)
- [x] D4 Own private repository `mixeholton/hollow-crown` (moved 2026-12-19)

## M1: Sim core skeleton (no Unity)

- [x] .NET solution: HollowCrown.Sim (netstandard2.1 + net10.0), HollowCrown.Sim.Tests (NUnit)
- [x] PCG32 random generator + tests (known sequence for a known seed)
- [x] Unit pool: UnitId with generation, pooled Unit objects per BLUEPRINT §2.4, zero per-tick allocation test
- [x] Fixed 30 Hz tick loop with the system order from BLUEPRINT §2.1
- [x] Command queue: Move, Stop (others stubbed)
- [x] Straight-line movement with radius + speed; arrival test
- [x] State hash (xxHash64) + determinism test (same seed and commands → same hash each tick)
- [x] tools/verify.sh runs the build and tests and prints the test count

## M2: Combat

- [x] Stats with flat / percent-add / percent-mult modifiers and source IDs
- [x] Damage pipeline: mitigation, shields, damage types, pre/post hooks
- [x] Auto-attack (a): attack order, wind-up, attack timer, melee hit, chase into range
- [x] Auto-attack (b): ranged attacks with homing projectiles (ProjectileSystem)
- [x] Ability data (a): dependency-free strict JSON reader for content (works in Unity and on the server)
- [x] Ability data (b): ability model (targeting, cast time, cooldown, cost, effect list) loaded and validated from JSON
- [x] Effects (a): scaling, target selection (single, circle, line), Damage, Heal, Shield (with duration)
- [x] Effects (b): Dash, Knockback
- [x] Effects (c): SpawnProjectile (line skillshots), SpawnArea (lingering ground areas)
- [x] Status effects: stun, root, slow (strongest wins), silence, knock-up, DoT
- [x] Effects (d): ApplyStatus, ModifyStat (timed stat modifiers)
- [x] Casting: CastAbility command, range/target checks, cast time, cooldowns, resource cost, CanCast gate, ranks
- [x] Death (a): killing blow, death state, respawn timer, removal of expendable units
- [x] Economy (b): gold and XP on kill (bounties, shared XP in range), XP table and levelling, skill points, LevelUp command with rank rules, resource and health regen
- [x] Property tests for health bounds and cooldowns

## M3: Map and match

- [x] Map JSON format: three lanes, jungle camps, waypoints, walls, brush, spawn points (navmesh generated from walls, not authored)
- [x] Navigation (a): walkability grid generated from the map walls, Lazy Theta* any-angle pathing; tests on tricky corners, narrow gaps, enclosed goals, zero allocation
- [x] Navigation (b): movement follows paths; dashes and knockbacks stop at walls; units pushed out of new terrain
- [x] Spatial hash for range queries
- [x] Levies (a): Levy brain: lane following, target acquisition rules, call for help
- [x] Levies (b): wave spawner (timing, composition, siege Levies, stat growth over time, bounties)
- [x] Bulwarks (a): structure catalogue, map setup, Bulwark targeting, tier protection, footprints, siege multiplier. Acceptance: Levy-only lanes stay contained for 15 minutes (tested)
- [x] Bulwarks (b): win condition (Throne falls → match over, winner recorded and hashed, Match stops), Throne protection tested end to end
- [x] Fog of war grid per team at 10 Hz
- [x] Jungle (a): camps from content, spawn and respawn schedule, monster brain (camp-wide aggro, sticky target, leash and reset), rewards
- [x] Jungle (b): the Gaoler (two pits, siege buff for the killing team's Levies for 3 minutes)
- [x] The Hollow Crown (a): spawn at 20 min, Claim command and channel, Crowned carrier (slower, always visible), drops on death
- [x] The Hollow Crown (b): Crowned team aura (bonus damage for Claimants, faster Levies) while the Crowned one lives
- [ ] Regalia (items) and shop (buy only in base), recall
- [ ] Ten MVP Claimants as JSON kits (BLUEPRINT §13), each with at least one test of its signature mechanic
- [ ] Full 5v5 Dummy-bot match runs headless to a winner (also 1v1 and 3v3 test setups)

## M4: Bots and harness

- [ ] Perception filtered by team vision
- [ ] Utility AI: considerations, curves, commitment bonus
- [ ] Easy / Medium / Hard tiers with perception delay
- [ ] Team coordinator: roles (solo, jungle, mid, carry, support), objectives, grouping, contesting the Crown
- [ ] HollowCrown.Harness CLI: N matches at max speed, invariants, ms/tick p50/p95/p99
- [ ] Balance report: win rate per character and item
- [ ] Golden replays recorded and checked in verify.sh

## M5: Network

- [ ] Protocol: commands, snapshots, delta encoding, quantisation
- [ ] HollowCrown.Server headless match server on LiteNetLib
- [ ] Fog-of-war interest management (server sends only visible units)
- [ ] Bot clients connect over the network
- [ ] Chaos test with 10 bot clients: 150 ms latency, 5% loss; match finishes; replay hash matches
- [ ] Reconnect with full snapshot
- [ ] Bandwidth measured per client and logged

## M6: Unity client (needs D3)

- [ ] Unity 6.7 LTS URP project; sim as a local package; asmdefs
- [ ] Map greybox from content/maps (walls, brush, lanes drawn from the JSON; no navmesh export: the sim builds its own grid)
- [ ] Entity views, pooling, snapshot interpolation
- [ ] Input System actions → commands; click marker; attack-move; quick cast options
- [ ] Local movement prediction + reconciliation
- [ ] Camera: edge pan, lock, centre
- [ ] HUD (UI Toolkit): abilities, health, gold, items, minimap, scoreboard
- [ ] EditMode content validation tests + PlayMode bot-match smoke test

## M7: Game feel (needs D3 and humans)

- [ ] Input buffering, wind-up/back-swing cancelling
- [ ] Telegraphs matching hitboxes; team colours
- [ ] Hit flash, impact SFX, number pops, hit-stop on ultimates
- [ ] First human playtest logged below

## M8: Performance (needs D3)

- [ ] Profiling baseline in team-fight test scene
- [ ] VAT or GPU-skinned minions
- [ ] GPU fog of war
- [ ] Instanced health bars
- [ ] Zero GC per frame verified
- [ ] Performance tests in CI

## M9: Online

- [ ] Lobby service, private matches, fill with bots
- [ ] Server pool in Docker on a VPS
- [ ] Replays: record, download, play back
- [ ] Match history storage

## M10: Release candidate (needs D3 and humans)

- [ ] Tutorial vs Dummy bot; practice tool
- [ ] Settings, rebinding, colour-blind palettes
- [ ] Death recap, end-of-match screen, error messages
- [ ] Crash reporting
- [ ] Final playtest round logged; open issues triaged

## Playtests

(none yet)

## Log

- 2026-12-15 Blueprint, progress file, moba-dev skill and hooks created. No game code yet.
- 2026-12-16 Object model added (BLUEPRINT §2.4). Decisions: name Hollow Crown, 5v5 MVP, Unity via attached computer, own repo. Repository creation refused by GitHub for this session; owner to create it.
- 2026-12-19 Moved from the GitHub Pages repository into mixeholton/hollow-crown (docs/, tools/, .claude/). M0 complete; next: M1.
- 2026-12-19 M1 .NET solution: sim/HollowCrown.slnx, Sim (netstandard2.1 + net10.0, C# 9 for Unity), NUnit tests; 2 tests passed (no Unity reference, 30 Hz). Installed dotnet-sdk-10.0 (10.0.116) from Ubuntu apt.
- 2026-12-19 M1 PCG32: HollowCrown.Sim.Core.Pcg32 (reference seeding, unbiased NextInt, 24-bit NextFloat, save/restore state); matches pcg32-demo sequence for seed 42/stream 54; 15 tests passed. Lint hook now ignores comment lines (false positive on a doc comment).
- 2026-12-19 M1 Unit pool: Vec2, TeamId, UnitId (slot + generation), Unit (one class for all kinds), UnitPool (preallocated, slot-order struct enumerator); 300 simulated ticks of 200 spawn/iterate/despawn allocate 0 bytes; 27 tests passed.
- 2026-12-19 M1 Tick loop: SimPhase (11 phases, order locked by test), ISimSystem, World (units, rng, tick, time), Match (stable phase sort, Step), TickAccumulator (hitch cap 8, drops the rest); 1,000 steps allocate 0 bytes; 39 tests passed.
- 2026-12-19 M1 Commands: Command struct (all types listed, Move/Stop handled), fixed-capacity CommandQueue (drops and counts overflow), CommandSystem (rejects dead/stale units and NaN/infinite points), UnitOrder on Unit; 50 tests passed, enqueue+apply allocate 0 bytes.
- 2026-12-19 M1 Movement: MovementSystem (straight line, exact arrival, no overshoot, clears order), Unit.Facing and Unit.MoveSpeed (moves to Stats in M2); radius is stored but collision waits for M3 avoidance; 57 tests passed, 1,000 ticks of 8 walkers allocate 0 bytes.
- 2026-12-19 M1 State hash: own XxHash64 (matches System.IO.Hashing for lengths 0-300 and with a seed), StateHasher (tick, rng, every unit field, float bits); determinism: 10,000 ticks of random spawn/move/stop/despawn on two worlds, identical hash every tick; one extra order and a 1 mm move both change the hash; hashing 400 units allocates 0 bytes. 65 tests passed.
- 2026-12-19 M1 verify.sh prints the test summary (`Passed! - Failed: 0, Passed: 65`). **M1 complete**; next: M2 combat.
- 2026-12-19 M2 Stats: StatId (12 stats), StatModifier + ModifierSource, UnitStats (base + per-level growth, flat → percent-add → percent-mult, floor 0 except armor/resist, stable source removal, 64 modifiers per unit); MoveSpeed moved from Unit into stats; state hash covers stats; 76 tests passed, modifier churn allocates 0 bytes.
- 2026-12-19 M2 Damage: CombatService.Deal (hooks → armor/resist 100/(100+x), negative defence amplifies → hooks → shields oldest-first → health), DamageType, DamageResult (one kill per death), ShieldList (8 per unit), Unit.Health; hooks cannot heal; invalid amounts ignored; health and shields in the state hash; 92 tests passed, 10,000 hits allocate 0 bytes.
- 2026-12-19 M2 Auto-attack (a): Command.Attack (no allies, self or dead targets), OrderType.Attack, AttackTimer (wind-up 25% of 1/AttackSpeed, cycle cooldown), AttackSystem (Combat phase, physical damage through CombatService, wind-up cancelled by moving away or leaving range), MovementSystem chases to exactly attack range; attack timer in state hash; 103 tests passed, 1,000 ticks of a duel allocate 0 bytes. Task split: ranged projectiles are (b).
- 2026-12-19 M2 Auto-attack (b): Projectile, ProjectilePool (512, drops and counts when full), ProjectileSystem (homing, starts moving the tick after launch, fizzles if the target is gone, lands if the shooter died, damage fixed at launch); AttackTimer renamed AutoAttack and gained ProjectileSpeed (0 = melee); damage source may be null; projectiles in the state hash; 112 tests passed, 1,000 ticks of a ranged duel allocate 0 bytes.
- 2026-12-19 M2 Ability data (a): HollowCrown.Sim.Data JsonReader + JsonValue (strict RFC 8259: no trailing commas, duplicate keys, NaN, leading zeros, raw control chars; depth limit 64; culture-independent numbers; line/column errors); agrees with System.Text.Json on 300 random documents; test project runs with real cultures to catch comma-decimal bugs; 136 tests passed.
- 2026-12-19 M2 Ability data (b): AbilityDefinition, Targeting (Self/Point/Unit/Direction + Enemy/Ally/Any), RankedValue (constant or per rank), IEffect + EffectContext, EffectRegistry, ObjectReader (collects all errors, flags unknown properties), AbilityLibrary (schema 1, id format, duplicate ids, rank-length checks across effects, non-negative timings); blueprint example loads; 154 tests passed.
- 2026-12-19 M2 Effects (a): Scaling (stat ratios from JSON), Area (Circle/Line, edge-inclusive) + Affects (Enemies/Allies/All, neutral = enemy), EffectTargets (allocation-free via World.TargetBuffer), DamageEffect, HealEffect (CombatService.Heal, no healing the dead), ShieldEffect (per-cast source from World.NewModifierSource, duration → expiry tick), StatusSystem removes expired shields, StandardEffects registry; ObjectReader gained enum/optional-object helpers; 171 tests passed, 1,000 area casts allocate 0 bytes. Effects task split into (a)–(d); (d) ApplyStatus/ModifyStat moved after the status-effects task it depends on.
- 2026-12-19 M2 Effects (b): Unit.Displacement (Dash/Knockback, straight line at fixed speed, stepped in the Movement phase; own move orders pause and resume; no auto-attacks while displaced, wind-up cancelled, cooldown kept as documented); knockback replaces a dash and blocks new ones; DashEffect (UpToPoint/Full, stops touching an aimed unit, falls back to facing) and KnockbackEffect (from Caster/Point, area + affects); displacement in StateHasher; no walls yet (M3 terrain will clip displacement); 190 tests passed, 0 bytes allocated.
- 2026-12-19 M2 Effects (c): line skillshots (ProjectilePool.SpawnLine; per-tick sweep hits units in path order, ties to lower slot; maxHits 1–16 with per-projectile hit memory, never the same unit twice; vanishes at range end or last hit; fizzles if its caster is removed) and ground areas (Areas/AreaPool + AreaSystem in the Areas phase; integer-tick delay/interval/duration, 3 s at 0.5 s = 6 pulses; ends with its caster); SpawnProjectileEffect (onHit) and SpawnAreaEffect (onPulse) nest effect lists via EffectRegistry.ParseList, with nested error paths and rank checks; both pools in StateHasher (effect lists hashed by length); 214 tests passed, 0 bytes allocated.
- 2026-12-19 M2 Status effects: Statuses/StatusKind (Stun, Root, Slow, Silence, KnockUp, DamageOverTime) + StatusList on every unit (capacity 32, applications never merge, removal by source for future cleanse, drops counted); all checks take the current tick so durations are exact (a 1 s stun cast mid-tick blocks exactly 30 ticks); Unit.CanMove/CanAttack/CanCast/MoveSpeed (strongest slow only, clamped 0–1); stun/root/knock-up end a dash but not a knockback, and block new dashes; orders are kept and resume; DoT pulses one interval after application through the normal damage pipeline (mitigation, caster credited) and stops on a dead unit; statuses in StateHasher; 229 tests passed, 0 bytes allocated. CanCast is ready for the casting system (not yet on the checklist: added to M2).
- 2026-12-19 M2 Effects (d): Statuses phase moved to the start of the tick (blueprint §2.1 and the phase-order test updated) so every duration is exact in every phase; StatusKind.StatModifier + Unit.AddTimedModifier/RemoveStatuses (a timed stat change and its modifiers share one source; expiry and cleanse remove both; lost max health clamps health, gained max health adds none); ApplyStatusEffect (per-kind fields: slow magnitude 0–1, DoT magnitude+scaling fixed at application, damageType, interval; stray fields reported as unknown) and ModifyStatEffect (stat by camelCase name, kind, ranked value + scaling, duration, area, affects default Allies; PercentMult ≤ −1 refused); RankedValue.Max; 249 tests passed, 0 bytes allocated.
- 2026-12-19 M2 Casting: Command.Cast → UnitOrder.Cast (slot, point, target; shape checked in CommandSystem); Unit.Abilities (6 AbilitySlots: definition, FNV-1a id hash for hashing/replays, rank with Learn capped at max rank, ReadyAtTick), Unit.Resource (+AddResource, RestoreFullResource), Unit.Casting (wind-up state); CastRules (aim resolution with Enemy/Ally/Any filter, range from caster centre to point or target edge, cooldown × 100/(100+haste)); CastingSystem: waits while out of range (movement walks Point/Unit casts into range; Self/Direction never walk), drops the order on any other failure, wind-up exactly castTime ticks with the caster standing still and facing the aim, cancelled at no cost by CC, displacement, a new order or the target dying; cost and cooldown paid when the cast goes off (re-checked: drained resource fizzles); dead units cannot cast; all in StateHasher; 266 tests passed, 0 bytes allocated.
- 2026-12-20 M2 Death (a): task split into (a) death and (b) economy. CombatService marks the killing blow (Unit.IsDead, Unit.Killer; a second hit on the dead is ignored); UnitRole (Expendable default: removed at end of tick; Claimant: respawn timer from Economy/Progression.RespawnSeconds = 6 s + 2.5 s/level, back at RespawnPoint with full health and resource; Structure: stays dead); DeathSystem (Cleanup) clears order, wind-ups, displacement, statuses with their stat changes, shields; the dead are skipped by movement, attacks, casting, targeting and commands; units spawned without health are not dead; death state in StateHasher; 278 tests passed, 0 bytes allocated.
- 2026-12-20 M2 Economy (b): Unit.DeathProcessed replaces the respawn-timer test as the 'death handled' marker (a ruin would otherwise be re-handled, and re-paid, every tick); Unit.Gold, Experience, SkillPoints, GoldBounty, ExperienceBounty; Economy/EconomySystem (Economy phase, before Cleanup): kill gold to a Claimant killer only, experience split equally between the killer's living Claimants within 14 m plus a Claimant killer anywhere, no killer = no reward, paid exactly once; levelling from Progression (280 XP for level 2, +100 per level, cap 18 at 18,360) raises Stats.Level, grants a skill point and fills the max-health/resource growth; health and resource regen per second, none while dead; Command.LevelUp (allowed while dead) with rank limits: basic abilities half the level rounded up, ultimate at 6/11/16, spare slots none; all in StateHasher; 295 tests passed, 0 bytes allocated.
- 2026-12-20 M2 Property tests: Properties/CombatPropertyTests runs 12 fixed seeds × 3,000 ticks of random fights (10 abilities covering every effect and status, random and malformed commands, deaths, respawns, new Levies) and checks after every tick: health finite and within 0–max, resource within 0–max, finite positions, non-negative shields and attack cooldowns, level 1–18, ranks within max, dead units at 0 health with no order, no expendable corpse left, respawn at the respawn point with full health, and every cast went off only when ready with exactly its haste-adjusted cooldown; also a same-seed determinism check. Guards make it fail if a run did nothing (≥3 deaths, ≥1 respawn, all 10 abilities cast). FOUND A BUG: a max-health (or max-resource) debuff left current health above the new maximum; it was hidden because regen clamps every tick, so a third of the random units now get no regen. Fixed in Unit.AddTimedModifier (clamps at once) with a regression test; with the fix removed, every seed fails within ~1,700 ticks. 309 tests passed. M2 complete.
- 2026-12-20 M3 Map format: Core/Geometry (signed area, point-in-polygon, segment intersection, simple-polygon test, distances); Maps/MapDefinition (boundary, walls, brush, lanes from Team1 to Team2, spawns, structures with lane and tier, camps, objectives, IsWalkable, Mirror) and Maps/MapLoader (strict, all errors at once: self-crossing polygons, walls outside the boundary, lanes through walls, unwalkable placements, Bulwarks over 4 m from their lane or on unknown lanes, one spawn and one Throne per team, duplicate ids; optional point-symmetry fairness check over every element). First draft of content/maps/hollow_court.json (160 × 110 m; bases west/east; King's Road through the central Crown dais, the Moat north, the Orchard south; 18 Bulwarks, 2 Thrones, 8 camps, 2 Gaoler pits; 14 walls; passes the symmetry check). Decision: the navmesh is generated from walls, never hand-authored (blueprint §8). 337 tests passed.
- 2026-12-20 M3 Navigation (a): task split into (a) pathfinding and (b) movement and wall stops. Pathing/NavGrid: 0.5 m cells, blocked outside the boundary, inside walls or within 0.6 m clearance of any edge (bounding-box prefilter; Hollow Court 320 × 220 cells built in ~33 ms); exact grid line of sight (a line through a cell corner needs both side cells open); Lazy Theta* (Euclidean heuristic, deterministic heap tie-break, generation stamps, no allocation after construction); blocked start or goal moved to the nearest open point; SetBlocked for run-time terrain. Decision: grid + Theta* instead of a triangle navmesh (blueprint §1). The corner test first failed on my own wrong "ideal" length (it ignored wall thickness and clearance); the path is within 2.7% of the clearance-inflated optimum. Mutation check: removing the corner rule from line of sight fails its test. Hollow Court: every spawn, camp, objective, structure and lane waypoint reachable; ~0.05 ms per long search, 0 bytes. 353 tests passed.
- 2026-12-20 M3 Navigation (b): World.Navigation (null = open field, so every earlier test is unchanged); Unit.Path (UnitPath: 32 corners, goal, next corner, re-plan tick, grid revision; cleared on death, spawn and displacement; all hashed, plus NavGrid.Revision). MovementSystem: a move plans once per destination (again after a terrain change) and stops exactly on the point; an unreachable destination drops the order; a chase (attack or cast) walks straight while it can see its goal, otherwise plans at most every 6 ticks, or sooner if its path ran out or the grid changed; an unreachable chase keeps its order and retries every 15 ticks; leftover step distance carries round corners, so speed is exact. Dashes and knockbacks stop at the last open point before a wall (NavGrid.TryMoveStraight, quarter-cell samples) and end there; a unit on shut ground is moved to the nearest open point; structures never move. Decisions: (1) dashes stop at walls; a future \"leap\" flag may cross them to open ground; (2) projectiles and areas ignore walls, as skillshots fly over terrain; (3) one 0.6 m clearance for every unit, so large monsters must have room in their pits (checked when the jungle arrives). First run of the wall tests failed on two of my expectations (the first open cell starts 0.5 m from the wall surface; the dash test measured after the order had resumed). Mutation check: letting displacements ignore walls first failed only the dash test, because the push-out masked the knockback; both tests now check every tick and both fail. Hollow Court: one walker per lane per team reaches the middle waypoint, then the enemy Throne, never on shut ground, 0 bytes allocated. 367 tests passed. M3 navigation complete.
- 2026-12-20 M3 Spatial hash: Spatial/SpatialIndex (4 m cells hashed into 1,024 buckets, so no map bounds and fixed memory; rebuilt by counting sort on the first query after the layout changed; UnitPool.LayoutVersion is bumped by spawn, despawn and every Unit.Position write, so the index cannot be stale; results always in slot order, identical to a full scan, so no tie-break changes; huge queries fall back to every unit; allocation-free). World.Spatial; area effects (circle and line), line projectiles and ground-area pulses now query it instead of scanning every unit. XP sharing on death still scans (rare, and the killer counts from anywhere). 20,000 queries of 8 m over 200 units: ~20 ms vs ~84 ms for a full scan (debug build). Tests: randomised comparison with a full scan over 5 seeds × 400 rounds of moves, long jumps, spawns and despawns; rebuild only on change; bodies (radius) count; dead units listed for callers to filter; zero allocation. Two first-run failures were my tests (a wrong body-distance expectation; a Stopwatch allocated inside the measured window). Mutation check: removing the layout bump on position writes first slipped past the randomised test (small moves stay in visited cells and the exact test reads true positions); with long jumps and a query at the moved unit, all 5 seeds now fail. 377 tests passed.

- 2026-12-20 M3 Levies (a): task split into (a) brain and (b) wave spawner. Units/UnitBrain (kind, lane, walking direction by team, waypoint, next scan tick; hashed) and Ai/LevySystem (Ai phase; sets orders, so movement, pathing and attacks are shared with players): scan every 8 ticks or at once when the target is gone, 7 m reach, priority call-for-help Claimant > Levy/expendable > Claimant > structure, ties by distance then slot, keep target until dead or past a 10 m leash, only a call for help switches early, neutrals ignored, lane following skips reached or passed waypoints (no walking back after a chase) and waits at the far end. CombatService now records Unit.LastAttacker/LastAttackedAtTick (shield hits count; hashed) using a tick World keeps in step. Core/Fnv1a shared by ability ids and lane ids. Blueprint §13 gets the Levy rules. Tests: both teams walk an L-shaped lane, nearest-in-reach, priority order, neutrals, stickiness, call for help (and an expired one), leash and no backtracking, instant retarget after a kill, a 4-vs-2 wave fight won by the bigger wave whose survivors march on, 0 bytes allocated, determinism. One first-run failure was my test (it expected the Levy to touch the bend; it turns 1.5 m early by design). Mutations: removing the call-for-help switch or swapping Levy/Claimant priority each fail tests. 390 tests passed.
- 2026-12-20 M3 Levies (b): content/levies/levies.json (Footman melee, Bowman ranged, Mangonel siege; health, damage and gold grow per whole minute) and Levies/LevyRoster (strict loader, all errors at once, checks a wave leaves the base within one interval). Levies/LevyWaveSystem (Cleanup phase): stateless schedule, a pure function of the tick (first wave 1:00, every 30 s, one Levy per lane and team every 0.5 s: 3 Footmen, then the Mangonel on every 3rd wave and on every wave from 25:00, then 3 Bowmen); Levies start at their team's end of the lane with stats, bounties and brain; the team that spawns first alternates by wave; a full pool skips and counts. Tests: content, error aggregation, exact spawn ticks, siege cadence, start position and stats, growth, alternation, pool overflow, and full Hollow Court lanes (nav, brains, attacks, arrows, economy, death): the first fights on all three lanes are ~3 m from halfway along the lane, close to even at 5:00, 0 bytes allocated, deterministic. One first-run failure was my metric (distance to the mirror image means nothing for a side lane under point symmetry; halfway along the route is right). FINDING (15-minute probe, Levies only): lanes snowball. Even to 3:00 (32 v 33), Team1 ahead 4:00 to 7:00, flips at 8:00, Team2 65 v 8 at 10:00: a winning wave waits at the enemy lane end and kills fresh Levies one by one as they leave the base. Expected without Bulwarks, which exist to stop this; it is now the Bulwark task's acceptance test. The small early imbalance comes from slot-order tie-breaks in combat, amplified by the snowball; risk noted: if it still shows with Bulwarks, resolve simultaneous hits order-independently. 400 tests passed.
- 2026-12-20 M3 Bulwarks (a): task split into (a) structures and (b) win condition. content/structures/structures.json (three Bulwark tiers, Throne) and Structures/StructureCatalogue (strict); Structures/StructureSetup spawns every map structure with tier stats and shuts its footprint (body + clearance) in the grid; NavGrid.SetBlocked now counts obstacle layers over the static walls, so opening a footprint can never open a wall. Ai/Targeting (shared hostility and call-for-help rules; invulnerable units are never targeted) and Ai/BulwarkSystem (8 m, Levy before Claimant, sticky, call for help takes over, damage +4/min). Structures/StructureRulesSystem: outermost-first protection, Throne protected until a lane is broken, fallen footprints reopen (reused buffer, no allocation). Unit.IsInvulnerable (CombatService refuses damage) and Unit.StructureDamageMultiplier (levies.json: Footman and Bowman 0.5, Mangonel 1.5); all hashed. TUNING by probe (15 min, Levies only): with Bulwarks but full Levy damage, a tower fell at 5:30 and lanes swung hard; with the structure multiplier the first fall is at 8:34, 9 v 7 structures standing at 15:00, largest Levy gap 28 (231 with no Bulwarks). That is now the acceptance test. Mutations: removing tier protection fails 2 tests; removing the structure multiplier fails the acceptance test. Suite time 13 s (the 15-minute match is ~6 s). 411 tests passed.
- 2026-12-20 M3 Bulwarks (b): MatchResult (Ongoing, Team1Won, Team2Won, Draw); World.Result/EndTick/IsOver with a first-result-stands End(); StructureRulesSystem ends the match when a Throne falls (both on one tick = draw); Match.Step does nothing once the match is over; result and end tick hashed. Tests: win and stop (no ticks, same hash afterwards), draw, protected Throne survives, result changes the hash, and end to end on the Hollow Court with Team1 Levies boosted (3x damage, 2x health, 4x vs structures): Team2 Bulwarks fall outermost first on every lane, then the Throne, Team1 wins at 2:56. Mutation: letting Step run after the end fails the stop test. 416 tests passed.
- 2026-12-20 M3 Fog of war: Vision/VisionGrid (1 m cells from the map: walls and brush patches; per-team seen stamps, so no clearing; integer Bresenham lines, exact on every machine; brush you are not in is opaque and unseen, from inside you see out) and Vision/VisionSystem (Vision phase, every 3 ticks = 10 Hz; stores Unit.VisibleMask per team). World.Vision and World.CanSee (own team, neutral observers and no-fog always see). Unit.SightRange (Levies 9 m, Bulwarks 12, Thrones 14, from content). Integration: brains (shared Targeting.IsHostile now needs visibility), AttackSystem drops a target lost in the fog, CommandSystem refuses attacks on unseen units, unit-targeted casts fail on unseen targets. Sight range and mask hashed. Tests: range, walls, brush (hidden, blocks sight through, seen from inside, see out), neutral and no-fog, 10 Hz cadence, dead see nothing, brains ignore unseen, attack dropped and unseen orders refused, Hollow Court mirrored observers see equal counts, ~1.06 ms per update for 120 observers, 0 bytes. Mutations: removing wall blocking or the into-brush rule each fail a test. 424 tests passed.
- 2026-12-20 M3 Jungle (a): task split into (a) camps and (b) the Gaoler. content/monsters/camps.json (wolf alpha + 2 wolves, stone golem, 4 ravens, bog boar) and Jungle/MonsterCatalogue (strict); Jungle/CampState (hashed: next spawn tick, member ids) in World.Camps; Jungle/CampSystem (Setup from the map, rejecting unknown camp kinds; first spawn and respawn after the last member dies; east camps mirror their layout; per-minute growth; bounties). UnitBrain gains Home, Group, Mode (Idle/Fighting/Returning), CalmSinceTick (hashed). Ai/MonsterSystem: peaceful until hurt, whole camp attacks the most recent attacker within 2 s and sticks to it, leash 8 m from home (target 12 m), invulnerable walk home, full heal and calm on arrival, next attacker or home when the target dies. Blueprint glossary aligned with the camps the map uses. Tests: content errors, unknown camp kind, spawn time and point-symmetric layout, respawn timing (and none while members live), growth, peaceful then camp-wide aggro, leash reset (no damage while returning, full health, calm), sticky target then next attacker then home, Claimant gets gold and XP, determinism, 0 bytes. One first-run failure was my test (it expected the boar to switch to the latest attacker; it sticks by design, now documented). Mutations: a huge leash fails the reset test; per-monster aggro fails the camp-wide test (a first mutation attempt did not compile because of an unreachable-code error, so it was redone). 434 tests passed.
- 2026-12-20 M3 Jungle (b), the Gaoler: monster.gaoler (radius 1.6, 5500 +140/min health, 110 +4/min damage, 300 gold, 500 xp, siegeSeconds 180) as camp hollow.gaoler; the catalogue's "gaoler" block (camp, firstSpawn 480, respawn 300, validated) turns each map Gaoler objective into a camp (gaoler.0, gaoler.1), so spawning, leash and reset reuse the jungle code. Unit.SiegeBountyTicks (hashed) is paid in EconomySystem to the killer's team via World.GrantSiege (per-team SiegeUntilTick, hashed, never shortened). CombatService multiplies a besieging team's Levy damage to structures by SiegeStructureMultiplier = 2. Tests: content errors, both pits at 8:00 on walkable ground with 8-minute growth, 5-minute respawn per pit, siege for the killer's team only and none for a killer-less kill, inclusive end tick, ×2 for Levies only against structures only and only for the besieging team, back to ×1 afterwards. Mutations (all caught): siege for every source, no siege bounty paid, siege lasting 30 ticks too long. Gap: no test proves the siege state is hashed (tests cannot set it without killing the Gaoler, and any step changes the hash anyway); checked by reading StateHasher. 438 tests passed.
- 2026-12-20 M3 Crown (a): task split into (a) the crown and (b) the aura. content/objectives/crown.json + Objectives/CrownRules (strict); Objectives/CrownState (status Absent/OnGround/Carried, position, carrier, holder; hashed) in World.Crown; Objectives/CrownSystem (Economy phase, after kills, before vision). New CommandType.Claim (appended, so existing values keep their numbers) and OrderType.Claim; Movement walks a claimer to 90% of claim range; Unit.ClaimStartTick (hashed). The channel breaks on enemy or monster damage, stun, silence, knock-up, displacement or a new order. The carrier gets a -10% move speed modifier from the crown's own source, removed on drop. VisionSystem marks the carrier visible to both teams. Tests: content errors, appears on the tick of 20:00 (Claim refused before), dais walkable, Claimants only, map without crown is an error, walk in + exactly 3 s channel + slowed, damage / stun / new order each break it and a clean channel still works, carrier seen through fog, crown drops where the carrier died and the enemy can take it, determinism, 0 bytes. First run: 1 failure, a malformed map JSON in my own test. Mutations (all caught): no damage break, off-by-one channel, slow kept after the drop, no fog override, stun ignored. Design choices logged in BLUEPRINT (re-pickup needs the full channel; same-tick ties go to the lower slot). 445 tests passed.
- 2026-12-20 M3 Crown (b): aura numbers in crown.json (auraClaimantPower 0.10, auraLevyMoveSpeed 0.15, validated); CrownSystem adds and removes the aura once per unit with its own modifier source, tracked by Unit.HasCrownAura (hashed). Test: wearer and a far-away ally +10% AD/AP, ally Levy +15% speed, other expendables and the enemy unchanged, the dead lose it and get it back once on respawn, all of it ends when the wearer dies. Mutations (all caught): flag never set (stacking every tick), the dead keep it, every team gets it. 446 tests passed.
