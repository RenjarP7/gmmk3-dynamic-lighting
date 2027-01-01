#!/usr/bin/env python3
# ====================================================================================================
#  HELPER SCRIPT  -  not one of the programs of this project (those are in src/)
#
#  Does:     patches your own copy of firmware 0002 into the variants 0003 and 0004, or into your own selection
#  Changes:  only the folder build/ (does not flash anything)
#  Run:      python3 helper-scripts/build/build_firmware.py [--config custom-firmware.json]   (WSL or Linux)
# ====================================================================================================
"""Builds patched GMMK 3 100% ISO firmware images from the original v0002. Flashes nothing.

Without arguments: the two fixed variants bugfix (0003) and lamparray (0004).
With --config: the variant "custom" with the patches, version number and Fn combinations of that file (docs/custom-firmware.md).
Needs gcc-arm-none-eabi. Output: build/firmware/<variant>/USB/ (same layout as the vendor package) and build/firmware/manifest.json
"""
import argparse, hashlib, json, re, shutil, struct, subprocess, sys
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
LED_WAKE = {
    0x08010EA4: (0x08007724, 'gd_led_wake'),            # main loop: wake-up by key press during USB suspend
    0x08010ECA: (0x08007724, 'gd_led_wake'),            # main loop: USB resume by the PC
    0x080092E2: (0x08007724, 'gd_led_wake'),            # light switched on by holding the knob
}
STANDBY_WAKE = {0x0800E668: (0x08007724, 'gd_standby_wake')}    # end of the keyboard's own standby
KNOB = {0x0800E260: (0x080113B0, 'gd_knob')}            # press and hold of the knob, called in every key scan
FUNCTION = {0x08010950: (0x08008780, 'gd_function')}    # keyboard functions of the Fn keys
ACTIONS = {
    0x0800E9F2: (0x0800EB08, 'gd_tick'),                # interrupt, every millisecond
    0x08010ED0: (0x08010A58, 'gd_reports'),             # main loop: send reports to the PC
    0x0800E256: (0x08008130, 'gd_turn'),                # knob turned
    0x0801140A: (0x080107DC, 'gd_press'),               # knob pressed shortly
    0x080113CE: (0x080107DC, 'gd_press'),               # and released
}
LAMPARRAY = {
    0x0800EF84: (0x0800F588, 'gd_get_hid_descriptor'),
    0x0800EF0E: (0x0800F634, 'gd_get_report'),
    0x0800EF44: (0x0800F6A0, 'gd_set_report'),          # SETUP stage
    0x0800EED0: (0x0800F6A0, 'gd_set_report'),          # after the data stage
    0x0801114E: (0x08009548, 'gd_render'),
    0x080090EA: (0x0800A914, 'gd_overlay'),
    0x080112CA: (0x0800E610, 'gd_loop_end'),
}
FULL_POWER = {
    0x08010FAA: (0x080099EC, 'gd_apply_brightness'),    # brightness keys
    0x08011008: (0x080099EC, 'gd_apply_brightness'),    # profile or effect changed
    0x0800E66C: (0x080099EC, 'gd_apply_brightness'),    # end of the keyboard's own standby
}
HOLD_TIME, ORIGINAL_HOLD_MS = 0x080113E0, 2700          # movw r1, #2700: ms to hold the knob for light off / on
FN_CODE, FN_TYPE = 0x080123C6, 0x08012348               # tables of the Fn layer, index = LED number of the key
KNOB_KEY = 20                                           # index of the knob in these tables
FIRST_MACRO, MAX_MACROS, MAX_STEPS = 0x80, 64, 3000     # function codes of the macros, see hooks.c
TAP_MS = 20                                             # how long a key is held that a macro only taps
MAX_WAIT_MS = 60000

# Everything that can be chosen, with the values of the unchanged original (= what is used if a config file leaves it out).
DEFAULTS = dict(brightnessFix=False, lightSwitchFix=False, dynamicLighting=False, fullBrightnessForWindows=False,
                knobHoldMs=ORIGINAL_HOLD_MS, knobDoublePress=True, knobLeft=None, knobRight=None, knobFnLeft=None, knobFnRight=None,
                knobPress=None, profileKeys=True, fnKeys={}, macros={})
