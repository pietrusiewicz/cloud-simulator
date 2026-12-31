# Cloud Simulator 2.2.0 — Windows x64 release candidate

**Build date:** 31 December 2026  
**Application source:** `64ecf8c15da98a97e740e707d08d888f3aebff11`

## What's new

- Guided Demo: three original interactive infrastructure scenarios with automatic playback, pause, speed controls, seeking and recovery validation.
- NOC / Monitoring Lab: simulated monitoring, host/alert/metric views and two incidents (web backend / full filesystem; MongoDB / high latency). Diagnose, acknowledge, mitigate and verify. No external monitoring or database instance is required.
- Existing projects remain independent of the demonstration and monitoring models. Handover notes are written manually by the user; no Wiki export.
- Full installer includes the CLI and update helper. The simulation does not send real requests or incur cloud charges.

## Validation

- Built from the exact application source with the existing .NET Framework 4.8/Mono build, regenerated ARM64 guest and the previously generated seed media.
- Offline OCI integration tests passed: navigation, guided playback and all three scenarios, both monitoring incidents, local VM boot/QMP, infrastructure, persistence, CLI, cost, load and exports.
- Installer archive check and offline extraction/checksums for all 125 pinned QEMU runtime files passed.
- Native Windows 11: both model self-tests and CLI status/preview/apply/compare passed. Example source file and the previous installed executable remained byte-identical.
- Native Windows 11 Sandbox with networking disabled: installation into a fresh application directory using the verified compatible runtime, payload hashes, uninstall registration, Start Menu shortcut, both self-tests, the actual installed WinForms guided and monitoring UI checks, and an isolated CLI plan passed.
- Native GUI checks used an isolated small Sandbox viewport. Physical-device DPI/scaling across multiple resolutions, the first online QEMU download, automatic signed update/restart, and WHPX on the user's actual device were not verified in this run.

## Installer integrity

`CloudSimulator-Setup-2.2.0-x64.exe`

SHA-256: `1aeb701ddf219887fc11b364407290c57120969a663f6a21e3df7ba274f6c460`

`CloudSimulator.exe`

SHA-256: `0ac6d30125f6ddee7ec675fd9ad2604bd96c97cb94198e72eac3de1a2f50c4d7`

The installer is not Authenticode-signed. It can reuse a compatible local QEMU runtime; otherwise it downloads and verifies the pinned files. Back up the entire `%LOCALAPPDATA%\CloudSimulator` data folder before upgrading. Keep the existing release and update feed unchanged until the maintainer approves publishing and separately prepares the signed automatic update package.

See [Windows 2.2 guide](WINDOWS-2.2.md) for installation and usage.
