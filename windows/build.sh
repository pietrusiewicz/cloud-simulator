#!/bin/bash
set -eu
mkdir -p guest
gcc -nostdlib -static -s -o guest/init init.S
(cd guest && echo init | cpio -o -H newc) > guest.cpio
podman run --rm --network none -v "$PWD:/src:Z" -w /src localhost/cloud-mono sh -ec '. ./net48.sh; mcs48 -platform:x64 -target:winexe -win32icon:CloudSimulator.ico -resource:brand.png,brand.png -optimize+ -resource:guest.cpio,guest -resource:cirros.iso.gz,cirros.iso.gz -resource:debian.iso.gz,debian.iso.gz -out:CloudSimulator.exe -resource:release-public.txt,release.public -main:Manager Release.cs Automatic.cs Theme.cs Gallery.cs CloudSimulator.cs Manager.cs Navigation.cs Machines.cs ConsoleTabs.cs Wizard.cs Career.cs Tests.cs Infrastructure.cs VirtualLan.cs CloudViews.cs CloudStorage.cs Topology.cs InfraTests.cs CloudPractice.cs ConsoleShell.cs Landing.cs ServiceMenu.cs ListScope.cs Simulation.cs Platform.cs Services.cs PlatformTests.cs Diagnostics.cs Experiments.cs Fleet.cs OperationsTests.cs TraceView.cs Architecture.cs Designer.cs Diagram.cs StudioTests.cs Workbench.cs Resilience.cs GuidedDemo.cs MonitoringLab.cs'
podman run --rm --network none -v "$PWD:/src:Z" -w /src localhost/cloud-mono sh -ec '. ./net48.sh; mcs48 -platform:x64 -target:winexe -optimize+ -resource:release-public.txt,release.public -out:ApplyUpdate.exe ApplyUpdate.cs Release.cs'
podman run --rm --network none -v "$PWD:/src:Z" -w /src localhost/cloud-mono sh -ec '. ./net48.sh; mcs48 -platform:x64 -target:exe -optimize+ -out:cloudctl.exe -r:CloudSimulator.exe CloudCtl.cs'
