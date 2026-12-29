#!/bin/bash
set -eu
podman run --rm --network none -v "$PWD:/src:ro,Z" -w /tmp localhost/cloud-vm sh -ec '
7zz x -y /src/CloudSimulator-Setup-1.6.0-x64.exe CloudSimulator.exe ApplyUpdate.exe >/dev/null
cp CloudSimulator.exe old.exe
cp /src/CloudSimulator-2.2.0-x64.bin pending.bin
printf tampered >> pending.bin
if mono ApplyUpdate.exe 99999999 2.2.0 exit; then exit 1; fi
cmp old.exe CloudSimulator.exe
cp /src/CloudSimulator-2.2.0-x64.bin pending.bin
if mono ApplyUpdate.exe 99999999 2.2.1 exit; then exit 1; fi
cmp old.exe CloudSimulator.exe
mono ApplyUpdate.exe 99999999 2.2.0 exit
cmp /src/CloudSimulator.exe CloudSimulator.exe
cmp old.exe CloudSimulator.exe.bak
test ! -f pending.bin
cp /src/CloudSimulator-2.2.0-x64.bin pending.bin
if mono ApplyUpdate.exe 99999999 1.6.0 exit; then exit 1; fi
cmp /src/CloudSimulator.exe CloudSimulator.exe
echo "OK: invalid signature, wrong version, replacement, backup, downgrade"'
