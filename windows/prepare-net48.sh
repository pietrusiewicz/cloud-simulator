#!/bin/bash
set -eu
pkg=microsoft.netframework.referenceassemblies.net48
if [ ! -f net48.zip ]; then
    curl -fsSL "https://api.nuget.org/v3-flatcontainer/$pkg/1.0.3/$pkg.1.0.3.nupkg" -o net48.zip.tmp
    mv net48.zip.tmp net48.zip
fi
echo '8a7e348538e7eb91351696911689f49e3d4f63f8bab517432bbe159b8b1104a2  net48.zip' | sha256sum -c -
python3 -m zipfile -e net48.zip refs
