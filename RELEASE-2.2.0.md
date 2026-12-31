# Cloud Simulator 2.2.0 — Windows x64 release candidate

**Build date:** 31 December 2026  
**Application source:** `52af3c6ac5b1690d4b4d2a2daffcf21e683e312b`

## What's new

- Lab now opens to two clear modes: Practice (build, templates, monitoring incidents and local VMs) and Watch (browse a library of episodes). Lab start returns to the chooser without resetting a project or Career.
- Watch: three original infrastructure episodes with topology thumbnails, topics and nominal durations. Select an episode to autoplay; pause, seek along the timeline, select chapters, change speed or return to the episode library. Every episode uses an isolated simulation.
- NOC / Monitoring Lab: simulated monitoring, host/alert/metric views and two incidents (web backend / full filesystem; MongoDB / high latency). Diagnose, acknowledge, mitigate and verify. No external monitoring or database instance is required.
- Existing projects remain independent of the demonstration and monitoring models. Handover notes are written manually by the user; no Wiki export.
- Full installer includes the CLI and update helper. The simulation does not send real requests or incur cloud charges.

## Validation

- Built from the exact application source with the existing .NET Framework 4.8/Mono build, reused the previously verified unchanged guest and seed media.
- Offline OCI integration tests passed: Lab entry and Career gating, navigation, guided playback and all three scenarios, both monitoring incidents, local VM boot/QMP, infrastructure, persistence, CLI, cost, load and exports.
- Installer archive check and offline extraction/checksums for all 125 pinned QEMU runtime files passed.
- Native Windows 11: the exact Watch build passed both model self-tests and CLI status on an example plan; the previously installed executable remained byte-identical.
- The preceding Practice/Watch build passed native Windows 11 Sandbox installation, payload checks, WinForms Lab entry, guided and monitoring UI checks, and CLI. The new episode-library build passed the full Mono/QEMU GUI and CLI integration tests; its separate native Sandbox installer/UI run is pending.
- Earlier native GUI checks used an isolated small Sandbox viewport. Physical-device DPI/scaling across multiple resolutions, the first online QEMU download, automatic signed update/restart, and WHPX on the user's actual device were not verified in this run.

## Installer integrity

`CloudSimulator-Setup-2.2.0-x64.exe`

SHA-256: `610a657f9860753f5f24008c3b8b42c7ffd6766a10ee3d2067b64f5dbf9b27a3`

`CloudSimulator.exe`

SHA-256: `ca1d83c570d4d926ce9cb0ddb2241cdbcfb59f747ca582abf1df9efdce13bd97`

The installer is not Authenticode-signed. It can reuse a compatible local QEMU runtime; otherwise it downloads and verifies the pinned files. Back up the entire `%LOCALAPPDATA%\CloudSimulator` data folder before upgrading. Keep the existing release and update feed unchanged until the maintainer approves publishing and separately prepares the signed automatic update package.

See [Windows 2.2 guide](WINDOWS-2.2.md) for installation and usage.
