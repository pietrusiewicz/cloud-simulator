#!/bin/bash
set -eu
mkdir -p screenshots
timeout 120 podman run --rm --network none -v "$PWD:/src:ro,Z" -v "$PWD/screenshots:/out:Z" -w /tmp localhost/cloud-vm sh -ec '
mkdir cd
printf "%s\n" "bits 16" "mov al,79" "out 0xe9,al" "mov al,75" "out 0xe9,al" "xor ah,ah" "int 0x16" "out 0xe9,al" "cli" "hlt" "times 2048-(\$-\$\$) db 0" > demo.asm
nasm -f bin -o cd/start.bin demo.asm
xorriso -as mkisofs -quiet -o test.iso -b start.bin -no-emul-boot -boot-load-size 4 cd
xvfb-run -a mono /src/CloudSimulator.exe --tests'
