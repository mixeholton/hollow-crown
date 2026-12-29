# What a frame costs

The budgets are in [`BLUEPRINT.md`](BLUEPRINT.md) §4. This page says how they are measured and what came out.

## Measuring

```
bash tools/play.sh --measure              # 2560 x 1440
bash tools/play.sh --measure 1920x1080
```

No window and no sound; about a minute. The server plays a fight that never ends (`HollowCrown.Server --fight`,
`Sim/Setup/TeamFight.cs`): ten Claimants of level 18 with 20,000 gold spent, hard bots on nine of them, face to face in the
middle of the map, up to 24 Levies a side. Whoever falls stands again at once, and every 8 seconds all abilities are ready.
The game (the same build as is played) draws the world and the panel into textures of that size and waits for the graphics
card after every frame (`FrameMeasure`, `FrameCosts`). The report is `playtests/*.costs.txt`: from the scene's first frame to
the match, then the 16 seconds from the start of the match, in which everything is seen for the first time, then 24 seconds
of the fight; each with the slowest frames, what they went to, and the managed memory each part takes.

**A frame here is longer than in play:** the main thread and the graphics card take turns, where in a window they work side
by side. Compare main thread (all but `graphics`) and `graphics` with the budget each on its own.

It ends with every budget and whether it held, and fails (exit 1) when one is broken: `BUDGETS: FAIL`. Tried at 7680 x 4320,
which this card cannot do, it fails as it should. Run it after any change to what is drawn. It is not part of `verify.sh`: it
needs the graphics card, and there is no build server with one, nor a Unity licence for one.

## Baseline, 25 December 2026

NVIDIA GeForce GTX 1650 (4 GB), Intel i5-12400F, quality Ultra, commit of the same day. 62.6 units on the map's screen or near it.

