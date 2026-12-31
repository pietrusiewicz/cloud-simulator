# Cloud Simulator 2.2.0 · Windows x64

This is a Windows x64 release candidate. The Watch episode-library build passed integration tests under Mono/QEMU and native Windows 11 model/CLI checks. The preceding Practice/Watch build passed Windows 11 Sandbox installer and UI tests with a verified compatible QEMU runtime; the new episode-library installer/UI Sandbox check is pending. A first online runtime download, physical-display scaling at multiple resolutions and the signed automatic update/restart path remain separate validation items.

## Install

1. Stop all guests and close Cloud Simulator. Copy the entire %LOCALAPPDATA%\CloudSimulator folder to a separate backup location. Keep a copy of older .lab projects outside the live folder.
2. Extract this ZIP. Open PowerShell in the extracted folder and use the command below to check the installer against SHA256.txt.

   `Get-FileHash .\CloudSimulator-Setup-2.2.0-x64.exe -Algorithm SHA256`

3. Run the installer on Windows 10 or 11 x64 with .NET Framework 4.8. The first setup needs internet access to download the local QEMU runtime if no compatible installation is available. The installer does not have a Windows Authenticode signature.
4. Launch Cloud Simulator and choose **Lab**. The Lab start screen offers **Practice** and **Watch**. Choose Open practice to build and diagnose; Templates, NOC incidents and Instances are direct shortcuts. Choose Browse episodes to open the Watch library. The Lab start button in the sidebar returns to the chooser. Career remains separate.
5. In Practice, enter a new project name and choose Open / new. Import one .lab file at a time in Project plan. Preview and apply. Use separate projects for each example.

## Try a store outage

1. Open Lab → Practice → Templates → Online store → Create project. The designer opens with two web servers and a shared database. Multi-tenant SaaS and Branch office are separate starting points.
2. Drag tools onto the canvas. Move tiles to save their positions. Drag empty space to pan and use the wheel to zoom. Fit changes the view. Auto layout resets custom positions. Moving a tile does not migrate a server.
3. In Connect, select a source and destination. The pair determines the operation, such as a service dependency or database replication. A dependency can make an application unavailable even if network diagnostics pass. Unlink dependency removes a service dependency.
4. Send HTTP to shop.test. Select web-1, use Power and repeat. Check the serving backend below the diagram. Export the diagram as PNG, vector SVG or a single-page raster PDF.
5. In Load tests run a comparison for shop.test at 180 requests per second for 30 seconds. Compare the healthy project, a region failure and recovery. Restore web-1 to test both servers together. Save report exports the results.

Load tests model /index requests locally. They send no packets. The model assumes 50 requests per second per vCPU and a 250 ms queue limit. The supported range is 1–2,000 requests per second for 1–120 seconds. Latency percentiles and failures are simulation outputs, not measured application performance.

## Guided demo (release candidate)

Choose Lab → Browse episodes and select an episode card: Web application & outage; Subnets & routing; or Load balancer & availability. Cards show simulated topology, topic and nominal runtime. Selecting an episode autoplays setup, checks, an incident and verified recovery. Play/pause, speed, previous/next, timeline and timestamped chapter selection control playback. Back to episodes stops playback, and leaving Watch pauses it and returns to the library. Every episode uses a fresh isolated project; your saved labs and local VMs remain unchanged.

The demo replays a separate in-memory plan through the same simulation engine. It does not open or save a .lab project, touch local VMs, or connect to a real cloud. Its HTTP 200/503 results are simulated checks, not real requests; the simplified /24 route model is not a complete OCI VCN implementation.

Run `CloudSimulator.exe --guided-demo-test` to validate the model independently of the desktop. The existing lab navigation test also exercises playback, seeking, and isolation.

## Compare costs

Create a second project and open Compare costs. The USD subtotal uses the cheapest fitting [Lightsail Linux general purpose public IPv4 bundle](https://aws.amazon.com/lightsail/pricing/) from an offline US East reference dated 29 December 2026. CPU, memory and disk must fit. GiB and GB are compared numerically. A stopped allocated VM still counts for a full month. Check excluded rows before comparing totals. Unmatched sizes, managed services, overages, additional storage, discounts and tax are outside the estimate. Simulation credits are a separate fictional unit.

## Terminal and PowerShell

In Simulation → Terminal use help, list, preview stop web-1 and run stop web-1. Run changes the open project. The terminal accepts simulation commands only.

The full installer includes cloudctl.exe alongside CloudSimulator.exe. A single-file application update does not install the CLI. From the extracted ZIP folder run these PowerShell commands on an offline plan. Apply requires a new output file.

```powershell
$ctl = "$env:LOCALAPPDATA\Programs\CloudSimulator\cloudctl.exe"
& $ctl status .\examples\store.lab
& $ctl preview .\examples\store.lab stop web-1
& $ctl apply .\examples\store.lab .\down.lab stop web-1
& $ctl compare .\examples\store.lab .\down.lab
& $ctl stress .\down.lab shop.test 180 30
```

## Local VM links

Start a local QEMU guest under Instances. In Lab → Simulation → Local VM links select a simulated server and guest, then Link. The session follows guest power state in one direction. Start and stop changes are recorded in the simulation. Unlink to stop following. No simulated request reaches the guest and the diagram cannot control its power.

## NOC / Monitoring Lab

On the Lab start screen, choose NOC incidents under Practice. The Zabbix-inspired appendix includes a simulated host table, problem state, metric history, and two original incidents (web backend / full filesystem and MongoDB / high query latency). Acknowledge the alert, inspect evidence, select a mitigation, and verify recovery to resolve it. Case notes are available on demand. All checks and remediation are deterministic offline training, with no real command execution, external Zabbix service or edits to saved projects. Write your own handover in Wiki; no automatic export. Run `CloudSimulator.exe --monitoring-lab-test` for the state-model checks.
