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
- **Memory:** about 105 bytes a frame, not the 0 of the budget. By part: 63 while waiting for the graphics card, which is the
  measuring's own request; 16 in the engine's drawing; 12 in the rest of the engine; 11 in all of the game's scripts.
- **The server's worst tick**, some 40 ms, is always its very first (the report says which), before .NET has compiled the
  code and before anybody has moved. 99 of 100 take under 3.3.
- **Health bars and Levies are cheap already.** All unit bodies together take 0.17 ms of scripts, the panel with its bars 0.04.
  Instancing the bars or baking the Levies' animation would win little here.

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

## Not measured

- **Integrated graphics**, the 60 frames a second at 1080p on low. There is no such machine here, and no low setting yet.
- A real window: waiting for the screen, other programs, and the steadiness of frames as seen.
- Which of the forty painted Claimants cost more than the ten standard ones in this fight.
