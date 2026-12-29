#!/bin/sh
set -eu
arch=$(uname -m)
case "$arch" in
aarch64) set -- -machine virt -cpu cortex-a57 -append 'console=ttyAMA0 quiet panic=-1' ;;
x86_64) set -- -machine pc -cpu max -append 'console=ttyS0 quiet panic=-1' ;;
*) exit 2 ;;
esac
exec timeout 60 qemu-system-"$arch" "$@" -accel tcg -m 256 -smp 1 -nographic -monitor none -nic none -no-reboot -kernel /boot/vmlinuz-virt -initrd /boot/demo.cpio
