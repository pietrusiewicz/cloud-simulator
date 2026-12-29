#!/bin/bash
set -eu
podman run --rm --network none -v "$PWD:/src:ro,Z" -w /tmp localhost/cloud-vm sh -ec '
ctl(){ mono /src/cloudctl.exe "$@"; }
cp /src/store.lab base.lab
ctl status base.lab
ctl list base.lab | grep web-1
ctl preview base.lab stop web-1 | grep "stop web-1"
ctl apply base.lab copy.lab stop web-1
cmp base.lab /src/store.lab
if ctl apply base.lab copy.lab start web-1; then exit 1;fi
ctl compare base.lab copy.lab
ctl cost base.lab | grep "USD/month 48"
ctl export base.lab diagram.svg
grep -q shop.test diagram.svg
ctl stress base.lab shop.test 180 30 | grep "OK 5400"
ctl stress copy.lab shop.test 180 30
ctl stress /src/office.lab work.test 30 5
ctl stress /src/saas.lab api.test 30 5
if ctl stress base.lab shop.test 999999 999999; then exit 1;fi
echo "OK CLI, isolated plans and load limits"'
