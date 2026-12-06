# SummonersRemaining

Functional checks for the 4.20 Cleanse, Clairvoyance and Teleport scripts. Each
case starts one real server world in a fresh process. It uses normal spell
handlers, mana and cooldown settings. It does not implement a trainer, algorithm
or reward system.

Build with the coordinated runtime already present:

```powershell
dotnet build tools/SharedContentTests/SummonersRemaining/SummonersRemaining.csproj -c Release --no-dependencies
```

Run each entry in `cases.json` in a separate process, with separate result files
and an available port. The configuration needs two blue and three purple players
and a content package containing the scripts. Arguments:

```text
SummonersRemaining <config.json> <result.json> [port] [case]
```

The JSON contains numeric observations, individual checks, engine errors and
exceptions, and SHA256 hashes of the loaded runtime and harness. A failed check
or exception returns a nonzero exit code. The 38 cases contain 207 checks.

Fixture setup fixes stats/positions, disables autonomous lane spawning and AI,
and uses invariant culture. Target death fixtures set death state before invoking
the real lifecycle: they do not claim to demonstrate legal damage through
Teleport invulnerability. Arrival checks include the engine's terrain projection;
historical landing geometry and client visual parity remain uncertified.

See `docs/SUMMONERS_4_20.md` for historical sources, limitations and QA status.
