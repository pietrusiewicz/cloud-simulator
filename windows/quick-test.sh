#!/bin/bash
set -eu
timeout 210 podman run --rm --network none -v "$PWD:/src:ro,Z" -v /tmp/cloud-images/cirros-0.6.3-x86_64-disk.img:/tmp/cirros.img:ro,Z -v "$PWD/screenshots:/out:Z" -w /tmp localhost/cloud-vm sh -ec '
d=$HOME/.local/share/CloudSimulator/Images
mkdir -p "$d"; cp cirros.img "$d/cirros-0.6.3-x86_64-disk.img"
mcs -r:System.Drawing -r:System.Windows.Forms /src/QuickTest.cs -out:/tmp/q.exe
xvfb-run -a mono q.exe'
