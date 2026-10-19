# MathNote release checklist

## Quality and data safety

- [ ] Clean checkout restores and builds with zero warnings.
- [ ] Smoke, UI automation and performance correctness gates pass.
- [ ] Corrupt-package and interrupted-save recovery tests pass.
- [ ] Previous stable `.mathnote` fixtures open and resave without data loss.
- [ ] Physical pen/touchpad/display matrix is completed.
- [ ] PDF import/export quality and clipboard paths are manually checked.

## Security and privacy

- [ ] Dependency/SBOM inventory reviewed; third-party notices are current.
- [ ] No secrets, real notebooks, temp packages or signing certificates are in artifacts.
- [ ] Privacy impact remains offline-by-default; update checks are user initiated/configured.
- [ ] Manifest Ed25519 signature, SHA-256 and Authenticode all verify.
- [ ] Certificate timestamp is present and the signing certificate is not expired/revoked.

## Packaging

- [ ] Tag exactly matches `Directory.Build.props` (`v<MathNoteVersion>`).
- [ ] Executable, installer, portable archive and manifest report the same version.
- [ ] Clean install, previous-version upgrade, installed startup and uninstall pass.
- [ ] Uninstall leaves notebooks, backups and UI settings intact.
- [ ] Portable archive starts on a clean supported Windows machine.
- [ ] SHA-256 file and CycloneDX SBOM accompany the installer and portable archive.
- [ ] Unsigned builds contain the limitation notice and are not called SmartScreen-ready.

## Publication and recovery

- [ ] Release notes explain migrations, known limitations and recovery behavior.
- [ ] Stable/prerelease channel is correct and no downgrade is offered.
- [ ] Public assets are downloaded again and their hashes/signatures are verified.
- [ ] Existing tag/release was not moved or overwritten.
- [ ] Update cancellation, failed installer and restart recovery were checked.
