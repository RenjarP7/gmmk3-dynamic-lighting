/* Behind the original image (ends at 0x08013174) and behind the original stack (ends at 0x20003538). */
MEMORY {
    FLASH (rx) : ORIGIN = 0x08013180, LENGTH = 16K
    RAM (rw)   : ORIGIN = 0x20003540, LENGTH = 0x7F0
}
SECTIONS {
    .text : { KEEP(*(.text .text.*)) *(.rodata .rodata.*) . = ALIGN(4); } > FLASH
    .bss (NOLOAD) : { *(.bss .bss.*) *(COMMON) } > RAM
    .data : { *(.data .data.*) } > FLASH
    /DISCARD/ : { *(.ARM.*) *(.comment) *(.note*) *(.eh_frame*) }
    ASSERT(SIZEOF(.data) == 0, "initialised data is not supported")
}
