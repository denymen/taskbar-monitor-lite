# Performance

## Budget

At a 1 s interval with all six graphs: below 1% of one core, a few tens of MB private memory.

## Measurements

All on one 22-thread laptop, 60 s windows, percent of one core. Different sessions are not directly comparable.

| Build | Original program | Lite | Lite private memory |
| --- | --- | --- | --- |
| first version | 2.73% / 3.05% | 0.23% / 0.31% | 20 MB (second run) |
| embedded, settings window | 3.72% (heavily loaded machine) | 0.78% | 27 MB |
| with all graph options | not measured | 0.31% | 30 MB |

## Where the cost is

The `GPU Engine(*)` wildcard has hundreds of instances, so it has its own query and is collected every third
second at most. Drawing is one small bitmap per taskbar per interval.

## Rules

- No allocation per wildcard instance (names are read as spans).
- One sampling thread that sleeps; no sub-second timers.
- No window enumeration or broad event hooks.

## Measure

See the `performance-check` skill: `.claude/skills/performance-check/SKILL.md`.
