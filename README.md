# Cloud Simulator

A local infrastructure lab for learning cloud networking and virtual machines without a cloud account or paid cloud services.

![Illustrative local cloud lab: Lab and Career modes with an example virtual network](docs/lab-overview.svg)

|   |   |   |
| --- | --- | --- |
| [![Lab & Career](docs/nav/lab.svg)](#what-you-can-practise) | [![Windows & Linux](docs/nav/downloads.svg)](https://pietrusiewicz.github.io/cloud-simulator/) | [![Development](docs/nav/development.svg)](#development) |

## What you can practise

- Build virtual cloud networks with subnets, instances, disks and gateways.
- Explore communication between Linux instances and the effects of route changes.
- Use **Lab** mode for free-form infrastructure experiments (Practice) or watch self-playing infrastructure episodes (Watch); **Career** mode offers guided tasks and exercises.

## Downloads

The existing [Cloud Simulator project page](https://pietrusiewicz.github.io/cloud-simulator/) contains the Windows x64 download, Linux ARM64 prototype, requirements, checksums and installation notes.

## Development

This repository now contains the application source. The Windows source is the **2.2.0 release candidate**, with the new episode library tested under Mono/QEMU and native Windows 11 model/CLI checks. The preceding build passed native Windows 11 Sandbox with a verified compatible QEMU runtime; the latest native Sandbox installer/UI check is pending. See the [release notes and validation](RELEASE-2.2.0.md). A first online runtime download, physical-display scaling and signed automatic updates remain separate checks. The Linux ARM64 desktop prototype is **0.0.1**. Existing public downloads and update endpoints remain on the project page.

| Location | Purpose |
| --- | --- |
| `windows/` | C# / .NET Framework 4.8 Windows application, updater, CLI, installer source and tests |
| `App.tsx`, `main.tsx`, `src-tauri/` | Linux desktop prototype using React, TypeScript and Tauri |
| `examples/` | Example local and simulated infrastructure plans |
| `windows/seeds/` | Source files for isolated learning-guest seed disks |
| [Source and build guide](SOURCE-GUIDE.md) | Development history and build/test prerequisites |
| [Windows 2.2 guide](WINDOWS-2.2.md) | Development candidate usage and validation status |

The source import deliberately excludes generated executables, installers, dependencies, guest disk images, runtime archives, private signing keys, application data and local test copies. Regenerate required build inputs from the provided scripts; some release and legacy-upgrade tests require previously published installer fixtures. The existing release page remains the authoritative source for public downloads.

Compiling the Windows application under Linux requires the documented Mono/.NET Framework references, Podman build environment and generated guest seed resources. Linux development starts with `npm ci --legacy-peer-deps`, `npm test` and the Tauri prerequisites documented in the source guide.

This is an independent learning tool, not affiliated with any cloud provider. Costs and workload results are estimates/simulations, not cloud invoices or measured production capacity. Third-party dependencies and guest images are obtained from their respective upstream providers; this repository does not redistribute their binaries.
