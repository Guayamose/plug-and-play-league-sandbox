# Isolated manual play, League 4.20

This add-on keeps the validated core, worker, Content and immutable capsules unchanged. It uses the native real-time network loop and waits for the real client's StartGame request. One human is configured, so startup does not wait for nine absent clients. Ezreal is the default; `-Champion` selects any of the fifteen reviewed champions. Lane minions, neutral monsters, mana costs and cooldowns remain enabled; cheats and forced start remain disabled. No pretrained opposing bots are provided.

## Runtime and catalog

`ManualPlay420.csproj` references existing validated DLLs; it never builds a core project. `Build-ManualHost.ps1` copies dependencies into a new output directory and refuses to overwrite an existing runtime. The host checks exact core SHA-256 `3AE91AEC584B9572AEAE43BFC5FC8DE091C05A6253AFD9CB8DC8AC012B9711AB` and catalog SHA-256 `A63F985F860CD50F6E4068CA5C4E2D57A745FE14E66906D8D86400AEEE19E59D`. It links the unchanged revision-2 catalog/Content identity loader.

The native packet server has a private bind-address field and no public option. This version-pinned adapter sets that new instance to loopback before opening its socket and then checks the OS UDP listener. It refuses to run unless the selected port is bound exclusively to `127.0.0.1`. Ports are limited to 63190–63199.

The host replaces exactly the single expected native BuyItem request handler with a membership guard followed by the original handler. Unsupported items are rejected before native dispatch; accepted items still use the real shop's prices, recipes, locations, slots, prerequisites and stack restrictions. Appending a handler would not veto the native handler, so that ineffective pattern is deliberately avoided. The client's original shop can still display unsupported items; their purchases are rejected with an `unsupported_item` message.

## Isolated client launch

`Start-ManualPlay.ps1` defaults to **no client launch**. `-LaunchClient` requires the exact new `Client-4.20` root, explicit game executable, SHA-256 and `ManualLowIntegrity.dll`. It never discovers installed games, reads installation settings, runs a launcher executable or falls back to a normal client token.

The low-integrity helper starts only the pinned game binary, replaces its environment with explicitly isolated directories, verifies Low integrity (RID 4096), restricts child processes and owns its process job. Launch requests, attestation, server logs and host binaries stay under the Medium-integrity manual directories. Only `Client-4.20` and `ManualPlay-4.20/ClientData` may be labeled Low. The helper's separate controlled probe verifies Low-folder writes, denial of a new Medium-folder write, child-process denial and native window creation. This is a Windows integrity boundary, not a complete filesystem/network sandbox.

Example after preparing the two Low-labeled client directories and validating the helper:

```powershell
& 'C:\Users\Rafa Pradillo\Desktop\lol_bots\GameServer\tools\ManualPlay420\Start-ManualPlay.ps1' `
  -DotnetPath 'C:\Users\Rafa Pradillo\Documents\Codex\2026-11-19\una\work\league-sandbox\dotnet-sdk\dotnet.exe' `
  -HostDll 'C:\Users\Rafa Pradillo\Documents\Codex\2026-11-19\una\work\manual-play420\host-01\ManualPlay420.dll' `
  -RunDirectory 'C:\Users\Rafa Pradillo\Desktop\lol_bots\ManualPlay-4.20\ServerRuns\gui-01' `
  -Champion Ezreal -Port 63190 -LaunchClient `
  -IsolatedClientRoot 'C:\Users\Rafa Pradillo\Desktop\lol_bots\Client-4.20' `
  -ClientExe 'C:\Users\Rafa Pradillo\Desktop\lol_bots\Client-4.20\RADS\solutions\lol_game_client_sln\releases\0.0.1.68\deploy\League of Legends.exe' `
  -ExpectedClientSha256 '402BF2B9D5F09B8DD4F20B312C533A764712F2912CC3807A10FD721638D37862' `
  -LowIntegrityHelperDll 'C:\Users\Rafa Pradillo\Documents\Codex\2026-11-19\una\work\manual-play420\low-integrity\helper\ManualLowIntegrity.dll'
```

The direct game arguments are three empty strings and the `127.0.0.1 port BlowfishKey playerId` tuple. The game working directory is its explicit isolated deploy directory. Every episode creates a new run directory and random per-session Blowfish key.

## Observation and shutdown

`ready.json` records validated identities, loopback binding and initial disconnected/not-started state. `status.json` records native client-handshake/ready state, whether the match started and the latest human gameplay snapshot. `human-telemetry.jsonl` samples only that human's position, health/mana, spell ranks/cooldowns and normal stats once per simulated second, capped at 10,000 samples. It is an observer; it does not select actions, grant levels/resources or advance time independently.

In game, Ctrl+Q learns Q using the initial skill point, right-click moves and Q casts toward the cursor. Native camera/HUD behavior is provided by the old graphical client. To stop the host:

```powershell
& 'C:\Users\Rafa Pradillo\Desktop\lol_bots\GameServer\tools\ManualPlay420\Stop-ManualPlay.ps1' `
  -RunDirectory 'C:\Users\Rafa Pradillo\Desktop\lol_bots\ManualPlay-4.20\ServerRuns\gui-01'
```

Close the isolated client window normally. The helper owns that child process/job; the server stop script never searches for or terminates other game installations.

## Validation scope

`work/manual-play420/probe-01/native-handler-probe.json` records **9/9 checks**: real shop rejection/purchase, native StartGame handler, normal resources, actual clock, spell upgrade/mana/cooldown and movement. `idle-loop-01` verifies the actual native network loop stays at time zero with no client/ready signal, then exits cleanly on `stop.request`. These checks did not launch a graphical process or complete a real client's network handshake. End-to-end graphical acceptance is separate and must use the recorded actual client process, integrity attestation, host status and gameplay telemetry.
