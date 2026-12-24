#!/usr/bin/env python3
# ====================================================================================================
#  HELPER SCRIPT  -  not one of the programs of this project (those are in src/)
#
#  Does:     patches your own copy of firmware 0002 into the variants 0003 and 0004
#  Changes:  only the folder build/ (does not flash anything)
#  Run:      python3 helper-scripts/build/build_firmware.py   (WSL or Linux)
# ====================================================================================================
"""Builds patched GMMK 3 100% ISO firmware images from the original v0002. Flashes nothing.

Needs gcc-arm-none-eabi. Output: build/firmware/<variant>/USB/ (same layout as the vendor package) and build/firmware/manifest.json
"""
import hashlib, json, re, shutil, struct, subprocess, sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
SOURCE = REPO / 'src/firmware-patch'
OUT = REPO / 'build/firmware'
WORK = REPO / 'build/firmware-work'
PACKAGE = REPO / 'vendor'       # the user's own copy of the vendor package, see vendor/README.md
ORIGINAL = PACKAGE / 'Gmmk3_Ditto_UK_Wired_104_V0002_20240726.bin'
ORIGINAL_SHA256 = '528500099fcd6b5ea20d563de6577f742ce3452b433264fe160f418c05d2e15c'
DRIVER = REPO / 'src/Gmmk3LampArray'

BASE = 0x08007000
CODE = 0x08013180
RAM_CLEAR_OLD, RAM_CLEAR_NEW = 0x331C, 0x331C + 0x800   # length of the start-up clearing from 0x2000021C
MAX_SIZE = 100000                                       # file buffer of FWUpdate.exe

# call site -> (original target, replacement)
FIXES = {
    0x08010EA4: (0x08007724, 'gd_led_wake'),            # main loop: wake-up by key press during USB suspend
    0x08010ECA: (0x08007724, 'gd_led_wake'),            # main loop: USB resume by the PC
    0x080092E2: (0x08007724, 'gd_led_wake'),            # light switched on by holding the knob
    0x0800E668: (0x08007724, 'gd_standby_wake'),        # end of the keyboard's own standby
    0x0800E260: (0x080113B0, 'gd_knob'),                # press and hold of the knob, called in every key scan
}
HOLD_TIME = 0x080113E0, '40f68c21', '40f2dc51'          # movw r1, #2700 -> #1500: ms to hold the knob for light off / on
LAMPARRAY = {
    0x0800EF84: (0x0800F588, 'gd_get_hid_descriptor'),
    0x0800EF0E: (0x0800F634, 'gd_get_report'),
    0x0800EF44: (0x0800F6A0, 'gd_set_report'),          # SETUP stage
    0x0800EED0: (0x0800F6A0, 'gd_set_report'),          # after the data stage
    0x0801114E: (0x08009548, 'gd_render'),
    0x080090EA: (0x0800A914, 'gd_overlay'),
    0x080112CA: (0x0800E610, 'gd_loop_end'),
    0x08010FAA: (0x080099EC, 'gd_apply_brightness'),    # brightness keys
    0x08011008: (0x080099EC, 'gd_apply_brightness'),    # profile or effect changed
    0x0800E66C: (0x080099EC, 'gd_apply_brightness'),    # end of the keyboard's own standby
}
VARIANTS = {
    'bugfix':    dict(version=0x0003, lamparray=0, calls=FIXES),
    'lamparray': dict(version=0x0004, lamparray=1, calls={**FIXES, **LAMPARRAY}),
}

def bl_target(image, addr):
    h1, h2 = struct.unpack_from('<HH', image, addr - BASE)
    if h1 >> 11 != 0b11110 or h2 >> 14 != 3 or not h2 >> 12 & 1:
        raise SystemExit(f'{addr:08X}: not a BL')
    s = h1 >> 10 & 1
    i1, i2 = 1 - ((h2 >> 13 & 1) ^ s), 1 - ((h2 >> 11 & 1) ^ s)
    off = s << 24 | i1 << 23 | i2 << 22 | (h1 & 0x3FF) << 12 | (h2 & 0x7FF) << 1
    return addr + 4 + (off - (1 << 25) if s else off)

