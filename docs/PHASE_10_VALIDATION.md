# Phase 10 validation — QA, recovery and secure distribution

Implemented on 2026-10-19 against `IMPLEMENTATION_ROADMAP.md` and section 3 of
`ARCHITECTURE_PHASE_9_PLUS.md`.

## Implemented baseline

- `LocalNoteStore` now writes a complete temporary package, flushes it to disk, reads it back for
  validation, then atomically replaces the primary package while retaining three generations.
- Save commit markers repair a package/index split if the process stops after package replacement
  but before SQLite metadata is updated. Abandoned temporary files are removed conservatively.
- Invalid primary packages are quarantined and restored from the newest readable backup. Recovery
  is surfaced to the editor instead of silently discarding work. A corrupt SQLite index is
  quarantined and rebuilt from valid packages.
- Fault-injection tests cover interruption before replacement and after replacement. Corrupt ZIP
  recovery, schema migration, missing assets, 50-step ink undo and round-trip persistence remain in
  the executable smoke suite.
- `MathNote.UITests` uses FlaUI/UIA3, isolated temporary app data and stable AutomationIds. It
  exercises real startup, the editor surface, toolbar commands and the modal Settings workflow.
- `MathNote.PerformanceTests` records repeatable p50/p95 materialization and document-delta timings,
  a 10,000-stroke memory estimate and process working-set evidence. Hosted CI is a correctness gate;
  machine-to-machine regression claims belong only to the dedicated hardware profile.
- `MathNote.Update` provides strict SemVer ordering, RFC-8785-compatible canonicalization for the
  constrained manifest schema, detached Ed25519 verification, stable/prerelease channel handling,
  anti-downgrade rules, case-ambiguous JSON rejection, key revocation, bounded `.partial`
  downloads, exact size/SHA-256 checks, WinTrust Authenticode verification and a persisted update
  state machine. Cancelled/interrupted downloads are removed or restarted cleanly; a verified
  installer survives restart and cannot be launched twice from stale state.
- Settings exposes a human-readable update flow. Unconfigured developer builds explicitly disable
  secure checking. Release builds accept a pinned public key only at compile time; installation
  remains a separate, explicit user-consent action.
- `Directory.Build.props` is the single product-version source. CI validates tag parity, builds the
  portable app and installer, runs UI/recovery/performance gates, optionally signs binaries,
  creates checksums, a CycloneDX SBOM and detached update metadata, then refuses to overwrite an
  existing tagged release. Release metadata selects only artifacts matching the requested version
  and runtime, so a stale installer from an older build cannot leak into a new checksum inventory.
- Installer verification covers silent clean install, startup and uninstall while preserving a
  user-data sentinel. App and installer signing are conditional on protected GitHub secrets.
- The local release-candidate rehearsal produced the self-contained portable application, the
  versioned Inno installer, SHA-256 inventory and CycloneDX SBOM; UI automation passed on both the
  published executable and the silently installed copy.

## Commands executed locally

```powershell
dotnet restore MathNote.slnx --ignore-failed-sources
dotnet build MathNote.slnx -c Release --no-restore
dotnet tests/MathNote.SmokeTests/bin/Release/net10.0-windows10.0.19041.0/MathNote.SmokeTests.dll
tests/MathNote.PerformanceTests/bin/Release/net10.0-windows10.0.19041.0/MathNote.PerformanceTests.exe
tests/MathNote.UITests/bin/Release/net10.0-windows10.0.19041.0/MathNote.UITests.exe <MathNote.exe>
scripts/publish.ps1 -SkipBuild
scripts/test-installer.ps1 -Installer <MathNote_Setup_version.exe>
```

## External release gate

The repository cannot manufacture a trusted publisher identity. A release is **not signed** and
must not be called SmartScreen-ready until the protected GitHub environment contains:

- `WINDOWS_CERTIFICATE_BASE64` and `WINDOWS_CERTIFICATE_PASSWORD` for a trusted Authenticode PFX;
- `UPDATE_KEY_ID`, `UPDATE_PUBLIC_KEY_BASE64` and `MATHNOTE_UPDATE_PRIVATE_KEY` for the detached
  Ed25519 update manifest;
- successful public download/install verification on the supported Windows matrix.

Without those values CI produces an explicit `UNSIGNED-LIMITATION.txt`; the app does not weaken
verification or silently accept an unsigned updater payload.
