# Source and build guide — Windows 2.2.0 development candidate and Linux 0.0.1

Imported from the development project. The maintainer-only signing script and private signing material are intentionally not present in this public repository; signing and publishing commands below describe the release procedure, not a prerequisite for local source builds. Previously published installer fixtures are not included.

Cloud Simulator is a personal infrastructure sandbox. Plan deployments, test changes and estimate usage without a cloud account or charges. Lab is the primary workflow. Career is optional.

## Windows 2.2.0 (local candidate)

Use **Lab → Simulation → Templates → Online store → Create project**. Follow the [Windows guide](WINDOWS-2.2.md) to design infrastructure, compare VM costs, test outages and link local guest state. Use the full installer for the external CLI. The public release remains 0.7.0.

## Windows 1.6.0 (local candidate)

Choose **Lab → Simulation → Incident demo** for an isolated project with two network faults. The [quick start](WINDOWS-1.6.md) covers connection and HTTP diagnostics, inventory search, cost previews, named checkpoints and rollback. The public Windows release remains 0.7.0.

## Windows 1.5.0 (local candidate)

Choose **Lab → Simulation → Project plan → Regional failover example** in an empty project, then **Preview → Apply**. In **Services**, choose Recovery, run Region outage for Warsaw and advance the clock by three hours. The replica in Paris takes over after two simulated hours. See the [service guide](SERVICES.md).

Projects are separate from physical guests and use fictional rates. This build replays 0.8 plans with updated models. Export a copy before switching versions. Old versions cannot read new commands.

## Windows 0.8.0 (local candidate)

Choose **Lab → Workspace → Simulation**. Use **Project plan → Example → Apply** in a fresh project or create a pool with **+ Simulate**. See the [simulation guide](SIMULATION.md). Use **Run machines → Instances** separately for local Linux guests. The Linux desktop prototype below has a smaller feature set.

## Run on Linux

Requires Node 22.12+, Rust with Cargo, Tauri 2 Linux prerequisites (including WebKitGTK 4.1), rootless Podman and a graphical session. Tested guest architecture is aarch64. The x86_64 branch needs validation. Build the local image once with network access.

```sh
npm ci --legacy-peer-deps
podman build -t localhost/cloud-simulator:0.0.1 .
bash smoke.sh
npm run tauri dev
```

Open Compute and select **Uruchom maszynę**. The Linux guest prints CLOUD_READY and powers off. The test guest uses 256 MiB, one software-emulated CPU and a disposable initramfs. Podman packages QEMU, Alpine Linux and BusyBox locally. Both container networking and guest networking are disabled during the test. The app allows one test at a time. The shell smoke test starts one guest and then two in parallel. No disk, SSH, external images or persistent VM sessions yet.

The lab name is stored in the user's Tauri app data directory in cloud.db. Browser preview cannot access the host. The KVM indicator checks device access only. The VM test always uses TCG.

## Verify

```sh
npm test
npm run build
npm run tauri build -- --debug --no-bundle
```

The desktop binary is in src-tauri/target/debug/cloud-simulator. This prototype does not ship an installer or third-party binaries for redistribution.

## Windows 0.7.1 (local candidate)

Open Workspace to choose a task. Run machines shows how many instances are running, Connect machines lists the network and subnet counts, and Manage storage reports total volume capacity. On the roadmap collects previews in one place. Favorites and recent visits carry over from 0.7.0.

After earning progress, open Career → My career and scroll to Reset career progress. Confirm to clear XP, campaign tasks, contracts and exercise progress. This keeps instances, disks, files, networks and preferences. Existing resources can still meet exercise requirements when you check a task again.

## Windows 0.7.0
 
Career includes explanations for each campaign task, the three wizard steps, contracts and infrastructure exercises. Select Show task to review the current task during play.

Open the top-left menu to search services or browse a category. Click a star to add or remove a favorite. Favorites and the ten most recent services are saved in `%LOCALAPPDATA%\CloudSimulator\navigation.txt`. Lab and Career share these preferences. Each mode shows only the services available in that mode. Entries marked “Coming soon” are inactive.

