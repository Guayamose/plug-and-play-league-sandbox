# Plug & Play League Sandbox

**by Guayamose**

A League of Legends 4.20 research environment for machine learning agents. Derived from [LeagueSandbox/GameServer](https://github.com/LeagueSandbox/GameServer), with its history, credits, and licenses preserved.

The supported scope covers **15 champions, ten actors, and an accepted catalog of 74 items**. The Python API runs the real engine without a graphical client and provides `reset`, `step`, `observe`, and `close`. Each actor receives its own fog-filtered observations, and each reset starts a new process. Researchers supply their models, learning algorithms, and rewards.

Release `v0.1.0` includes a source build with a pinned SDK, artifact identities, and bounded runtime validation. A clean recursive clone from GitHub was compiled and passed six short episodes and two replay prefixes. [New validation results](docs/training-release-420.md#registro-de-resultados) and [historical R5 evidence](ENTORNO_BASELINE.md) identify their respective runtimes and test scope.

## What this fork adds

Plug & Play League Sandbox extends and repairs the original project to provide a more complete and more faithful implementation of LoL 4.20 within the selected scope. The work combines gameplay improvements, a research interface, functional tests, and a reproducible delivery.

| Area | Contributions integrated into this fork |
| --- | --- |
| Champions | Fifteen developed, adapted, and repaired kits, three per role, with passives, Q/W/E/R, and tested interactions. Examples include Ezreal W's projectile and impacts, Janna Q's charge and recast, and passive and lifecycle fixes across the selected roster. |
| Combat and progression | Damage and resistance calculations, shields, healing, crowd control, impacts, cancellations, assists, and skill upgrades. Validation before resource consumption and preservation of skill points after rejected upgrades. |
| World and objectives | Extended and repaired turret, minion, and camp aggro; Scuttle Crab; Smite and camp rewards; Dragon and Baron combat; and objective rules. |
| Items and vision | An accepted catalog of 74 purchase IDs, with recipe, inventory, exclusive-group, and other constraints; vision, jungle, and support-economy items; and visibility and stealth fixes. |
| Headless research | A Python API controlling ten actors in fixed 50 ms ticks, actor-specific fog-filtered observations, and separate flags for match completion, time limits, and invalid episodes. |
| Isolation and reproducibility | A fresh process per episode, seeds, traces, process cleanup, engine and data hash checks, reproducible compilation, and verification from a clean public clone. |

The starting point is [LeagueSandbox/GameServer at `b37c7548`](https://github.com/LeagueSandbox/GameServer/tree/b37c75483abf66048af7c914e7fab700efaa5e21). The engine, protocol, map, navigation, and base systems are inherited. Mana costs, cooldowns, and minion spawning already existed; enabling them was configuration. Contributions include local implementation and code integrated and adapted from Jorge/LeagueServer and Chronobreak, with attribution and component licenses preserved.

### Code expansion in v0.1.0

The comparison below uses the original revision and `7930ef16` (`v0.1.0`), counting physical C# lines in the engine/server and gameplay scripts:

| Area | Original | v0.1.0 | Net increase |
| --- | ---: | ---: | ---: |
| Champion, item, and rule scripts | 16,543 | 24,870 | +8,327 (+50.3%) |
| Engine and server | 39,780 | 41,588 | +1,808 (+4.5%) |
| **Total** | **56,323** | **66,458** | **+10,135 (+18.0%)** |

The diff contains **12,398 inserted lines and 2,263 deleted lines** across **249 C# files: 143 new and 106 modified**. Approximately 20,700 additional lines of support code cover the API, execution, tests, validators, build tooling, and other utilities. Counts include comments, blank lines, and adapted code. They measure code size rather than a percentage of functional completeness. JSON data and evidence are reported separately in the [measurement record](docs/baseline/contribution-stats-420.json).

### Evidence and scope

The historical R5 suites record **1,980 champion checks across 170 test worlds**, shared-system tests, and one legal match completed by Nexus destruction. The source-built delivery passed **223 engine tests, 23 API contract tests, and six validation-harness unit tests**; the public clone passed six short episodes and two replay prefixes. [R5 evidence](docs/baseline/runtime-r5.json) and [public-build verification](docs/baseline/public-clone-420.json) identify their binaries and checks separately.

Historical uncertainties and inherited warnings remain documented. Other projects have broader structural script coverage, and RL interfaces and 5v5 experiments have public precedents. This fork contributes a tested integration for the selected scope. The [contribution details](docs/CONTRIBUTIONS.md) explain the changes, provenance, and validation limits; the [alternative-project research](docs/REUSE_RESEARCH.md) records the specific revisions examined.

<a id="inicio-rápido-en-windows"></a>

## Quick start on Windows

Install Git, **.NET SDK 6.0.428**, **Python 3.9 or later**, and **PowerShell 7**. Open `pwsh` and run:

```powershell
git -c core.longpaths=true -c core.autocrlf=true clone --recurse-submodules https://github.com/Guayamose/plug-and-play-league-sandbox.git
Set-Location plug-and-play-league-sandbox
dotnet --version
python --version
./tools/Release/Build-TrainingRuntime.ps1 -DotnetPath (Get-Command dotnet).Source
python tools/TrainingEnvironment/run.py --runtime-dir artifacts/training-runtime --seed 420 --steps 10 --ticks 20
```

`dotnet --version` must report `6.0.428`; `global.json` pins that SDK. The recursive clone fetches [Guayamose/plug-and-play-league-sandbox-data](https://github.com/Guayamose/plug-and-play-league-sandbox-data) and LeaguePackets. The Git options preserve Content bytes and support long paths without changing global settings. The build restores NuGet packages and requires a new output directory; packages must be available online or in an existing cache.

From the repository root, save this example as `example.py` and run `python example.py`:

```python
from tools.TrainingEnvironment import LocalEnvironment

env = LocalEnvironment(runtime_dir="artifacts/training-runtime")
try:
    response = env.reset(seed=420)
    response = env.step([
        {"clientId": 0, "type": "move", "position": {"x": 3500, "y": 3500}},
        {"clientId": 5, "type": "noop"},
    ], ticks=20)
    print(response["status"])
finally:
    env.close()
```

Simulation advances only through `step`: each tick represents 50 ms, and each call accepts 1–200 ticks. The default episode limit is 60 simulated minutes. Check the separate `terminated`, `truncated`, and `invalid` flags before continuing an episode. Reward design belongs to the experiment.

To run the bounded validation against the compiled runtime:

```powershell
python tools/TrainingValidation/run_validation.py --dotnet (Get-Command dotnet).Source --pwsh (Get-Command pwsh).Source --runtime-dir artifacts/training-runtime --run-root artifacts/training-validation/runs --output artifacts/training-validation/summary.json
```

The harness runs six episodes of 30 simulated seconds, compares a same-seed replay prefix, and records throughput, observed memory, and process cleanup. Exit code 0 means its checks passed. These episodes do not run to Nexus destruction. See the [release guide](docs/training-release-420.md) for setup, comparing builds, and interpreting results.

<a id="documentación-del-fork"></a>

## Fork documentation

- [Contributions, gameplay changes, and comparison with upstream](docs/CONTRIBUTIONS.md)
- [Scope, versions, and baseline status](ENTORNO_BASELINE.md)
- [Environment protocol](docs/ENVIRONMENT_API.md)
- [Native manual client](docs/manual-native-420.md)
- [Checking out the validated Content bytes](docs/validated-checkout-420.md)
- [Runtime build](tools/Release/README.md)
- [Headless Python API](tools/TrainingEnvironment/README.md)
- [Headless 5v5 performance, storage and replay checks](docs/HEADLESS_PERFORMANCE.md)
- [50 ms decisions and CPU inference measurements for ten players](docs/DECISION_LATENCY.md)
- [Bounded validation and measurements](tools/TrainingValidation/README.md)

The repository preserves the original project's [AGPL v3 license](LICENSE) and component notices and licenses. The optional native manual client is documented as an inspection tool. Riot's graphical client is not distributed in this repository.

<a id="documentación-original-de-league-sandbox"></a>

## Original League Sandbox documentation
# League Sandbox Game Server

**This repository is now closed to further contributions**

Message from [@MythicManiac](https://github.com/MythicManiac)

[(You can find the old readme here)](README-old.md)

## What happened?

On August 9th 2022, **Riot Games issued a cease & desist** to me personally,
demanding that this GitHub repository and the associated Discord server to be
taken down on the basis of them supposedly infringing Riot's copyright. I have
no reason to believe the repository is violating Riot's copyright rights, and
I’m not operating and haven’t operated a private League of Legends server. While
I'm glad to help protect Riot's copyright rights, it’s not clear to me what
rights they think have been violated and what they think my role might have been
in that regard. I’m also a huge advocate of Open Source and GitHub
collaboration. I informed them regarding all of this.

**Like any content creator, Riot has every right to enforce its copyrights.**
Even though their demand letter was vague, I think it was sent out in good
faith. It would be a different matter if Riot was sending out false claims and
abusing the legal system for their gain, but I don't believe that to be the case
here. In any event, it looks like they had a simple misconception about the
extent of my involvement with this project.

## What's next?

Legal allegations aside, this incident has had me re-think my involvement with
the project. Given that I haven't been an active participant since 2018,
it doesn't feel right for me to retain administrator permissions in the main
fork of the project.

Likewise it's in the spirit of open source for maintainers to change over time,
and I believe that's long overdue in this case. In fact you could say the
maintainer already changed in 2018, I just didn't transfer them my admin
credentials.

Based on these reasons, and in light of Riot's wishes, **I've decided the best
course of action is to archive this project**, closing it to further
contributions.

I believe archival to be a good solution as that ensures any prior contributors
can still use their contributions e.g. as a part of their portfolio (something
I know older contributors have done & continue to do) while still signaling the
end of my role in its entirety.

Finally, I suggest anyone who dislikes the way copyright laws work currently to
get more politically active in favor of creative freedom, and to support
organizations such as [the EFF](https://www.eff.org/).