def bl_encode(addr, target):
    off = target - (addr + 4)
    assert off % 2 == 0 and -(1 << 24) <= off < 1 << 24
    s = off < 0
    j1, j2 = 1 - ((off >> 23 & 1) ^ s), 1 - ((off >> 22 & 1) ^ s)
    return struct.pack('<HH', 0xF000 | s << 10 | off >> 12 & 0x3FF, 0xD000 | j1 << 13 | j2 << 11 | off >> 1 & 0x7FF)

def replace(image, addr, old, new, changes, why):
    o = addr - BASE
    assert len(old) == len(new)
    if image[o:o + len(old)] != old:
        raise SystemExit(f'{addr:08X}: expected {old.hex()}, found {image[o:o + len(old)].hex()} ({why})')
    image[o:o + len(new)] = new
    changes.append(dict(address=f'0x{addr:08X}', old=old.hex(), new=new.hex(), reason=why))

def generate(build):
    """Reuses the descriptor and lamp table of the working Windows driver."""
    text = re.sub(r'//[^\n]*', '', (DRIVER / 'LampArray.h').read_text(encoding='utf-8'))
    ids = dict(re.findall(r'#define (LAMPARRAY_REPORT_\w+)\s+(\d+)', text))
    body = re.search(r'g_LampArrayReportDescriptor\[\] = \{(.*?)\};', text, re.S)[1]
    lamp_array = bytes(int(ids.get(t, t), 0) for t in re.split(r'[,\s]+', body) if t)
    original = bytes.fromhex('0601ff0901a101850715 0026ff000920750896 0701b102c0'.replace(' ', ''))
    data = original + lamp_array
    (build / 'report_descriptor.h').write_text('#define GD_REPORT_DESCRIPTOR ' + ','.join(map(hex, data)) + '\n')

    text = (DRIVER / 'Lamps.g.h').read_text(encoding='utf-8')
    size = dict(re.findall(r'#define GMMK3_(\w+) (\d+)', text))
    lamps = [tuple(int(v, 0) for v in m) for m in
             re.findall(r'\{\s*(\d+),\s*(\d+),\s*(\d+),\s*(\d+),\s*(0x[0-9A-Fa-f]+)\s*\}', text)]
    assert len(lamps) == int(size['LAMP_COUNT']) == 124
    assert all(x % 100 == 0 and y % 100 == 0 and led < 147 for led, x, y, _, _ in lamps)
    assert len({l[0] for l in lamps}) == 124
    out = [f'#define GD_LAMP_COUNT {len(lamps)}']
    out += [f'#define GD_BOX_{k}_UM {size["BOX_" + k + "_UM"]}' for k in ('WIDTH', 'HEIGHT', 'DEPTH')]
    out += ['typedef struct { u16 x, y; u8 led, purposes, binding; } GdLamp;   // x, y in 100 um',
            'static const GdLamp gd_lamps[GD_LAMP_COUNT] = {']
    out += [f'    {{ {x // 100}, {y // 100}, {led}, {p}, {b} }},' for led, x, y, p, b in lamps] + ['};']
    (build / 'lamps.h').write_text('\n'.join(out) + '\n')
    return data

def compile_hooks(build, lamparray):
    elf = build / 'hooks.elf'
    entries = [n for _, n in VARIANTS['lamparray' if lamparray else 'bugfix']['calls'].values()]
    subprocess.run(['arm-none-eabi-gcc', '-mcpu=cortex-m3', '-mthumb', '-Os', '-std=c11', '-ffreestanding', '-nostdlib',
                    '-ffunction-sections', '-fdata-sections', '-fno-tree-loop-distribute-patterns', '-Wall', '-Wextra',
                    '-Werror', f'-DVARIANT_LAMPARRAY={lamparray}', f'-I{build}', '-Wl,--gc-sections', '-Wl,--build-id=none',
                    '-Wl,-e,gd_led_wake', *{f'-Wl,-u,{n}' for n in entries}, '-Wl,-T', str(SOURCE / 'link.ld'),
                    str(SOURCE / 'hooks.c'), '-o', str(elf)], check=True)
    raw = build / 'hooks.bin'
    subprocess.run(['arm-none-eabi-objcopy', '-O', 'binary', '-j', '.text', str(elf), str(raw)], check=True)
    symbols = {n: int(a, 16) & ~1 for a, _, n in
               (l.split() for l in subprocess.check_output(['arm-none-eabi-nm', str(elf)], text=True).splitlines()
                if len(l.split()) == 3)}
    return raw.read_bytes(), symbols

