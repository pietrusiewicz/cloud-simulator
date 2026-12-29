#!/bin/bash
set -eu
for version in 0.2.1 0.2.4 0.6.1 0.6.2 0.7.0 0.7.1 0.8.0 1.5.0 1.6.0; do
podman run -e BASE="$version" --rm --network none -v "$PWD:/src:ro,Z" -w /tmp localhost/cloud-vm sh -ec '
7zz x -y /src/CloudSimulator-Setup-${BASE}-x64.exe CloudSimulator.exe >/dev/null
touch test.iso
mcs -r:System.Drawing -r:System.Windows.Forms /src/Migration.cs -out:m.exe
xvfb-run -a mono m.exe old
cd "$HOME/.local/share/CloudSimulator"
sha256sum career.txt Machines/*/machine.xml Machines/*/disk.qcow2 > /tmp/files
for theme in light dark light; do
    xvfb-run -a mono /tmp/m.exe "$theme"
    sha256sum -c /tmp/files
done'
done
