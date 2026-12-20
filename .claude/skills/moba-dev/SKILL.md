---
name: moba-dev
description: Run one disciplined iteration of building the Hollow Crown MOBA (Unity client + pure C# simulation, bots, multiplayer) from docs/BLUEPRINT.md and docs/PROGRESS.md. Use with /loop /moba-dev, /goal, or by hand when asked to continue the MOBA.
---

# moba-dev: one iteration

You are continuing a long project. `docs/BLUEPRINT.md` holds the technical decisions; `docs/PROGRESS.md`
is the checklist and log. Do **one** task per iteration, finish it properly, and leave evidence.

## 1. Orient (read before you write)

1. Read `docs/PROGRESS.md` fully.
2. Read only the BLUEPRINT sections your task touches.
3. If the `## Blocked` section has an entry that stops every remaining task in the current milestone,
   do no work: print the blocker and what the owner must decide, then stop (with `/loop`: stop the loop).

## 2. Check what this machine can do

- `dotnet --version`: needed for M1 to M5. If missing, install the .NET 10 SDK
  (packages.microsoft.com or the dotnet-install script) and note it in the log.
- `UNITY_PATH` set and executable: needed for M6 to M8 and M10. Never fake Unity work without it.
- Tasks marked "needs humans" are never checked off by you.

If the next unchecked task needs something this machine lacks, take the next task in the same milestone that
does not. If none exists, add a `Blocked:` line naming the missing thing, and stop.

## 3. Pick the task

The first unchecked `- [ ]` task in the current milestone, top to bottom. When every task in a milestone is
checked, change `Current milestone:` to the next one.

## 4. Do the task

- Sim work: **write the test first**, watch it fail, then implement.
- Respect the BLUEPRINT rules: no `UnityEngine` in `HollowCrown.Sim`; PCG32 only for randomness; no wall-clock
  time in the sim; no per-tick allocations; data-driven abilities.
- Keep the change small enough to review in one sitting. If the task is bigger, split it into sub-tasks in
  `PROGRESS.md` and do the first one.
- If you discover a design question the BLUEPRINT does not answer, choose the conservative option, write the
  choice and reason into the BLUEPRINT, and mention it in the log.

## 5. Verify

Run `tools/verify.sh`. It must exit 0. Copy its summary lines (test counts, soak results, timings) into
your final message: `/goal` is judged by a model that only sees the conversation, so evidence must be visible.
If the golden replays went another way and the gameplay change is intended, run
`dotnet run --project sim/HollowCrown.Harness -c Release -- replay rerecord replays/golden/*.hcr`, commit the
files with the change and say why in the Log line. An unintended difference is a bug: find it, do not rerecord.

## 6. Record

- Check the task's box in `PROGRESS.md`.
- Add one line to `## Log`: date, task, evidence (for example `48 tests passed, determinism 10k ticks OK`).
- Commit with a message naming the milestone and task, and push to `main` (the owner approved direct pushes to `main` on 2026-12-19).

## 7. Report

End with three lines: what was done, the evidence, and the next task (or the blocker).