After opening a service, use the left panel to switch between related views. List scope and filters affect visible rows only. For example, choose Networking → Subnets to show only subnets, then Clear filters to see all network resources. Region and compartment in the header still set defaults for resource creation.

## Windows x64 0.6.2

See [roadmap](ROADMAP.md) for milestones and the planned learning path. Create x86-64 machines with BIOS-compatible ISO images. The manager stores VM settings and disks under %LOCALAPPDATA%\CloudSimulator\Machines. Archive removes the item from the list and keeps its folder under Archiwum. A guest without an ACPI handler may need shutdown from its console. Reset and forced shutdown may lose unsaved data.

Update notifications use the fixed HTTPS endpoint windows-version.txt at startup and every six hours. Publish its three-part version together with the installer and release page. Version 0.1.2 adds automatic installation on normal exit.


The Windows C# WinForms manager also runs the ARM64 Linux smoke guest via a local QEMU installation without Podman. It has a separate interface from the Linux Tauri application. Windows 10 or 11, .NET Framework 4.8 and qemu-system-aarch64.exe are the target. Manual Windows testing is pending. The kernel download is pinned by SHA-256. If Alpine rotates it, verify the new release and test its zboot format before updating.

Build on the ARM64 Linux development host from windows/ with podman build -t localhost/cloud-mono . and bash build.sh. For the offline Mono integration test, place the verified vmlinuz-virt in windows/, build Testfile as localhost/cloud-win-test and run bash smoke.sh.

### Windows online setup

The NSIS installer deploys an application-local QEMU runtime under LocalAppData/Programs/CloudSimulator. It downloads hash-pinned tools and the QEMU installer, extracts the x86-64 and ARM64 emulators, firmware, qemu-img, DLLs and licenses, and checks the emulator version before copying. The Linux smoke test uses native 7zz and Linux QEMU as substitutes. Native installation, Start shortcut, VM launch and uninstall still require Windows testing.

In windows/, build the cloud-installer image from Installerfile after cloud-win-test. Download the pinned 7z2606-x64.exe and qemu.exe from the URLs in Fetch.cs for local packaging tests. Verify their hashes against Fetch.cs. Run bash package.sh. Only the setup executable is published. Do not publish the temporary build inputs or extracted tool directories.

For integration tests build the cloud-vm image using Vmfile after cloud-installer. Run bash manager-test.sh from windows/. It builds an isolated BIOS smoke ISO, starts two guests, checks both debug outputs, exercises QMP and validates configuration persistence and archiving. Run bash smoke.sh separately for ARM64.

### Windows 0.1.1

The sidebar contains overview, VM manager, disk inventory, getting started, notifications and updates. Read receipts are stored per version in LocalAppData/CloudSimulator/update-read.txt. The app requests a Windows notification for new releases while running. Notification delivery depends on the system settings. The fallback download link opens the fixed project page. Version 0.1.0 displays only the in-app update message.

Run build.sh, manager-test.sh, smoke.sh and package.sh --tested sequentially in windows/ to package the tested executable. These scripts mount the same directory with private SELinux labels.

### 0.1.2 signed application updates

Windows 0.1.1 and earlier require the full installer once. Starting with 0.1.2, compatible application-only releases download from the fixed project HTTPS origin. ApplyUpdate waits for the parent to exit, takes the application mutex, verifies the RSA/SHA-256 signature, checks the exact assembly name and version and replaces the executable with a backup. The installation folder contains CloudSimulator.exe.bak. To recover manually, close the application and restore this file as CloudSimulator.exe. User VM data and QEMU are outside the replacement operation.

Build in windows/. Run bash build.sh, bash manager-test.sh, bash smoke.sh, # Maintainer-only signing step (not included), and bash package.sh --tested sequentially. Run bash update-test.sh for the 0.1.1 to 0.1.2 fixture. Never rebuild between signing and packaging. The signing key is outside the project in the host user's private signing directory. Back it up securely separately. Only the public key modulus belongs in the build. Loss or rotation requires a new trusted bootstrap installer.

