#!/bin/bash
set -eu
timeout 190 podman run --rm --network none -v "$PWD:/src:ro,Z" -v /tmp/cloud-images/cirros-0.6.3-x86_64-disk.img:/tmp/cirros.img:ro,Z -w /tmp localhost/cloud-vm bash -ec '
cp cirros.img a.img; cp cirros.img b.img
echo "{\"instance-id\":\"kp-test\",\"local-hostname\":\"lab\"}" >meta-data
cat >user-data << "DATA"
#!/bin/sh
exec >/dev/ttyS0 2>&1
ip addr
if ip addr | grep -q 10.40.1.2; then
  (while true; do ping -c1 -W1 10.40.2.2 && echo KP_CONNECTED || echo KP_BLOCKED; sleep 1; done) &
  (for i in 1 2 3 4 5; do sleep 2; echo | nc -w 2 10.40.2.2 22; done) &
fi
DATA
xorriso -as mkisofs -quiet -V cidata -J -R -o seed.iso meta-data user-data
. /src/net48.sh
mcs48 -out:test.exe -main:LanTest /src/{LanTest,Infrastructure,VirtualLan,CloudViews,CloudStorage,Topology,InfraTests,CloudPractice,ConsoleShell,Landing,ServiceMenu,ListScope,Simulation,Platform,Services,PlatformTests,Diagnostics,Experiments,Fleet,OperationsTests,TraceView,Architecture,Designer,Diagram,StudioTests,Workbench,Resilience,Machines,Gallery,Theme,Manager,CloudSimulator,Career,Tests,ConsoleTabs,Wizard,Release,Navigation,Automatic}.cs
mono test.exe || { tail -30 a.log;tail -10 b.log;exit 1; }'
