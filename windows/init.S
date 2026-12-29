.global _start
.text
_start:
    mov x0, #1
    adr x1, message
    mov x2, #length
    mov x8, #64
    svc #0
    movz w0, #0xdead
    movk w0, #0xfee1, lsl #16
    movz w1, #0x1969
    movk w1, #0x2812, lsl #16
    movz w2, #0xfedc
    movk w2, #0x4321, lsl #16
    mov x3, #0
    mov x8, #142
    svc #0
1:  b 1b
message: .ascii "CLOUD_READY Linux ARM64 / Cloud Simulator 2.2.0\n"
.equ length, . - message