Publish the signed CloudSimulator-VERSION-x64.bin in cloud-simulator/updates/ with the setup and version file. Only sign compatible payloads for this updater. Runtime or helper changes require a full installer, not an app-only package. The internal release signature does not provide Windows Authenticode signing.

### Windows 0.1.3

The full installer checks its private runtime against the embedded runtime.sha256 before any download. Complete matching copies skip both QEMU and extraction tools. Fresh or incompatible installs download the pinned bundle. The ARM64 smoke test uses a stable cache and imports a matching kernel from older installations. Run bash verify-reuse.sh after packaging to check 0.1.2 compatibility offline. The smoke.sh fixture intentionally seeds the old kernel location. Regenerate runtime.sha256 from a clean verified extraction only when changing QEMU or its file selection.

### Windows 0.1.4 — preinstalled Linux guests

Choose **Uruchom Linux** and select Debian 12 or CirrOS. The gallery downloads a pinned x86-64 QCOW2 image directly from the Debian cloud image archive or CirrOS release, checks its length and SHA-256, clones it to a new machine folder, resizes the virtual disk and attaches a NoCloud seed. Each machine has a separate writable disk. Start existing machines from the VM list. The gallery creates new machines.

Debian automatically signs in to the local tty1 console as debian. CirrOS uses the default local cirros / gocubsgo credentials. These are isolated learning machines for a trusted local user. Networking is restricted QEMU user mode with DHCP, no port forwards and no external network access. The manual ISO creator keeps its previous offline mode.

Run seeds.sh before build.sh to regenerate the embedded compressed data disks after changing seeds/. Run gallery-test.sh for live downloads and image checks. quick-test.sh exercises a gallery click with a pre-downloaded CirrOS image in /tmp/cloud-images/. The Debian first boot can take several minutes under TCG. Starting with 0.1.4, both gallery entries boot to a terminal without a Linux installation wizard.

### Windows 0.1.5 — console tabs

As of 0.2.1, Start keeps the VM list and selection active. Konsola opens the screen. The wizard still opens the console on create and launch. Click the screen to type, press Esc to release focus and use Wyślij Esc for guest Escape. Closing a tab leaves the VM running. Konsola reopens it. QEMU uses no external display. The selected tab requests PNG frames over QMP at up to 5 fps. A temporary preview.png in the machine directory may contain sensitive screen content and can remain after an abnormal exit. This version targets text consoles, with no guest pointer forwarding.

### Windows 0.1.6 — instances

Use Utwórz instancję to choose a Linux image, set vCPU, memory and disk capacity, then review and optionally launch. Provisioning prepares the private disk. Starting ends when QMP accepts capabilities. Running indicates the hypervisor is active, which can precede guest login. Restarting ends on QEMU RESET. Stopping waits for guest shutdown after an ACPI request. Stopped and Failed reflect process exit or launch failure. The selected instance shows its latest transition during the session.

### Windows 0.1.7 — independent views

The image gallery downloads and verifies reusable files. Creation runs in the instance wizard with its own progress, selection and cancellation. The Maszyny wirtualne page remains available during provisioning. Use Postęp tworzenia to return to the active wizard. Completing a background operation preserves the current page.

### Windows 0.2.0 — career

One local profile per Windows user under %LOCALAPPDATA%\CloudSimulator\career.txt stores progress, target machine ID, contract count and mode. Debian is the suggested image. CirrOS works throughout both chapters and contracts. Use the Linux wizard for credit. The campaign checks provisioning, QMP readiness, rendered console frames, process exit, resource allocation and opening the disk inventory. No guest login is required. Each step awards 100 XP. After seven steps the jobs board rotates through resource specifications and awards 200 XP once per completed contract. A new contract requires a new instance.

