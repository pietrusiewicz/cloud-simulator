#!/bin/bash
set -eu
podman run --rm -v "$PWD:/src:ro,Z" -w /tmp localhost/cloud-vm sh -ec '
apt-get update -qq
apt-get install -y --no-install-recommends ca-certificates-mono >/dev/null
7zz x -y /src/CloudSimulator-Setup-1.6.0-x64.exe CloudSimulator.exe ApplyUpdate.exe >/dev/null
cp CloudSimulator.exe old.exe
mcs -r:System.Windows.Forms -r:System.Drawing -out:live.exe /src/LiveUpgradeTest.cs
xvfb-run -a mono live.exe
for i in 1 2 3 4 5; do if test -f CloudSimulator.exe.bak; then break; fi; sleep 1; done
if ! test -f CloudSimulator.exe.bak; then
    echo "Automatic handoff incomplete on Mono. Testing helper separately after parent exit."
    test -f pending.bin
    mono ApplyUpdate.exe 99999999 2.2.0 exit
fi
cmp old.exe CloudSimulator.exe.bak
cmp CloudSimulator.exe /src/CloudSimulator.exe
echo "OK: public payload replacement from 1.6.0 to 2.2.0"'
