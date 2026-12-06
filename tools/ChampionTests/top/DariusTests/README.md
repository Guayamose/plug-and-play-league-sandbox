# Darius real-world acceptance probe

Build only in the integrator's shared build window. Every invocation creates one fresh GameServerLauncher world and emits `passed_all`, per-check observed values, and `failed_checks` as JSON. Exit status is nonzero on any failed assertion/exception.

Arguments: `DariusTests.dll <config.json> <result.json> <port> [case]`.

`cases.json` lists q1..q5, w1..w5, e1..e5, r1..r3, reset, negative, passive and isolation. The config has two blue Darius and two purple Annie. All tests set explicit high health/mana, zero regeneration/resistance and 150 AD for repeatable preparation. Spell.Cast and autoattack casts resolve through the real game. No damage script is called directly. The isolation case directly deactivates the live bleed buff only to exercise a dispel lifecycle path.

E tests measure the installed percentage modifier and resulting actual autoattack mitigation against 100 armor. Ability mana and configured cooldown rank tables are checked separately from remaining cooldown. Main integration owns runtime script-compilation diagnostics and common engine/API failures.

Historical certainty differs from test certainty: passing a numeric test proves implemented behavior, not exact 4.20 fidelity. The passive level table and R recast mana cost now have an independent primary patch-note chain in historical-evidence.json. Bleed pulse cadence/refresh phase and the R cooldown anchor remain unresolved in docs/champions/top-darius.md; no test certifies either. Exact client visuals remain untested.

Official rank-table evidence is archived as darius-4.20.1.source.json; source-manifest.json records its URL and SHA-256.
Previous snapshot acceptance: 22/22 cases and 111/111 checks pass. Evidence: scratch/summary.json and per-case JSON/log files. Release build: zero warnings/errors; the harness engine DLL SHA-256 matches the coordinated common Release in the summary.

The final 22 processes also attach an Error/Fatal log4net appender before GameServerLauncher and assert no_script_runtime_errors; all lists are empty. Total: 89 functional assertions plus 22 logger assertions = 111 passed checks.

Final AA snapshot revalidation repeated all 22 cases: 111 checks pass, zero captured errors. Engine SHA-256: D1E5240386C3D22DCD5E00BC7EE66DE362075496DDB60705F02750B9E00C9B16. Kit source unchanged.

2026-12-02 additions: passivelevels covers the 18 literal expected base totals from Riot's archived 5.16 predecessor curve. resetmana1/2/3 cover initial and repeated100-mana casts without kill refunds, rejection at99mana,20s refresh and temporary reset at every rank. resetdeath kills the caster with a real enemy Annie Q after a real R kill and verifies the reset window survives, as extracted4.20 client metadata requires. Expected values and source hashes are in historical-evidence.json; source fixture files contain client metadata only.

Historical acceptance no longer asserts four1.25s ticks or full cooldown120s at window expiry. Both are recorded for investigation, with explicit unresolved evidence status. Existing total damage, actual casts and expiry assertions remain. Build/run the expanded cases only against a coordinated common engine build; old scratch results do not prove the revised source.

The mana-only cases prepare caster level18 to avoid a kill XP level-up adding maximum/current mana during the measurement. The first run exposed this fixture confound; failed results are preserved separately.

R2 executed2026-12-02:27 distinct scenarios,150/150 final checks (123 functional +27 Error/Fatal checks), no script runtime errors. Six owned Darius Content source hashes stayed unchanged. Engine SHA-256 E63ED50F5F2C75997B5ADABB9A5D2EB6A428AD1FAD29C0816511D96F8602DE72. SDK6 Release fixture build:0 warnings/0 errors, BuildProjectReferences=false. Evidence: scratch/R2-20261202/acceptance-summary.json. The27 initial processes and4 justified fixture retests are preserved; the manifest selects one final result per scenario and records each harness source hash. Other Content was not globally frozen. These results are bounded Darius component acceptance, with the historical cadence/cooldown-anchor limits above still open.
