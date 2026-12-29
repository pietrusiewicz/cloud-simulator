# Cloud Simulator 1.6.0 · Windows x64

This is a local candidate for personal use. It was tested on Linux under Mono with QEMU. Native Windows setup, shortcuts, display scaling and automatic restart are pending verification.

## Install

1. Stop all guests and close Cloud Simulator. Copy the entire %LOCALAPPDATA%\CloudSimulator folder to a separate backup location. Keep a copy of older .lab projects outside the live folder.
2. Extract this ZIP. Open PowerShell in the extracted folder and use the command below to check the installer against SHA256.txt.

   `Get-FileHash .\CloudSimulator-Setup-1.6.0-x64.exe -Algorithm SHA256`

3. Run the installer on Windows 10 or 11 x64 with .NET Framework 4.8. The first setup needs internet access to download the local QEMU runtime if no compatible installation is available. The installer does not have a Windows Authenticode signature.
4. Launch Cloud Simulator. In Lab open the top-left menu and select Simulation. Enter a new project name and choose Open / new. Import one .lab file at a time in Project plan. Preview and apply. Use separate projects for each example.

## Start with an incident

1. Open Lab → Simulation → Incident demo. A fresh Incident-N project opens. It has a failed VPN and a missing return route. Your current project remains on disk.
2. In Diagnostics, select the VPN row. Preview the change. The predicted count should drop to one remaining path issue. Apply and confirm. Select Return and repeat. Both directions should now be reachable.
3. Switch to Trace HTTP, choose app.test and enter index. Compare the result with private, a blocked path. The trace reads current state without sending traffic, moving the load balancer cursor, charging an invocation or populating the cache.
4. Open Checkpoints. Type a name like BeforeOutage and choose Save checkpoint. To work on a new project instead, use a unique name and Save as new project.
5. Choose Region outage and Warsaw, then Load scenario → Run preview. The experiment advances three simulated hours. Read the changes and charges before using Apply preview. The saved project stays unchanged until you confirm.
6. Select BeforeOutage and Compare. Apply preview to restore the complete project including resources, time, identity, network rules and bill. This replaces the active plan. The previous save remains available until the next write.

Checkpoints are project-specific copies of the plan under the Simulations folder, separate from database snapshots. They contain full command history. They survive clearing the active plan. Use Delete checkpoint to remove a named copy. A checkpoint does not back up local QEMU disks. Never store real credentials in a simulation.

## Inventory

Search by name, address, pool, image or region. Use the state and region filters together. Click a heading to sort. Selected rows show a combined rate and a 730-hour estimate. Double-click a row to inspect it. Select two rows and choose Trace path to test the connection. Change endpoints using the selectors if the direction matters.

Open issues counts findings across the project. Needs attention filters individual resources. A network problem may affect multiple resources. Diagnostics can propose a command for some conditions. A preview is required before applying any proposed command. Review policy, cost and availability implications before confirming.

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
