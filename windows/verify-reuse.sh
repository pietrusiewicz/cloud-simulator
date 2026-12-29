#!/bin/bash
set -eu
podman run --rm --network none -v "$PWD:/src:ro,Z" -w /tmp localhost/cloud-vm sh -ec '
7zz x -y /src/CloudSimulator-Setup-2.2.0-x64.exe >/dev/null
cmp CloudSimulator.exe /src/CloudSimulator.exe
cmp cloudctl.exe /src/cloudctl.exe
cmp ApplyUpdate.exe /src/ApplyUpdate.exe
cmp "\$PLUGINSDIR/Fetch.exe" /src/Fetch.exe
mkdir old
7zz e -r -y -oold /src/CloudSimulator-Setup-0.1.2-x64.exe Fetch.exe >/dev/null
ln -s /src/qemu.exe old/qemu.exe
ln -s /src/7z2606-x64.exe old/7z2606-x64.exe
mono old/Fetch.exe --test > /tmp/old-fetch.log
mv old/runtime "Existing Cloud Simulator"
verify() { mono "\$PLUGINSDIR/Fetch.exe" --verify "/tmp/Existing Cloud Simulator"; }
verify
mv "Existing Cloud Simulator/bios-256k.bin" bios.bin
if verify; then exit 1; fi
mv bios.bin "Existing Cloud Simulator/bios-256k.bin"
printf corrupt >> "Existing Cloud Simulator/SDL2.dll"
if verify; then exit 1; fi
echo "OK: offline 0.1.2 reuse, missing BIOS and damaged DLL rejected"
'
