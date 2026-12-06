# Validated 4.20 checkout policy

This local baseline preserves the existing source and evidence bytes. Its Content
identity covers 6,304 source files: 386 files in LeagueSandbox-Scripts and 5,918
files in the LeagueSandbox-Default submodule. Ignored build output is outside that
identity. The baseline author must verify a fresh materialization against the
recorded Content fingerprint before accepting the baseline commit.

## Root repository attributes

The root `.gitattributes` records the existing endings of all 386 Scripts files:

- 236 files use CRLF, covered by `Content/LeagueSandbox-Scripts/** text eol=crlf`.
- 91 exact-path exceptions use `text eol=lf`.
- 59 exact-path exceptions have mixed endings and use `-text`.

The exact-path exceptions are Git double-quoted paths, including the path with a
space. Git may normalize the text blobs stored in its index; checkout restores
the declared LF or CRLF endings. Mixed-ending files bypass normalization so that
their original mixture survives. Do not run blanket line-ending conversion or
renormalization on this frozen Content snapshot.

`tools/** -text` and `docs/** -text` preserve evidence, fixtures, hashes and source
archives as raw bytes. These rules also apply to code in those directories.

## Default submodule checkout

LeagueSandbox-Default has 5,907 CRLF text files and 11 binary files. It has no
`.gitattributes` of its own. Root attributes do not govern files inside a Git
submodule. No attributes file is added inside Default because that would change
the frozen Content file set.

Use `core.autocrlf=true` for the clone and recursive submodule checkout, matching
the environment in which this Content snapshot was recorded. This invocation
sets the option only for the command; it does not change global Git settings:

```powershell
git -c core.longpaths=true -c core.autocrlf=true clone --recurse-submodules "<baseline repository>" "<new directory>"
```

All recorded submodule commits must be reachable through the configured submodule
URLs. An unpublished local submodule commit will need its corresponding local
repository as a source during submodule initialization; the public upstream URL
will not contain that commit. Keep the local root and submodule repositories
available together, or preserve their complete object stores in the local backup.
If a later operation recreates Default files, pass `-c core.autocrlf=true` to that
operation as well. A checkout using different submodule line-ending settings has
not been validated against this byte identity.

## Acceptance checks

Verify the complete staged root tree and the recorded submodule trees in a
separate directory, without resetting or checking out files over the current
Content. Confirm all 6,304 Content paths and their raw bytes reproduce the
recorded fingerprint. Compare the materialized files with the original snapshot,
including the 91 LF files, 59 mixed files, and Default binaries. Record the full
fingerprint and exact root and submodule commits in the baseline acceptance
record. Git status alone does not establish raw-byte equality because Git's text
filters may hide line-ending differences.

En Windows, los nombres largos de algunas pruebas requieren core.longpaths=true para Git. Puede pasarse por comando; no hace falta cambiar el registro ni la configuración global. La verificación local de extracción usa esa opción.