KNOB_TURNS = 'knobLeft', 'knobRight', 'knobFnLeft', 'knobFnRight'       # None = as in the original
BUGFIX = {**DEFAULTS, 'version': '0003', 'brightnessFix': True, 'lightSwitchFix': True, 'knobHoldMs': 1500}
VARIANTS = {
    'bugfix':    BUGFIX,
    'lamparray': {**BUGFIX, 'version': '0004', 'dynamicLighting': True, 'fullBrightnessForWindows': True},
}

def fn_actions():
    return json.loads((SOURCE / 'fn-actions.json').read_text(encoding='utf-8'))

def key_numbers():
    """Name of every key of the Fn layer -> index in the Fn tables."""
    text = (DRIVER / 'Lamps.g.h').read_text(encoding='utf-8')
    keys = {n: int(i) for i, n in re.findall(r'\{\s*(\d+),[^}]*\}, // (\w+)', text) if not re.match(r'Badge|Side[LR]\d', n)}
    return {**keys, 'Knob': KNOB_KEY}

def fn_entry(action, actions, macros=()):
    """'key:Ctrl+Shift+Escape', 'media:Mute', 'mouse:Back', 'keyboard:LightOnOff', 'macro:name' or 'none' -> (code, type) in the Fn tables."""
    if action == 'none': return 0, 0
    kind, _, name = action.partition(':')
    if kind == 'key':
        *modifiers, key = name.split('+')
        if key in actions['key'] and all(m in actions['modifiers'] for m in modifiers) and len(set(modifiers)) == len(modifiers):
            usage = actions['key'][key]
            if not modifiers: return usage, 2 if usage >= 0xE0 else 1
            if 0x67 < usage < 0xE0: raise ValueError(f'"{action}": {key} cannot be combined with other keys')
            return usage, 0xE0 | sum(actions['modifiers'][m] for m in modifiers)
    elif kind == 'media' and name in actions['media']: return actions['media'][name], 3
    elif kind == 'mouse' and name in actions['mouse']: return actions['mouse'][name], 9
    elif kind == 'keyboard' and name in actions['keyboard']: return tuple(actions['keyboard'][name])
    elif kind == 'macro':
        if name in macros: return FIRST_MACRO + list(macros).index(name), 6
        raise ValueError(f'there is no macro "{name}"')
    raise ValueError(f'"{action}" is not a known action (see src/firmware-patch/fn-actions.json)')

def macro_steps(macro, actions):
    """['key:Ctrl+KeyC', 'wait:100', 'down:KeyA', 'up:KeyA', 'media:Mute'] -> [(code, type, ms to wait afterwards)]"""
    steps, held = [], []
    def usage(name):
        if name not in actions['key']: raise ValueError(f'unknown key "{name}"')
        return actions['key'][name], 2 if actions['key'][name] >= 0xE0 else 1
    def press(entry, wait=0): held.append(entry); steps.append([*entry, wait])
    def release(entry, wait=0): held.remove(entry); steps.append([entry[0], entry[1] | 0x80, wait])
    for text in macro:
        kind, _, name = text.partition(':') if isinstance(text, str) else ('', '', '')
        if kind == 'wait':
            if not re.fullmatch('[0-9]{1,5}', name) or not 1 <= int(name) <= MAX_WAIT_MS: raise ValueError(f'"{text}": 1 to {MAX_WAIT_MS} ms are possible')
            steps.append([0, 0, int(name)])
        elif kind == 'down':
            if usage(name) in held: raise ValueError(f'"{text}": the key is already held')
            press(usage(name))
        elif kind == 'up':
            if usage(name) not in held: raise ValueError(f'"{text}": the key is not held')
            release(usage(name))
        elif kind == 'key':
            fn_entry(text, {**actions, 'key': {k: min(v, 4) for k, v in actions['key'].items()}})          # F13 to F24 may be combined here
            *modifiers, key = name.split('+')
            entries = [(0xE0 + 'Ctrl Shift Alt Win'.split().index(m), 2) for m in modifiers] + [usage(key)]
            if len(set(entries)) < len(entries) or set(entries) & set(held): raise ValueError(f'"{text}": a key is already held')
            for e in entries: press(e)
            steps[-1][2] = TAP_MS
            for e in reversed(entries): release(e)
        elif kind in ('media', 'mouse'):
            entry = fn_entry(text, actions); press(entry, TAP_MS); release(entry)
        else: raise ValueError(f'"{text}" is not a known step')
    for entry in reversed(held[:]): release(entry)                                     # never leave a key pressed
    return [tuple(s) for s in steps]