Training credits per instance increase from 40 to 50 to 60. Each vCPU costs 10, each started 512 MiB of RAM costs 2, each GiB of disk costs 1. These are fictional units. Sandbox shares disks and machines with career, pauses scoring and removes wizard resource budgets. Restart a training machine from career after switching modes to resume tracked operations. Local changes to VM files are not reverted on switching modes.

### Windows 0.2.2

Startup always offers Laboratorium and Kariera. The five-line career.txt remains compatible with 0.2.1. The mode recorded there does not bypass the picker. KP Light is the default. Click the current theme on the picker or sidebar to toggle KP Dark and KP Light immediately. The preference is stored separately in %LOCALAPPDATA%\CloudSimulator\theme.txt.

In a disposable copy of windows with the source files, scripts, build resources and CloudSimulator-Setup-0.2.1-x64.exe, run bash build.sh, bash manager-test.sh, bash quick-test.sh and bash migration-test.sh in sequence. The last test extracts the released executable in an offline container, creates a VM and a career profile with an accepted contract, then checks profile, XML and disk hashes across three launches of 0.2.2.

### Windows 0.2.3

For all builds first run bash prepare-net48.sh in the working copy. It verifies and extracts the Microsoft .NET Framework 4.8 reference assemblies. Keep refs available for packaging. Compile against these assemblies to prevent use of Mono-only overloads. Run bash check-palette.sh with the 0.2.2 installer present to check the compiled String.Split signature. Keep the 0.2.1 installer for migration tests. Users affected by the 0.2.2 startup crash should run the latest setup in place.

### Windows 0.2.4

Use the Laboratorium and Kariera buttons below the logo to switch modes. Archiwum lists archived instances in either mode, including their CPU, RAM, disk capacity and disk file size. Select an entry to open its folder. This view does not restore or delete files.

## Windows 0.6.2

The [English release page](https://pietrusiewicz.github.io/cloud-simulator/) includes setup instructions and a two-instance networking exercise. The Windows application and installer use English. The app-only updater retains earlier helper and uninstaller languages. The Linux prototype remains in Polish.

The updated console includes a collapsible service menu, global resource search (Ctrl+K outside the guest console), breadcrumbs, quick actions and local table filters. Region and compartment controls set defaults for new resources. The inventory includes all regions. The KP identity and both themes remain available.

See the [Polish walkthrough](WINDOWS-0.6.0.md). This build contains the 0.3–0.6 milestones. It includes the English console and installer. The original guest networking description above applies only to machines without an assigned VCN. Assigned VMs use an isolated loopback switch with DHCP, routes and per-subnet filters. No gateway provides internet access. Exercise XP and infrastructure metadata are stored separately from career.txt under Infrastructure/cloud.xml.

In a disposable copy of windows include build resources, .NET 4.8 references and installers 0.1.2, 0.2.1, 0.2.2, 0.2.4, 0.6.1, 0.6.2, 0.7.0, 0.7.1, 0.8.0 1.5.0 and 1.6.0. Include all six .lab files from examples. Run each step in order.

```sh
bash prepare-net48.sh
bash build.sh
bash manager-test.sh
bash quick-test.sh
bash studio-test.sh
bash scenario-test.sh
bash migration-test.sh
bash check-palette.sh
bash smoke.sh
bash lan-test.sh
bash gallery-test.sh --offline
# Maintainer-only signing step (not included)
bash package.sh --tested
bash update-test.sh
bash verify-reuse.sh
```

The two-guest test uses a disposable seed and local CirrOS copies. The offline gallery test expects the cached Debian and CirrOS files in /tmp/cloud-images. The signed update test starts from the 1.6.0 installer. The public live-upgrade test is only applicable after publication.

## Bibliography

- Oracle, [Applications home page](https://docs.oracle.com/en-us/iaas/Content/applications-manager/applications-home-page.htm). The console guide informed the layout of the 0.6.1 preview. Cloud Simulator is an independent learning project that runs virtual machines locally.
