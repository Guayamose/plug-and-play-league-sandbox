# Manual 4.20 Low Integrity helper

This separate net6.0 helper launches only the pinned game executable inside the new fixed `C:\Users\Rafa Pradillo\Desktop\lol_bots\Client-4.20` tree. It never runs the Riot updater/launcher. It uses a restricted copy of its own primary token with privileges removed and integrity SID `S-1-16-4096`; there is no elevation, alternate-credential, or normal-token fallback.

Invocation: `dotnet ManualLowIntegrity.dll launch --request <absolute-request.json> --state <new-state.json>`.

Request fields are `clientRoot`, `exe`, `cwd`, `expectedSha256`, `args` (array), and `environment` (dictionary). The supplied environment replaces the inherited environment. Required APPDATA, LOCALAPPDATA, TEMP, TMP, USERPROFILE, PROGRAMDATA and ALLUSERSPROFILE paths must stay under the new `ManualPlay-4.20\ClientData` tree. SystemRoot is required. Request/state files must stay outside the writable client/data trees, normally in the medium-integrity `ManualPlay-4.20\ServerRuns` directory. Paths are absolute, bounded to the owned directories, and rejected if an existing ancestor is a reparse point.

The child starts suspended. The helper assigns a private job with kill-on-close and an active-process limit of one, verifies child token integrity RID 4096, atomically publishes the state file, and resumes the primary thread. The state contains childPid (also processId), helperProcessId, integrityRid, lowIntegrity, childProcessRestricted, jobActiveProcessLimit and executable SHA256. The helper remains alive until the game exits; killing the helper closes its job and ends the game. A separate `.exit.json` records its exit code. The child process creation policy also denies new child processes. Failure at any native setup step aborts; failure before resume terminates the suspended child.

Only the newly created client tree and ClientData tree receive inheritable Low mandatory labels. Their parent directories, server runtime, source, SDK, request files, and server state stay Medium. `icacls <exact-new-owned-directory> /setintegritylevel '(OI)(CI)L' /T /Q` sets the label; all existing descendants must be checked for reparse points first. No label changes are made to shared ancestors or any existing game installation.

Windows Mandatory Integrity Control prevents writes from Low processes to normal Medium objects by default. It does not prevent reads, provide a separate user account or registry hive, or make this a complete sandbox. GUI calls and networking remain available. The process creation mitigation is additional containment; Microsoft notes that it is not a standalone security boundary if privileged process handles remain accessible.

`Test-LowIntegrity.ps1` builds only this helper and the tiny owned probe, creates fresh Low/Medium dummy folders under the owned work directory, and launches the probe with the same token/job/mitigation flow. The probe must write its Low folder, receive access denied writing the dummy Medium folder, receive child-creation denial, and create/destroy an ordinary Win32 window. It never reads or writes a real game installation, existing AppData, or registry. The 2026-12-02 actual test passed with child RID4096 and exit 0.

Primary Microsoft documentation:

- [Mandatory Integrity Control](https://learn.microsoft.com/en-us/windows/win32/secauthz/mandatory-integrity-control)
- [CreateRestrictedToken](https://learn.microsoft.com/en-us/windows/win32/api/securitybaseapi/nf-securitybaseapi-createrestrictedtoken)
- [CreateProcessAsUserW](https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-createprocessasuserw)
- [UpdateProcThreadAttribute / child process policy](https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-updateprocthreadattribute)
- [Job limits](https://learn.microsoft.com/en-us/windows/win32/api/winnt/ns-winnt-jobobject_basic_limit_information)
- [icacls mandatory labels](https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/icacls)