def read_config(path):
    try: data = json.loads(Path(path).read_text(encoding='utf-8-sig'))
    except (OSError, ValueError) as e: raise SystemExit(f'{path}: {e}')
    try: return check_config(data)
    except ValueError as e: raise SystemExit(f'{path}: {e}')

def check_config(data):
    if not isinstance(data, dict): raise ValueError('a JSON object is expected')
    unknown = set(data) - set(DEFAULTS) - {'version'}
    if unknown: raise ValueError(f'unknown setting: {", ".join(sorted(unknown))}')
    cfg = {**DEFAULTS, **data}
    version = cfg.get('version')
    if not isinstance(version, str) or not re.fullmatch('[0-9A-Fa-f]{4}', version): raise ValueError('"version" must be 4 hexadecimal digits, for example "0100"')
    cfg['version'] = version.upper()
    if int(version, 16) <= 2: raise ValueError('version 0000 to 0002 is reserved for the original firmware')
    for name, default in DEFAULTS.items():
        if isinstance(default, bool) and not isinstance(cfg[name], bool): raise ValueError(f'"{name}" must be true or false')
    if type(cfg['knobHoldMs']) is not int or not 300 <= cfg['knobHoldMs'] <= 10000: raise ValueError('"knobHoldMs" must be a whole number from 300 to 10000')
    if cfg['fullBrightnessForWindows'] and not cfg['dynamicLighting']: raise ValueError('"fullBrightnessForWindows" needs "dynamicLighting"')
    if not isinstance(cfg['fnKeys'], dict): raise ValueError('"fnKeys" must be an object like {"KeyB": "keyboard:LightOnOff"}')
    actions, keys, macros = fn_actions(), key_numbers(), cfg['macros']
    if not isinstance(macros, dict): raise ValueError('"macros" must be an object like {"Copy": ["key:Ctrl+KeyC"]}')
    for name, macro in macros.items():
        if not 1 <= len(name) <= 40 or not name.isprintable(): raise ValueError(f'macro name "{name}": 1 to 40 characters are possible')
        if not isinstance(macro, list) or not macro: raise ValueError(f'macro "{name}" must be a list with at least one step')
        try: macro_steps(macro, actions)
        except ValueError as e: raise ValueError(f'macro "{name}": {e}')
    if len(macros) > MAX_MACROS: raise ValueError(f'not more than {MAX_MACROS} macros are possible')
    total = sum(len(macro_steps(m, actions)) for m in macros.values())
    if total > MAX_STEPS: raise ValueError(f'the macros are too long: {total} steps, {MAX_STEPS} are possible')
    for name in (*KNOB_TURNS, 'knobPress'):
        if cfg[name] is None: continue
        if not isinstance(cfg[name], str): raise ValueError(f'"{name}" must be a text')
        fn_entry(cfg[name], actions, macros)
    for key, action in cfg['fnKeys'].items():
        if key in actions['fixedKeys']: raise ValueError(f'Fn + {key} cannot be changed, the keyboard needs it itself')
        if key not in keys: raise ValueError(f'unknown key "{key}"')
        if not isinstance(action, str): raise ValueError(f'the action of "{key}" must be a text')
        fn_entry(action, actions, macros)
    return cfg

def own_actions(cfg):
    """Does the build need the code for the knob and for macros?"""
    return any(cfg[n] is not None for n in (*KNOB_TURNS, 'knobPress')) or any(a.startswith('macro:') for a in cfg['fnKeys'].values())

