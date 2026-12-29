# Cloud Simulator

## Windows direction

The primary use case is private infrastructure simulation without a paid account. Prioritize Lab, keep Career optional and keep simulated actions independent of real local guests.

## Windows 2.2.0 — combined local candidate

| Milestone | Included scope |
|---|---|
| 1.7 | Interactive infrastructure designer and PNG, SVG and PDF exports |
| 1.8 | Project comparison with partial monthly VM estimates |
| 1.9 | Simulation terminal and offline cloudctl CLI |
| 2.0 | One-way QEMU power state links |
| 2.1 | Store, SaaS and branch office templates |
| 2.2 | Synthetic load, regional outage and recovery reports |

Pending native Windows checks include installation, upgrade, shortcuts, drag and drop, scaling and restart.

## 1.6.0 — local Windows candidate

- Filter and sort a simulated inventory, inspect issues and see the cost of selected resources.
- Inspect both directions of a subnet path, trace HTTP without mutating state and preview suggested fixes.
- Compare named checkpoints, fork a project and model failures before committing the results.
- Test an isolated two-fault incident, reject stale writes and verify a 1,000-row inventory. See [Windows instructions](WINDOWS-1.6.md).

## 1.5.0 — local Windows candidate

Milestones 0.9 through 1.5 share one codebase and one installer. See the [service guide](SERVICES.md) for model boundaries. Native Windows verification remains open.

| Milestone | Implemented simulation | Acceptance case |
|---|---|---|
| 0.9 | Identity, permissions, secret identifiers | A specific denial blocks an operator. Rotating a bound identifier affects availability until refreshed. |
| 1.0 | Routes, tunnels, DNS, HTTP, load balancing, caching and path rules | A missing link interrupts the round trip. A failed pool sends probes to the fallback. Cached responses expire. |
| 1.1 | Managed records, secondary databases, versioned storage | Restore the previous value, replicate it and check a read-only secondary. |
| 1.2 | Replica scheduling, image rollback, functions and queues | Host loss leaves pending replicas. After three failures a message enters the dead-letter queue and can be retried. |
| 1.3 | Desired state, preview, reconciliation and scheduled snapshots | Reconcile twice without drift. Preview leaves the active project untouched. |
| 1.4 | CPU and cost alerts, scaling, usage samples, resource ledger | Simulate high load, verify scaling, test 1,000 machines over 730 hours. |
| 1.5 | Scheduled promotion and recovery objectives | Separate transient failure, clean failover, stale replica and unavailable secondary. Fence the former primary. |

## 0.8.0 — Windows local candidate

- Project files, replayable plans, bulk creation, simulated resources, hourly costs, events and failures. See [model limits](SIMULATION.md).

## 0.7.1 — Windows local candidate

- Task-based Workspace menu with local resource counts, a separate roadmap and updated KP Light and KP Dark palettes.
- Optional reset at the bottom of My career. Confirmation defaults to No. Progress is stored separately from machine files and resetting keeps the infrastructure intact.

## 0.7.0 — Windows release
 
- Step-by-step explanations for Career, the instance wizard, contracts and infrastructure exercises.

- Two-column navigation with service search, favorites, recent visits and direct links to subnet, gateway and route lists.
- Contextual sidebar with compartment, availability domain and service-specific filters. VM lifecycle checks cover all instances even when filters hide rows.
- Navigation categories include previews of planned services. Native Windows validation is pending.

## 0.6.2 — Windows release

- English interface, setup and release page. Existing archive paths and user resource names are retained. Earlier preview region names are normalized when loaded.
- Includes the infrastructure and console work from the local 0.6.0 and 0.6.1 builds.

## 0.6.1 — console preview

