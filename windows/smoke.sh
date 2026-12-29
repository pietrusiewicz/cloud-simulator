#!/bin/bash
set -eu
timeout 110 podman run --rm --network none -v "$PWD:/src:ro,Z" -w /src localhost/cloud-win-test sh -ec '
d=$HOME/.local/share/CloudSimulator/0.1.2
mkdir -p "$d"
cp vmlinuz-virt "$d/"
xvfb-run -a mono CloudSimulator.exe --smoke'
