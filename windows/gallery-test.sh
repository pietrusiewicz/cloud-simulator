#!/bin/bash
set -eu
extra=()
if [ "${1:-}" = --offline ]; then
    extra=(--network none -v /tmp/cloud-images/debian.qcow2:/tmp/debian.qcow2:ro,Z -v /tmp/cloud-images/cirros-0.6.3-x86_64-disk.img:/tmp/cirros.img:ro,Z)
fi
podman run --rm -e CIRROS_ONLY "${extra[@]}" -v "$PWD:/src:ro,Z" -w /tmp localhost/cloud-vm bash -ec '
if [ -f /tmp/debian.qcow2 ]; then
    images=$HOME/.local/share/CloudSimulator/Images
    mkdir -p "$images"
    cp /tmp/debian.qcow2 "$images/debian-12-genericcloud-amd64-20261217-2695.qcow2"
    cp /tmp/cirros.img "$images/cirros-0.6.3-x86_64-disk.img"
else
    apt-get update -qq && apt-get install -y --no-install-recommends ca-certificates-mono >/dev/null
fi
. /src/net48.sh
mcs48 -resource:/src/debian.iso.gz,debian.iso.gz -resource:/src/cirros.iso.gz,cirros.iso.gz -main:GalleryCheck -out:check.exe /src/{GalleryCheck,Infrastructure,VirtualLan,CloudViews,CloudStorage,Topology,InfraTests,CloudPractice,ConsoleShell,Landing,ServiceMenu,ListScope,Simulation,Platform,Services,PlatformTests,Diagnostics,Experiments,Fleet,OperationsTests,TraceView,Architecture,Designer,Diagram,StudioTests,Workbench,Resilience,Machines,Gallery,Theme,Manager,CloudSimulator,Career,Tests,ConsoleTabs,Wizard,Release,Navigation,Automatic}.cs
mono check.exe'