See the [bibliography](README.md#bibliography) for the interface reference used at this stage.

- Console navigation bar, search by service, resource name or assigned IP, adjustable service menu, location controls, responsive inventory tables and dashboard.

## 0.6.0 — infrastructure milestones

The following milestones are combined in one local build. They were not published separately.

- 0.3 • Expandable navigation, dashboard, regions, ADs, compartments, VCNs, public and private subnets, IP assignment.
- 0.4 • Local VM traffic, DHCP, routing, ICMP, TCP and UDP rules, SSH reachability, simulated NAT and Internet Gateway decisions.
- 0.5 • Independent VirtIO volumes, offline snapshots, volume cloning, restore and local object buckets.
- 0.6 • Interactive topology, network counters, diagnostics and four career exercises including route repair.

Native Windows testing remains open. See [the walkthrough](WINDOWS-0.6.0.md) for limitations.

## 0.2.4 — Windows

- Persistent mode switch below the logo and an archive browser for both modes.

## 0.2.3 — Windows

- Fix startup on .NET Framework 4.8 by using String.Split(char[]) for theme colours. Verify the compiled overload before release.

## 0.2.2 — Windows

- Startup mode picker, unrestricted Laboratorium and persistent KP Light or KP Dark theme. The 0.2.1 profile format is unchanged.

## 0.2.1 — Windows

- Start preserves the instance list and selection. Konsola opens the selected VM. The wizard can still launch and open a newly created VM. Pokaż / Ukryj toggles career details in the header without leaving the current view.
- Sandbox and Career currently share local machines and disks. Preserve existing profiles, progress, files and the released features below. At each stage test both a fresh profile and an upgrade from 0.2.1, including image verification, creation, console access, shutdown, reopening saved machines and signed updates.

## Planned stages — no release scheduled

### 1. Mode choice at startup

**Laboratorium must expose every implemented infrastructure resource and operation immediately, including future additions.** No tutorial, chapter, XP, budget, story, ticket, contract or certificate may gate access. Keep game controls and scoring in Kariera alone.

- Offer Laboratorium and Kariera directly at startup. In Laboratorium let users design, create, test and remove infrastructure, open VM consoles and manage disks independently.
- Acceptance test. With zero XP and no completed chapters, exercise every available resource type, including the disk inventory. Switch modes and restart. Verify that lab activity awards no XP, consumes no game credits and completes no career objectives. Preserve user data throughout.

### 2. KP console and presentation site

- Use a KP palette of deep blue, teal and copper, with text labels for status.
- Make the active mode clear. Organize the console around a resource overview card, VMs, networks, disks, monitoring and a logical infrastructure map as each feature becomes available.
- Acceptance test. Compare the site and both modes side by side. Verify common colours, terminology and status readability. The site explains working features and their benefits without exposing the infrastructure stack or presenting planned capabilities as shipped.

### 3. Kariera — story and guided practice

Extend the existing chapters and contracts with narrative missions, support tickets and skill progression. Keep promotions, XP and fictional budgets inside the game. Verify that a resolved ticket grants its reward once, persists after restart and unlocks only career content. Reuse existing checks for the following activities.


1. First run. Explain local files, ISO selection, temporary versus persistent storage, safe shutdown and the difference between emulation and hardware acceleration. Offer Skip and Replay.
2. Guided lab. Create a VM, start it, identify the console, disconnect the ISO after installation, restart from disk and shut down safely. Track real state changes and offer hints.
3. Independent assessment. In a separate practice folder create two distinct machines within a resource budget, boot both, stop one and keep the other running. Reopen the manager and verify disk persistence. Record outcomes locally, provide feedback and allow retries.
4. Completion certificate. Issue a printable named Cloud Simulator certificate only after all checks pass. Include module, date, app version and a clear statement that it is an independent lab completion record. No external account or uploads.


### 4. Local networking and diagnostics

- 4a. Model VCN/VPC networks, subnets and IP allocation. Connect two VMs, reject duplicate addresses in a subnet and verify isolation between separate networks.
- 4b. Add routing, firewall rules and SSH. Verify allowed traffic, block the same connection with a rule, then restore it. Check that removing a route breaks reachability independently of the firewall.
- 4c. Add the topology editor and monitoring. Reflect VM, disk and network changes on the map. Introduce a faulty route, identify the affected path from observed status and verify recovery after repair. Run the same exercise freely in Laboratorium and as a ticket in Kariera.

### 5. Laboratorium — optional Pokaż koszt

- Estimate the selected configuration per hour and per month. Show applicable compute, storage, network and transfer components only. Display provider, region, operating hours, billing period, currency, units, source and date of the actual price list.
- Acceptance test. Recalculate a known configuration manually from the cited rates, vary runtime and transfer, and reconcile both totals. Flag missing rates and incomplete totals explicitly. Never invent prices or silently substitute zero. Hiding the estimate or lacking rates must leave the lab fully usable.
- This is an educational estimate. Verify that opening it creates no real cloud resources, triggers no charges and leaves career credits untouched.

## Later

IAM, managed databases, load balancing, containers and infrastructure automation.

## Earlier releases

## 0.2.0 — Career

- Two chapters with seven automatically checked steps, XP, training budgets, progressive navigation, repeatable provisioning contracts and Sandbox.

## 0.1.7 — Independent image and instance views

- Separate downloads, creation progress and cancellation. Keep the active view after a background task finishes.

## 0.1.6 — Instance lifecycle and creation wizard

- Review Linux instance resources before provisioning, optionally launch, and follow QEMU state changes.

## 0.1.5 — Windows console tabs

- Separate keyboard console per running VM, with a permanent machine list and independent tab closure.

## 0.1.2 — Automatic updates

- Background download, release signature verification, optional immediate restart or installation on closing.
- Retain previous program binary and leave guest disks untouched.

## 0.1.1 — Windows navigation and notifications

- Sidebar with VM manager, disk inventory, overview and first steps.
- Unread update badge, remembered read state and Windows notification while running.

## 0.1.0 — Windows x64 VM manager

- Create named x86-64 machines, attach a BIOS-compatible ISO and configure CPU, RAM and QCOW2 capacity.
- Start multiple guests, switch consoles, request ACPI shutdown, reset or force power off.
- Save machine settings locally and archive removed machines with disks intact.
- Check the published Windows version on startup, every six hours and on demand.
