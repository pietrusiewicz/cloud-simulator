#!/bin/bash
set -eu
if [ "${1:-}" != --tested ]; then bash build.sh; fi
podman run --rm --network none -v "$PWD:/src:Z" -w /src localhost/cloud-installer sh -ec '
. ./net48.sh
mcs48 -resource:runtime.sha256,runtime.sha256 Fetch.cs
mono Fetch.exe --test
for f in runtime/*; do [ -f "$f" ] || continue; printf "%s\n" "Delete \"\$INSTDIR\\$f\""; done | sed "s|runtime/|runtime\\\\|" >runtime-files.nsh
makensis -V2 setup.nsi
7zz t CloudSimulator-Setup-2.2.0-x64.exe'