| In the fight | Budget | 1440p | 1080p |
|---|---|---|---|
| Whole frame, one after the other: median / 95 % / 99 % / worst | 6.9 ms | 5.02 / 5.69 / 6.07 / 7.28 | 3.98 / 4.60 / 5.01 / 5.77 |
| Graphics card (and the engine's drawing thread): median / 99 % | 6.9 ms | 3.49 / 3.62 | 2.50 / 2.62 |
| Main thread, median | 6.9 ms | 1.5 | 1.5 |
| of it the game's own scripts: median | 4 ms | 0.35 | 0.34 |
| Draw calls | 1,500 | 223 | 223 |
| SetPass calls | 150 | 18.7 | 18.7 |
| Triangles | none set | 498,000 | 498,000 |
| Managed memory a frame | **0 bytes** | **113** | **91** |
| Server tick, ten bots thinking in it: median / 99 % / worst | 5 ms | 0.25 / 2.95 / **45.8** | 0.25 / 2.70 / **41.2** |

Four runs at 1440p gave medians of 5.02 to 5.05 ms.

## What it says

- **144 frames a second at 1440p hold in the fight on this card**, with room: neither side takes more than about half its time.
- **The first moments** were not held at first; see below.
- **Memory: not 0 bytes a frame, and nobody will feel it.** Measured without the measuring's own share: the game's scripts
  take 5 to 9 bytes a frame, the engine about 27. Giving back all unused memory at once takes 2.3 ms at most (28 MB stay),
  and the engine spreads even that over frames. In the 44 seconds of the fight no collection came at all. The own Claimant
  stands still in this fight; playing, a little more text is made for the player's panel.
- **The server's worst tick**, some 40 ms, is always its very first (the report says which), before .NET has compiled the
  code and before anybody has moved. 99 of 100 take under 3.3.
- **Three things planned are not built**, for what they could win is less than they cost to keep:

| Planned | What the present way costs in the fight, main thread: median, and 99 of 100 frames |
|---|---|
| Levies' movement baked into textures | 0.17 and 0.27 ms for all 63 units: Levies already move in the shader |
| Health bars in one instanced mesh | 0.04 and 0.20 ms for the whole panel's scripts; the engine's own drawing of the panel is somewhere in `rest`, 0.60 and 1.0 ms with everything else in it |
| Fog worked out on the graphics card | somewhere in `world`, 0.08 and 0.27 ms, and for the minimap in the panel's scripts |

  To look at again if a slower machine than this one breaks a budget.

## The first moments, mended the same day

What a slow frame had in it told why: as the enemy came out of the dark, three bodies were painted and three models loaded in
one frame. Now whom the match will show is known from its first snapshot (`FirstSights`: the ten Claimants, both sides'
Levies and devices, the beasts), and one a frame is made ready while everybody stands at home (`UnitViews.Prepare`). The
shaders are made ready before the game joins.

| 1440p, one after the other | Before | After (three runs) |
|---|---|---|
| Worst frame of the first 16 seconds, not counting the first | 10 to 18 ms (five runs) | 7.1 to 7.4 ms |
| Worst frame of the fight | 6.9 to 7.8 ms | 6.6 to 7.8 ms: no change |
| First frame of the scene, before the match | 363 ms (one run) | 58, 60 and 172 ms |

The scene's first frame is still long. It comes while the game loads, before anybody can press anything. The long first frame
of the match in the baseline's reports was at least in part the measuring's own, which made its textures there; it now
starts with the scene.

## The first match after an install, mended on 29 December

The first run of a fresh build had five frames of 13 to 30 ms in the first tenth of a second of the match, the second run
none. In each of them a Claimant's model was made ready, and it waited for the disk: 5 to 27 ms for one model and its clips,
against 1 to 3 once Windows has the file in its memory. It was not the shaders.

Now the game reads its data files through, 61 MB, on a thread of its own from the moment it starts (`ReadAhead`), and keeps
nothing of them. A model then takes 1 ms in the first run too, and the longest frame of the beginning was 7.5, 7.7 and 7.3 ms
in the first runs of three fresh builds. A fourth, with trial code in it, had one frame of 100 ms that was not a model and
has not been seen again. On a slow hard disk the reading may not be done before a match that begins at once.

`--measure` names the slow frames of the beginning and what was made in them.

## When collecting memory is slow

On 28 December collecting all memory at once took 8.4 to 11.1 ms in most runs, over its budget, and 2.2 in the others. On the
29th it took 1.7 to 3.5 in fifteen runs with the same game. What makes the difference is the computer, tried on purpose:

| Meanwhile | A collection | Reading 32 MB once |
|---|---|---|
| nothing | 1.7 to 3.5 ms | 1.2 to 1.8 ms |
| the other processors do sums | 2.2 to 2.6 ms | not measured |
| Windows took the game's memory pages away | 4.5 to 4.7 ms | 6.4 ms, 1.2 the second time |
| the other processors stream memory | 3.8 to 6.9 ms, once 45.7 | 25 to 39 ms |
| both | 11.0 to 12.6 ms, twice more | 41 to 78 ms |
| six other programs stream memory, for the whole run | 7.7 to 18.0 ms | 11 ms |

A collection walks through 30 MB of memory, so it waits for whoever else is at it. Which program it was on the 28th cannot be
known any more. This computer is short of memory: 2.3 GB of 16 free, 5.2 GB pressed together, when it was looked at.

So the measurement collects nine times and holds the middle one to the budget, and reads 32 MB beside each. Under 8 GB a second
the report says `THE COMPUTER WAS BUSY`: then no number of that run is worth much, for the main thread was over as well.
A collection that is slow while the reading is fast is the game's own doing.

## Not measured

- **Integrated graphics**, the 60 frames a second at 1080p on low. There is no such machine here, and no low setting yet.
- A real window: waiting for the screen, other programs, and the steadiness of frames as seen.
- Which of the fifty Claimants cost the most in this fight; it was staged with the first ten.