def build_variant(name, cfg, original):
    build = WORK / name
    build.mkdir(parents=True, exist_ok=True)
    descriptor = generate(build)
    code, symbols = compile_hooks(build, cfg['lamparray'])
    image, changes = bytearray(original), []
    for addr, (old, new) in cfg['calls'].items():
        assert bl_target(image, addr) == old, hex(addr)
        replace(image, addr, bl_encode(addr, old), bl_encode(addr, symbols[new]), changes, f'BL {old:08X} -> {new}')
        assert bl_target(image, addr) == symbols[new]
    replace(image, HOLD_TIME[0], bytes.fromhex(HOLD_TIME[1]), bytes.fromhex(HOLD_TIME[2]), changes, 'hold the knob 1.5 s instead of 2.7 s')
    dev = original.find(bytes.fromhex('12010002000000402d34d1e30200'))
    assert dev == 0xB102
    replace(image, BASE + dev + 12, b'\x02\x00', struct.pack('<H', cfg['version']), changes, 'bcdDevice')
    if cfg['lamparray']:
        hid = original.find(bytes.fromhex('092110010001221800'))
        assert hid > 0 and original.count(bytes.fromhex('092110010001221800')) == 1
        replace(image, BASE + hid + 7, b'\x18\x00', struct.pack('<H', len(descriptor)), changes,
                'length of the report descriptor of MI_02')
        replace(image, 0x08013124 - 0, struct.pack('<I', RAM_CLEAR_OLD), struct.pack('<I', RAM_CLEAR_NEW), changes,
                'extend the start-up RAM clearing to the new variables')
        end = max(a for n, a in symbols.items() if 0x20000000 <= a)
        assert 0x20003540 <= end < 0x2000021C + RAM_CLEAR_NEW <= 0x20009000
    image += bytes(CODE - BASE - len(image)) + code
    assert len(image) < MAX_SIZE

    out = OUT / name / 'USB'
    out.mkdir(parents=True, exist_ok=True)
    stem = f'Gmmk3_ISO_Wired_{cfg["version"]:04X}_{name}'
    (out / f'{stem}.bin').write_bytes(image)
    shutil.copyfile(PACKAGE / 'FWUpdate.exe', out / 'FWUpdate.exe')
    ini = (PACKAGE / 'info.ini').read_bytes()
    assert ini.count(ORIGINAL.stem.encode()) == 1
    (out / 'info.ini').write_bytes(ini.replace(ORIGINAL.stem.encode(), stem.encode()))
    sha = lambda p: hashlib.sha256(p.read_bytes()).hexdigest().upper()
    print(f'{name:10} {stem}.bin  {len(image)} bytes (+{len(image) - len(original)}), sum 0x{sum(image) & 0xFFFF:04X}, '
          f'{len(changes)} changes in the original')
    return dict(version=f'{cfg["version"]:04X}', file=f'{stem}.bin', size=len(image), sum16=f'0x{sum(image) & 0xFFFF:04X}',
                sha256={p.name: sha(p) for p in sorted(out.iterdir()) if p.name in (f'{stem}.bin', 'info.ini', 'FWUpdate.exe')},
                codeAddress=f'0x{CODE:08X}', symbols={n: f'0x{a:08X}' for n, a in sorted(symbols.items()) if n.startswith('gd_')},
                changes=changes)

def main():
    for name in (ORIGINAL.name, 'FWUpdate.exe', 'info.ini'):
        if not (PACKAGE / name).is_file():
            raise SystemExit(f'vendor/{name} is missing (see vendor/README.md).')
    original = ORIGINAL.read_bytes()
    if hashlib.sha256(original).hexdigest() != ORIGINAL_SHA256:
        raise SystemExit('The original firmware has an unexpected checksum.')
    manifest = {n: build_variant(n, c, original) for n, c in VARIANTS.items()}
    (OUT / 'manifest.json').write_text(json.dumps(manifest, indent=2) + '\n')

if __name__ == '__main__':
    sys.exit(main())
