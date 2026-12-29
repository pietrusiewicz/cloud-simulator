#!/bin/bash
set -eu
podman run --rm --network none -v "$PWD:/src:Z" -w /src localhost/cloud-vm sh -ec '
for key in cirros debian; do
  xorriso -as mkisofs -quiet -V cidata -J -R -o "/tmp/$key.iso" "seeds/$key"
  gzip -n -c "/tmp/$key.iso" > "$key.iso.gz"
done'
