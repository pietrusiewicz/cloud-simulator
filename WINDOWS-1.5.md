# Cloud Simulator 1.5.0 · Windows x64

This is a local candidate for personal use. It was tested on Linux under Mono with QEMU. Native Windows setup, shortcuts, display scaling and automatic restart are pending verification.

## Install

1. Stop all guests and close Cloud Simulator. Copy the entire %LOCALAPPDATA%\\CloudSimulator folder to a separate backup location. Keep a copy of older .lab projects outside the live folder.
2. Extract this ZIP. Open PowerShell in the extracted folder and use the command below to check the installer against SHA256.txt.

   `Get-FileHash .\\CloudSimulator-Setup-1.5.0-x64.exe -Algorithm SHA256`

3. Run the installer on Windows 10 or 11 x64 with .NET Framework 4.8. The first setup needs internet access to download the local QEMU runtime if no compatible installation is available. The installer does not have a Windows Authenticode signature.
4. Launch Cloud Simulator. In Lab open the top-left menu and select Simulation. Enter a new project name and choose Open / new. Import one .lab file at a time in Project plan. Preview and apply. Use separate projects for each example.

## What to try

- production.lab creates 106 resources including a 100-server pool. The initial clock reads 24 hours.
- recovery.lab restores an older database value after a region outage. Look for version1 at hour 49.
- failover.lab ends at hour 19. Inspect Recovery in Services and check the event log for one lost write. For a live exercise, follow SERVICES.md in a fresh project.

## Windows acceptance checks

- Launch from the Start menu and reopen the same project after closing the application.
- Verify both themes at 100% and 150% display scaling. Check the lowest visible fields by scrolling.
- For real guests, use a test instance in Run machines. Boot Linux, open the console and shut it down cleanly. Confirm the disk persists after restart.
- For update and uninstall testing, use a disposable Windows profile. Confirm the application closes and reopens correctly and user data remains available. The public update feed does not carry this local candidate.

See SIMULATION.md for the plan format and SERVICES.md for limits. Do not enter real credentials.
