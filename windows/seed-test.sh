#!/bin/bash
set -eu
cp debian.iso.gz /tmp/cloud-images/
podman run --rm --network none -v /tmp/cloud-images:/images:Z -w /tmp localhost/cloud-vm sh -ec '
gzip -dc /images/debian.iso.gz >seed.iso
cp /images/debian.qcow2 disk.qcow2
qemu-img info disk.qcow2
qemu-img resize -f qcow2 disk.qcow2 12G
(sleep 90; echo screendump /images/boot.png -f png; sleep 90; echo screendump /images/debian.png -f png; sleep 2; echo quit) | qemu-system-x86_64 -machine pc -accel tcg -smp 2 -m 1536 -netdev user,id=lab,restrict=on -device virtio-net-pci,netdev=lab,romfile= -object rng-builtin,id=rng0 -device virtio-rng-pci,rng=rng0 -vga std -display none -serial file:/images/debian.log -monitor stdio -drive file=disk.qcow2,format=qcow2,if=virtio -drive media=cdrom,format=raw,readonly=on,file=seed.iso'
