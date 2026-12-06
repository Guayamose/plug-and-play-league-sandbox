# Ezreal 4.20 functional probe

Build the common server in Release first, then build this executable with `-c Release --no-dependencies` in the coordinated build window. It takes `<config.json> <results.json> <port> [case]`, runs one fresh server world per process, and exits nonzero on failure. Cases are listed in `cases.json`; never combine multiple Game instances in one process.

The fixture config supplies four Ezreals, no runes/masteries, enabled mana/cooldowns, and disabled wave spawns. It isolates health, defenses, AD and AP to make damage assertions exact while using real spell casts, simulation ticks, missiles and listeners. The `r` case spawns nine real minions to exercise penetration and the 30% floor. The `ranks` case checks damage and mana at every Q/W/E/R rank.

First verified snapshot: 9/9 cases and 128/128 checks passed, with no log4net errors. Evidence lives in the research workspace `work/league-sandbox/adc-tests/ezreal`, including a summary recording the compiled core hash. See `docs/champions/adc.md` for formulas, donor provenance, historical uncertainty and integration gaps.
