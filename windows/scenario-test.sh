#!/bin/bash
set -eu
podman run --rm --network none -v "$PWD:/src:ro,Z" -w /tmp localhost/cloud-vm sh -ec '
mcs /src/ScenarioCheck.cs -out:/tmp/check.exe
7zz x -y /src/CloudSimulator-Setup-0.8.0-x64.exe CloudSimulator.exe >/dev/null
mono check.exe /tmp/CloudSimulator.exe /src/production.lab /src/recovery.lab
7zz x -y /src/CloudSimulator-Setup-1.5.0-x64.exe CloudSimulator.exe >/dev/null
mono check.exe /tmp/CloudSimulator.exe /src/production.lab /src/recovery.lab /src/failover.lab
7zz x -y /src/CloudSimulator-Setup-1.6.0-x64.exe CloudSimulator.exe >/dev/null
mono check.exe /tmp/CloudSimulator.exe /src/production.lab /src/recovery.lab /src/failover.lab
mono check.exe /src/CloudSimulator.exe /src/production.lab /src/recovery.lab /src/failover.lab'