def calls_for(cfg):
    """Only the places that the chosen patches really need are redirected."""
    light_key = 'keyboard:LightOnOff' in cfg['fnKeys'].values()
    calls = {}
    if cfg['brightnessFix'] or cfg['lightSwitchFix'] or cfg['fullBrightnessForWindows']: calls.update(LED_WAKE)
    if cfg['lightSwitchFix']: calls.update(STANDBY_WAKE)
    if cfg['lightSwitchFix'] or not cfg['knobDoublePress'] or cfg['knobHoldMs'] != ORIGINAL_HOLD_MS: calls.update(KNOB)
    if light_key or not cfg['profileKeys'] or own_actions(cfg): calls.update(FUNCTION)
    if own_actions(cfg): calls.update(ACTIONS)
    if cfg['dynamicLighting']: calls.update(LAMPARRAY)
    if cfg['fullBrightnessForWindows']: calls.update(FULL_POWER)
    return calls

def movw_r1(value):
    """Thumb-2 instruction movw r1, #value"""
    return struct.pack('<HH', 0xF240 | (value >> 11 & 1) << 10 | value >> 12, (value >> 8 & 7) << 12 | 1 << 8 | value & 0xFF)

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

def generate_actions(build, cfg):
    actions, macros = fn_actions(), cfg['macros']
    entry = lambda name: '{ %d, %d }' % (fn_entry(cfg[name], actions, macros) if cfg[name] is not None else (0, 0xFF))
    steps, starts = [], [0]
    for macro in macros.values(): steps += macro_steps(macro, actions); starts.append(len(steps))
    out = [f'static const Action gd_turn_actions[4] = {{ {", ".join(entry(n) for n in KNOB_TURNS)} }};',
           f'static const Action gd_press_action = {entry("knobPress")};',
           f'static const u16 gd_macros[] = {{ {", ".join(map(str, starts))} }};       // first step of every macro, then the end',
           'static const Step gd_steps[] = {', *(f'    {{ {c}, {t}, {w} }},' for c, t, w in steps or [(0, 0, 0)]), '};']
    (build / 'actions.h').write_text('\n'.join(out) + '\n')

