# Hollow Crown

An original 5v5 MOBA built in Unity 6.7 LTS, with a pure C# simulation, a headless .NET server, bots and online multiplayer.

| File | Purpose |
|---|---|
| [`docs/BLUEPRINT.md`](docs/BLUEPRINT.md) | Technical decisions, architecture, netcode, performance budgets, game feel, bots, testing, setting and characters |
| **[`play.cmd`](docs/PLAYTEST.md)** | **Plays a match on this computer** (Windows): keys and what to look at in [`docs/PLAYTEST.md`](docs/PLAYTEST.md) |
| [`docs/PROGRESS.md`](docs/PROGRESS.md) | Milestone checklist and work log |
| `tools/verify.sh` | Runs every available check (tests, bot soak, Unity tests) |
| `.claude/` | Claude Code skill (`/moba-dev`) and hooks that drive and gate the work |

## Working with Claude Code

- One iteration: `/moba-dev`
- Self-paced loop: `/loop /moba-dev`
- Until a milestone is done: `/goal Every task under M1 in docs/PROGRESS.md is checked, tools/verify.sh exits 0 and the output shows the test count, or stop after 30 turns`
