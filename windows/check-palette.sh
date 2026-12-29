#!/bin/bash
set -eu
podman run --rm --network none -v "$PWD:/src:ro,Z" -w /tmp localhost/cloud-vm sh -ec '
mcs /src/CheckPalette.cs -out:check.exe
7zz x -y /src/CloudSimulator-Setup-0.2.2-x64.exe CloudSimulator.exe >/dev/null
if mono check.exe /tmp/CloudSimulator.exe; then exit 1; fi
mono check.exe /src/CloudSimulator.exe'