def compile_hooks(build, cfg, calls):
    elf = build / 'hooks.elf'
    entries = [n for _, n in calls.values()]
    switches = dict(FIX_BRIGHTNESS='brightnessFix', FIX_LIGHT_SWITCH='lightSwitchFix', KNOB_DOUBLE_PRESS='knobDoublePress',
                    PROFILE_KEYS='profileKeys', LAMPARRAY='dynamicLighting', FULL_POWER='fullBrightnessForWindows')
    subprocess.run(['arm-none-eabi-gcc', '-mcpu=cortex-m3', '-mthumb', '-Os', '-std=c11', '-ffreestanding', '-nostdlib',
                    '-ffunction-sections', '-fdata-sections', '-fno-tree-loop-distribute-patterns', '-Wall', '-Wextra',
                    '-Werror', *(f'-D{m}={int(cfg[n])}' for m, n in switches.items()),
                    f'-DFN_FUNCTION={int("gd_function" in entries)}', f'-DACTIONS={int("gd_turn" in entries)}', f'-I{build}', '-Wl,--gc-sections', '-Wl,--build-id=none',
                    f'-Wl,-e,{entries[0]}', *dict.fromkeys(f'-Wl,-u,{n}' for n in entries), '-Wl,-T', str(SOURCE / 'link.ld'),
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
    generate_actions(build, cfg)
    calls, version = calls_for(cfg), int(cfg['version'], 16)
    code, symbols = compile_hooks(build, cfg, calls) if calls else (b'', {})
    image, changes = bytearray(original), []
    for addr, (old, new) in calls.items():
        assert bl_target(image, addr) == old, hex(addr)
        replace(image, addr, bl_encode(addr, old), bl_encode(addr, symbols[new]), changes, f'BL {old:08X} -> {new}')
        assert bl_target(image, addr) == symbols[new]
    if cfg['knobHoldMs'] != ORIGINAL_HOLD_MS:
        replace(image, HOLD_TIME, movw_r1(ORIGINAL_HOLD_MS), movw_r1(cfg['knobHoldMs']), changes, f'hold the knob {cfg["knobHoldMs"]} ms instead of 2700 ms')
    actions, keys = fn_actions(), key_numbers()
    for key, action in cfg['fnKeys'].items():
        for table, value in zip((FN_CODE, FN_TYPE), fn_entry(action, actions, cfg['macros'])):
            o = table + keys[key] - BASE
            replace(image, BASE + o, original[o:o + 1], bytes([value]), changes, f'Fn + {key}: {action}')
    dev = original.find(bytes.fromhex('12010002000000402d34d1e30200'))
    assert dev == 0xB102
    replace(image, BASE + dev + 12, b'\x02\x00', struct.pack('<H', version), changes, 'bcdDevice')
    if cfg['dynamicLighting']:
        hid = original.find(bytes.fromhex('092110010001221800'))
        assert hid > 0 and original.count(bytes.fromhex('092110010001221800')) == 1
        replace(image, BASE + hid + 7, b'\x18\x00', struct.pack('<H', len(descriptor)), changes,
                'length of the report descriptor of MI_02')
    variables = [a for a in symbols.values() if 0x20000000 <= a]
    if variables:
        replace(image, 0x08013124, struct.pack('<I', RAM_CLEAR_OLD), struct.pack('<I', RAM_CLEAR_NEW), changes,
                'extend the start-up RAM clearing to the new variables')
        assert 0x20003540 <= min(variables) and max(variables) < 0x2000021C + RAM_CLEAR_NEW <= 0x20009000
    if code: image += bytes(CODE - BASE - len(image)) + code
    assert len(image) < MAX_SIZE

    out = OUT / name / 'USB'
    out.mkdir(parents=True, exist_ok=True)
    for old in out.glob(f'Gmmk3_ISO_Wired_*_{name}.bin'): old.unlink()          # an earlier build with another version number
    stem = f'Gmmk3_ISO_Wired_{cfg["version"]}_{name}'
    (out / f'{stem}.bin').write_bytes(image)
    shutil.copyfile(PACKAGE / 'FWUpdate.exe', out / 'FWUpdate.exe')
    ini = (PACKAGE / 'info.ini').read_bytes()
    assert ini.count(ORIGINAL.stem.encode()) == 1
    (out / 'info.ini').write_bytes(ini.replace(ORIGINAL.stem.encode(), stem.encode()))
    sha = lambda p: hashlib.sha256(p.read_bytes()).hexdigest().upper()
    print(f'{name:10} {stem}.bin  {len(image)} bytes (+{len(image) - len(original)}), sum 0x{sum(image) & 0xFFFF:04X}, '
          f'{len(changes)} changes in the original')
    return dict(version=cfg['version'], config={k: v for k, v in cfg.items() if k != 'version'}, file=f'{stem}.bin', size=len(image), sum16=f'0x{sum(image) & 0xFFFF:04X}',
                sha256={p.name: sha(p) for p in sorted(out.iterdir()) if p.name in (f'{stem}.bin', 'info.ini', 'FWUpdate.exe')},
                codeAddress=f'0x{CODE:08X}', symbols={n: f'0x{a:08X}' for n, a in sorted(symbols.items()) if n.startswith('gd_')},
                changes=changes)

def main():
    parser = argparse.ArgumentParser(description='Builds patched firmware from your own original 0002. Flashes nothing.')
    parser.add_argument('--config', metavar='FILE', help='build the variant "custom" from this file instead of 0003 and 0004')
    args = parser.parse_args()
    variants = {'custom': read_config(args.config)} if args.config else VARIANTS
    for name in (ORIGINAL.name, 'FWUpdate.exe', 'info.ini'):
        if not (PACKAGE / name).is_file():
            raise SystemExit(f'vendor/{name} is missing (see vendor/README.md).')
    original = ORIGINAL.read_bytes()
    if hashlib.sha256(original).hexdigest() != ORIGINAL_SHA256:
        raise SystemExit('The original firmware has an unexpected checksum.')
    path = OUT / 'manifest.json'
    manifest = json.loads(path.read_text()) if path.is_file() else {}            # keep the variants that are not built now
    manifest.update({n: build_variant(n, c, original) for n, c in variants.items()})
    path.write_text(json.dumps(manifest, indent=2) + '\n')

if __name__ == '__main__':
    sys.exit(main())
