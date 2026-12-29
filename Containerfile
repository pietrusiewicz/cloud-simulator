FROM docker.io/library/alpine:3.22
RUN apk add --no-cache linux-virt busybox-static qemu-system-$(uname -m) && mkdir -p /guest/bin /guest/dev /guest/proc && cp /bin/busybox.static /guest/bin/busybox
COPY init /guest/init
RUN chmod +x /guest/init && cd /guest && find . | cpio -o -H newc > /boot/demo.cpio
COPY boot /boot/demo
RUN chmod +x /boot/demo
ENTRYPOINT ["/boot/demo"]
