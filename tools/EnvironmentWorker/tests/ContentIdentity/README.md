# Worker revision2 identity contract

Build `ContentIdentityProbe.csproj` with `-p:BuildProjectReferences=false` after the approved worker/core build. Run the probe with a new fixture directory, a normal profile, the preserved revision1 catalog, an output JSON path and the approved engine SHA-256.

The fixture loads the actual worker assembly. A tiny three-file Content tree tests matching hashes, added/deleted/changed game files, build/Git exclusions and the explicit-path rule. Negative cases call the actual worker and inspect its private `game` field to prove rejection happens before `GameServerLauncher` creates a game. The revision1 behavior remains unchanged.

The positive case validates the loader contract without initializing a game. Its cloned catalog is explicitly marked as a loader fixture and is never published as accepted delivery content. Full normal-profile startup and replay are tested separately by `tests/delivery_probe.py` after real family acceptance produces the final catalog.
