#!/usr/bin/env python3
# ====================================================================================================
#  HELPER SCRIPT  -  not one of the programs of this project (those are in src/)
#
#  Does:     runs the original and the patched firmware in an emulator and compares them
#  Changes:  nothing (no keyboard needed)
#  Run:      python3 helper-scripts/build/test_firmware.py [original|actions0..1|knob|bugfix|lamparray|custom|effects0..6|compare0..6|stress1..n]
# ====================================================================================================
"""Runs the ORIGINAL v0002 and the patched images in an ARM emulator (python3-unicorn) and compares their behaviour.

The real firmware code runs: start-up, main loop, USB control transfers, renderer. Only hardware access is simulated:
LED driver SPI, external SPI flash, key matrix, clocks and delays. No keyboard is needed or touched.
"""
import concurrent.futures, contextlib, io, json, multiprocessing, os, random, struct, sys, tempfile
from pathlib import Path
from capstone import *
from capstone.arm import *
from unicorn import *
from unicorn.arm_const import *

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_firmware as B

EFFECT, BRIGHT, STANDBY_MS, RESUME = 0x200000EC, 0x200000E4, 0x2000008C, 0x20000090
USB, TIMERS = 0x20002EDC, 0x2000006C      # TIMERS: 9 counters of 32 bits, the last one is STANDBY_MS
STACK_TOP, STACK_LOW = 0x20003538, 0x20003138
KNOB, LIGHT, LIGHT_REQUEST = 0x20000000, 0x200000F4, 0x200000A7     # state and timer of the knob, light switch
BRIGHT_CHANGED, SPEED_CHANGED, TURNED_RIGHT = 0x200000FF, 0x200000E7, 0x20000096
SPEED, PROFILE, LAYER, WIN_LOCK, ZONES = 0x200000E6, 0x20000035, 0x20000036, 0x200000AF, 0x20000200
RETURN = 0x0803FF00                       # unused flash, marks the end of a called function
FRAME1, FRAME2 = 0x20000CB5, 0x20000D8D

class Keyboard:
    factory = None      # SPI flash content after the firmware's own factory initialisation

    def __init__(self, image, profile_effect=7, brightness=8, blank=False, knob=False, real_time=False):
        if Keyboard.factory is None and not blank:
            Keyboard.factory = b''                                                   # first start with an empty SPI flash
            Keyboard.factory = bytes(Keyboard(B.ORIGINAL.read_bytes(), blank=True).boot().flash)
        self.uc = uc = Uc(UC_ARCH_ARM, UC_MODE_THUMB | UC_MODE_MCLASS)
        uc.mem_map(0x08000000, 0x40000); uc.mem_write(B.BASE, bytes(image)); uc.mem_write(RETURN, b'\xfe\xe7')
        uc.mem_protect(0x08000000, 0x40000, UC_PROT_READ | UC_PROT_EXEC)             # any write to the chip flash is an error
        uc.mem_map(0x20000000, 0x9000); uc.mem_write(0x20000000, b'\xA5' * 0x9000)   # random-like RAM at power-on
        uc.mem_map(0x40000000, 0x100000); uc.mem_map(0xE0000000, 0x100000)
        uc.mem_map(0x42000000, 0x2000000)                                         # bit-band alias (LED enable pin)
        self.flash = bytearray(b'\xFF' * 0x80000 if blank else Keyboard.factory)
        for i in range(0 if blank else 9):
            self.flash[0x5000 + i * 16 + 2] = profile_effect
            self.flash[0x5000 + i * 16 + 7] = brightness
        self.erased, self.written, self.key = [], [], 0
        self.asleep, self.sleep_access, self.chip_flash_access, self.foreign = False, [], [], []
        self.interrupt = None
        self.current = {1: [None] * 216, 2: [None] * 216}    # page 2 of the LED drivers = brightness
        self.pwm = {1: [None] * 216, 2: [None] * 216}        # page 1 = colours
        self.current_log = []
        self.min_sp, self.loops, self.stop_at = STACK_TOP, 0, None
        self.tx, self.rx, self.csr = bytearray(), bytearray(), 0
        r = lambda n: uc.reg_read(UC_ARM_REG_R0 + n)
        def led(chain, page, start, data):
            if page == 2: self.current_log.append((sorted(set(data)), self.pwm[1] + self.pwm[2]))    # colours shown at this moment
            for c in (1, 2):
                if chain & c and page in (1, 2):
                    (self.pwm if page == 1 else self.current)[c][start:start + len(data)] = data
        def erase(sector): self.erased.append(sector); self.flash[sector * 0x1000:(sector + 1) * 0x1000] = b'\xFF' * 0x1000
        def write(a, data): self.written.append(a); self.flash[a:a + len(data)] = bytes(x & y for x, y in zip(self.flash[a:a + len(data)], data))
        stubs = {
            0x080077D4: lambda: led(r(0), r(1), r(2), list(uc.mem_read(self.arg(4), r(3)))),
            0x08007888: lambda: led(r(0), r(1), r(2), [self.arg(4) & 0xFF] * r(3)),
            0x08007938: lambda: None,
            0x0800E738: lambda: uc.mem_write(r(1), bytes(self.flash[r(0):r(0) + r(2)])),
            0x0800E7E4: lambda: erase(r(0)),
            0x0800E84E: lambda: write(r(0), bytes(uc.mem_read(r(1), r(2)))),
            0x0800E688: lambda: self.erased.append('CHIP'),
            0x0800E14C: lambda: uc.reg_write(UC_ARM_REG_R0, self.key),     # key matrix: 1 = activity
        }
        # real_time: the firmware's own timer interrupt runs every millisecond, otherwise only its counters are increased
        self.reports, self.report_times, self.now, self.real_time, self.fetch_every = [], [], 0, real_time, 1
        if real_time: stubs[0x0800EB9C] = lambda: uc.reg_write(UC_ARM_REG_R0, 1)             # timer: yes, a millisecond is over
        if knob:                                                       # real key scan, only the pins are simulated
            del stubs[0x0800E14C]; stubs[0x08008B54] = lambda: None
            stubs[0x0800F128] = lambda: (self.reports.append(bytes(uc.mem_read(r(1), r(2))).hex()), self.report_times.append(self.now))   # key, media and mouse reports to the PC
        # clocks, delays, pins, USB PHY, HID input reports
        for a in (0x0800E8CC, 0x080104F4, 0x08011444, 0x0800E908, 0x0800A8E0, 0x0800EC98, 0x0800F17C, 0x0800EC28,
                  0x0800A3AC, 0x0800FE90, 0x08010A58, 0x0801050C, 0x0800AB48, 0x08008AF0, 0x08008004, 0x0800EA94, 0x0800A4A4):
            stubs[a] = lambda: None
        if knob: del stubs[0x08010A58]; stubs[0x08010500] = lambda: None
        hardware = {0x080077D4, 0x08007888, 0x08007938, 0x0800E738, 0x0800E7E4, 0x0800E84E}
        def on_stub(uc, address, size, fn):
            if self.asleep and address in hardware: self.sleep_access.append((hex(address), hex(uc.reg_read(UC_ARM_REG_LR))))
            fn(); uc.reg_write(UC_ARM_REG_PC, uc.reg_read(UC_ARM_REG_LR) | 1)
        for a, fn in stubs.items(): uc.hook_add(UC_HOOK_CODE, on_stub, fn, a, a)
        def on_block(uc, address, size, _):
            self.min_sp = min(self.min_sp, uc.reg_read(UC_ARM_REG_SP))
            if self.interrupt is not None:
                self.interrupt -= 1
                if self.interrupt < 0 and address != 0x08010DF8 and address not in stubs and not uc.reg_read(UC_ARM_REG_PRIMASK): uc.emu_stop()
        if not knob: uc.hook_add(UC_HOOK_BLOCK, on_block)                         # slow: stack use and interrupts are checked without the key scan
        def on_loop(uc, address, size, _):
            self.loops -= 1
            if self.loops < 0: uc.emu_stop(); return
            uc.mem_write(TIMERS, struct.pack('<9I', *(t + 1 & 0xFFFFFFFF for t in struct.unpack('<9I', uc.mem_read(TIMERS, 36)))))      # 1 loop = 1 ms
            self.now += 1
            if knob and self.now % self.fetch_every == 0: uc.mem_write(0x20000040, bytes(0x28))  # the PC has fetched all reports
            if self.real_time: return
            if self.r8(KNOB): uc.mem_write(KNOB + 2, struct.pack('<H', (struct.unpack('<H', uc.mem_read(KNOB + 2, 2))[0] + 1) & 0xFFFF))
        uc.hook_add(UC_HOOK_CODE, on_loop, None, 0x08010DF8, 0x08010DF8)
        def on_return(uc, address, size, _): self.returned = True; uc.emu_stop()
        uc.hook_add(UC_HOOK_CODE, on_return, None, RETURN, RETURN)
        self.usb_registers()
        uc.hook_add(UC_HOOK_MEM_READ | UC_HOOK_MEM_WRITE, lambda uc, acc, a, *_: self.chip_flash_access.append(hex(a)), None, 0x40017000, 0x40017FFF)
        # Every store instruction of the new code is decoded and its target address checked. (A general memory write hook
        # would be simpler, but it breaks conditional STM instructions in Unicorn 2.1.)
        disassembler, decoded, self.stores = Cs(CS_ARCH_ARM, CS_MODE_THUMB | CS_MODE_MCLASS), {}, 0
        disassembler.detail = True
        def on_new_code(uc, address, size, _):
            if address not in decoded:
                i = next(disassembler.disasm(bytes(uc.mem_read(address, size)), address, 1), None)
                assert i is not None, hex(address)
                decoded[address] = i if i.mnemonic.startswith(('str', 'stm')) else None
            i = decoded[address]
            if i is None: return
            reg = lambda n: uc.reg_read(globals()['UC_ARM_REG_' + i.reg_name(n).upper()])
            if i.mnemonic.startswith('stm'): target = reg(i.operands[0].reg) - 4
            else:
                m = i.operands[-1] if i.operands[-1].type == ARM_OP_MEM else i.operands[1]
                target = reg(m.mem.base) + (0 if i.post_index else m.mem.disp) + (reg(m.mem.index) << m.shift.value if m.mem.index else 0)
            self.stores += 1
            stack = STACK_LOW <= target < STACK_TOP; own = 0x20003540 <= target < 0x20003D38
            frame = FRAME1 <= target < FRAME2 + 216; usb = target in (USB + 8, USB + 12)
            table = target in range(0x20001025, 0x20001025 + 0x13 * 0x11, 0x11)           # brightness entries of the effect table
            if not (stack or own or frame or usb or table or target in (EFFECT, LIGHT, LIGHT_REQUEST, KNOB + 2, BRIGHT, BRIGHT_CHANGED, SPEED, SPEED_CHANGED, TURNED_RIGHT, TURNED_RIGHT + 1)): self.foreign.append((hex(address), i.mnemonic, hex(target)))
        uc.hook_add(UC_HOOK_CODE, on_new_code, None, B.CODE, max(B.CODE, B.BASE + len(image) - 1))

    def usb_registers(self):
        base = self.r32(0x0800EEB4); fifo = self.r32(0x0800F100)
        def read(uc, access, address, size, value, _):
            if address == base + 0x11: uc.mem_write(address, bytes([self.csr]))
            if address == fifo: uc.mem_write(address, bytes([self.rx.pop(0) if self.rx else 0]))
        def write(uc, access, address, size, value, _):
            if address == base + 0x11:
                self.ended |= bool(value & 8); self.stalled |= bool(value & 0x20)
                self.csr = (self.csr & ~1 if value & 0x40 else self.csr) | (value & 2)
            if address == fifo: self.tx.append(value & 0xFF)
        self.uc.hook_add(UC_HOOK_MEM_READ, read, None, base, base + 0x40)
        self.uc.hook_add(UC_HOOK_MEM_WRITE, write, None, base, base + 0x40)
        if not base <= fifo <= base + 0x40:
            self.uc.hook_add(UC_HOOK_MEM_READ, read, None, fifo, fifo); self.uc.hook_add(UC_HOOK_MEM_WRITE, write, None, fifo, fifo)

    def arg(self, n): return self.r32(self.uc.reg_read(UC_ARM_REG_SP) + (n - 4) * 4)
    def r32(self, a): return struct.unpack('<I', self.uc.mem_read(a, 4))[0]
    def w32(self, a, v): self.uc.mem_write(a, struct.pack('<I', v & 0xFFFFFFFF))
    def r8(self, a): return self.uc.mem_read(a, 1)[0]
    def w8(self, a, v): self.uc.mem_write(a, bytes([v]))

    def boot(self):
        self.uc.reg_write(UC_ARM_REG_SP, self.r32(B.BASE))
        self.uc.emu_start(0x080070D8 | 1, 0x08010DD0, count=2_000_000)         # C start-up up to main()
        assert self.uc.reg_read(UC_ARM_REG_PC) & ~1 == 0x08010DD0, 'main not reached'
        self.loops, self.min_sp = 0, STACK_TOP                                   # stack use counts from main() on
        self.uc.emu_start(0x08010DD0 | 1, 0xFFFFFFFF, count=5_000_000)
        self.w8(USB + 0x12, 2); self.w8(USB + 0x13, 2)                           # configured by the PC
        self.run(60); return self

    def run(self, ms):
        if ms <= 0: return
        if self.real_time and ms > 1:
            for _ in range(ms): self.run(1)
            return
        if self.real_time: self.call(0x0800E9E0)                                 # the real interrupt
        self.loops = ms
        self.uc.emu_start(0x08010DF8 | 1, 0xFFFFFFFF, count=60_000_000)
        assert self.loops < 0, 'main loop did not come back'

    def call(self, address, *args):
        """Like an interrupt between two main loop rounds: all registers are restored."""
        context = self.uc.context_save()
        for i, a in enumerate(args): self.uc.reg_write(UC_ARM_REG_R0 + i, a)
        self.uc.reg_write(UC_ARM_REG_SP, self.uc.reg_read(UC_ARM_REG_SP) - 0x20)
        self.uc.reg_write(UC_ARM_REG_LR, RETURN | 1)
        self.returned = False
        self.uc.emu_start(address | 1, 0xFFFFFFFF, count=1_000_000)
        assert self.returned, f'{address:08X} did not return'
        result = self.uc.reg_read(UC_ARM_REG_R0)
        self.uc.context_restore(context); return result

    def press_at(self, place, down): self.w8(0x20000647 + place, int(down)); self.w8(0x200006B7 + place, 1)   # key matrix: new state, changed
    def press_knob(self, down): self.press_at(11 * 8 + 6, down)
    def press_key(self, key, down, ms=2):
        """Waits for the next key scan (every 10 to 16 ms), so that several keys are seen one after the other."""
        self.press_at(MATRIX[key], down)
        for _ in range(50):
            self.run(1)
            if not self.r8(0x200006B7 + MATRIX[key]): break
        else: raise AssertionError('key scan does not run')
        self.run(ms)

    def turn_knob(self, right, ms=6):
        """One notch: the two pins of the knob change one after the other."""
        for pins in (1 if right else 2, 3): self.w32(0x40000010, pins << 8); self.run(ms // 2)

    def hold_knob(self, limit=4000):
        """Holds the knob until the light switch reacts. Returns the time in ms, or None."""
        before, n = self.r8(LIGHT), 0; self.press_knob(True)
        while self.r8(LIGHT) == before and n < limit: self.run(1); n += 1
        self.press_knob(False); self.run(30); return n if n < limit else None

    def suspend(self):
        """The real USB suspend interrupt of the firmware: LEDs off, clocks and pins to sleep; the main loop keeps running."""
        self.call(0x0800EC70); self.asleep = True
        assert self.r8(USB + 0x12) == 3 and self.brightness() == [0]

    def resume(self, by_key=False):
        self.asleep = False
        if by_key: self.w8(USB + 0x11, 1); self.key = 1; self.run(1); self.key = 0
        else: self.w32(RESUME, 3)

    def run_interrupted(self, ms, rng_, action):
        """Main loop with USB interrupts at random places (every basic block, not while interrupts are masked)."""
        self.loops, pc = ms, 0x08010DF8
        while True:
            self.interrupt = rng_.randrange(1, 4000)
            self.uc.emu_start(pc | 1, 0xFFFFFFFF, count=60_000_000)
            pending, self.interrupt = self.interrupt, None
            if self.loops < 0: return
            assert pending < 0, 'main loop stopped unexpectedly'
            pc = self.uc.reg_read(UC_ARM_REG_PC) & ~1
            action()

    def control(self, request_type, request, value, index, length, data=b''):
        """One USB control transfer through the real endpoint 0 handler. Returns bytes (IN), True (OUT) or None = STALL."""
        result = self.transfer(request_type, request, value, index, length, data)
        if self.stalled: self.csr = 4; self.call(0x0800ECA0)                     # hardware reports "stall sent"
        assert self.r8(0x2000021A) == 0, 'endpoint 0 not idle after the transfer'
        return result

    def transfer(self, request_type, request, value, index, length, data):
        self.tx.clear(); self.ended = self.stalled = False
        self.rx = bytearray(struct.pack('<BBHHH', request_type, request, value, index, length)); self.csr = 1
        self.call(0x0800ECA0)
        if self.stalled: return None
        if request_type & 0x80:
            for _ in range(40):
                if self.ended: break
                self.csr = 0; self.call(0x0800ECA0)
            assert self.ended, 'data stage not finished'
            return bytes(self.tx)
        for i in range(0, len(data), 64):
            self.rx = bytearray(data[i:i + 64]); self.csr = 1
            self.call(0x0800ECA0)
            if self.stalled: return None
        assert self.ended, 'status stage missing'
        return True

    def get_feature(self, rid, length): return self.control(0xA1, 1, 0x300 | rid, 2, length)
    def set_feature(self, data): return self.control(0x21, 9, 0x300 | data[0], 2, len(data), bytes(data))
    def colour(self, led):
        chain, off = self.r8(0x080125FC + led), self.r8(0x0801268F + led)
        return tuple(self.uc.mem_read((FRAME1 if chain == 1 else FRAME2) + off, 3))
    def brightness(self): return sorted({v for c in self.current.values() for v in c}, key=str)

ORIGINAL_IMAGE = B.ORIGINAL.read_bytes()
MATRIX = {key: place for place, key in enumerate(ORIGINAL_IMAGE[0x080121DC - B.BASE:][:112]) if key != 0xFF}      # LED number of the key -> place in the matrix
NUMBER = B.key_numbers()

results = []
def check(name, ok, detail=''):
    results.append(ok); print(f'  [{"OK" if ok else "FAILED"}] {name}{": " + str(detail) if detail != "" else ""}')

def level(b): return (b - 1) * 13 + 5 if b else 0
FULL = level(20)

def test_brightness(name, image, cfg):
    fixed = cfg['brightnessFix']
    print(f'\n== {name}: brightness (level 8 -> current {level(8)})')
    k = Keyboard(image).boot()
    check('after start-up', k.brightness() == [level(8)], k.brightness())
    want = [level(8)] if fixed else [255]
    note = '' if fixed else ' (reproduces the bug of the original)'
    k.suspend(); k.run(500); k.resume(); k.run(50)
    check('PC wakes up USB' + note, k.brightness() == want, k.brightness())
    check('no access to LED drivers and SPI flash during USB sleep', not k.sleep_access, k.sleep_access[:2] or '')
    k = Keyboard(image).boot(); k.suspend(); k.run(20); k.resume(by_key=True); k.run(50)
    check('key press wakes up the PC' + note, k.brightness() == want, k.brightness())
    k = Keyboard(image).boot(); k.w8(0x200000A7, 1); k.run(5); off = k.brightness(); k.w8(0x200000A7, 1); k.run(50)
    check('light off/on with the knob' + note, off == [0] and k.brightness() == want, (off, k.brightness()))
    k = Keyboard(image).boot(); k.w32(STANDBY_MS, 7 * 60000 + 1); k.run(5); off = k.brightness(); k.key = 1; k.run(1); k.key = 0; k.run(20)
    check('standby and wake-up', off == [0] and k.brightness() == [level(8)], (off, k.brightness()))
    if fixed:
        k = Keyboard(image).boot(); before = (k.erased[:], k.written[:]); k.w8(EFFECT, 0x13); k.w32(0x20000088, 0)
        table = bytes(k.uc.mem_read(0x20001015, 0x200)); k.suspend(); k.resume(); k.run(5)
        check('wake-up in direct mode (Windows driver)', k.brightness() == [level(8)] and k.r8(EFFECT) == 0x13
              and bytes(k.uc.mem_read(0x20001015, 0x200)) == table, k.brightness())
        check('no flash access by the patch', before == (k.erased, k.written))
    check('stack reserve', k.min_sp > STACK_LOW, f'{k.min_sp - STACK_LOW} bytes free')

def test_knob(name, image, cfg):
    print(f'\n== {name}: light off and on by holding the knob')
    want, fixed = cfg['knobHoldMs'], cfg['lightSwitchFix']
    note = '' if fixed else ' (reproduces the bug of the original)'
    dark, lit = [0], [level(8)] if cfg['brightnessFix'] else [255]
    k = Keyboard(image, knob=True).boot(); flash = (k.erased[:], k.written[:])
    check('light is on after start-up', k.r8(LIGHT) == 1)
    ms = k.hold_knob(want + 500); check('hold: light off', ms and abs(ms - want) <= 20 and k.brightness() == dark, f'after {ms} ms')
    ms = k.hold_knob(want + 500); check('hold again: light on', ms and abs(ms - want) <= 20 and k.brightness() == lit, f'after {ms} ms')
    def tap(k): k.press_knob(True); k.run(20); k.press_knob(False); k.run(700)
    def by_pc(k): k.suspend(); k.run(300); k.resume(); k.run(30)
    def by_key(k): k.suspend(); k.run(300); k.asleep = False; k.w8(USB + 0x11, 1); tap(k)
    def by_standby(k): k.w32(STANDBY_MS, 7 * 60000 + 1); k.run(5); tap(k)
    for title, wake in (('USB sleep, PC wakes up', by_pc), ('USB sleep, key wakes up', by_key), ("the keyboard's own standby", by_standby)):
        k = Keyboard(image, knob=True).boot(); k.hold_knob(want + 500); off = k.brightness() == dark; wake(k)
        on, state = k.brightness() != dark, k.r8(LIGHT)
        k.hold_knob(want + 500); after = k.brightness() == dark
        check(f'switched off, then {title}: one hold switches off again' + note, off and on and state == int(fixed) and after == fixed, f'light on: {on}, remembered: {state}, dark after one hold: {after}')
    k = Keyboard(image, knob=True).boot(); k.press_knob(True); k.run(want - 100); k.press_knob(False); k.run(900)
    pressed = {'keyboard:BrightnessUp': 9, 'keyboard:BrightnessDown': 7}.get(cfg['knobPress'], 8)        # a shorter hold is a short press
    check('shorter hold does not switch the light', k.r8(LIGHT) == 1 and k.brightness() == [level(pressed)], k.brightness())
    check('no flash access', flash == (k.erased, k.written) and not k.sleep_access and not k.foreign, k.foreign[:3] or '')

def test_knob_press(name, image, cfg):
    print(f'\n== {name}: press and double press of the knob')
    want, double = cfg['knobHoldMs'], cfg['knobDoublePress']
    exact = 0x0800E260 in B.calls_for(cfg)                                            # timer reset by the patch
    def events(image):
        k, seen = Keyboard(image, knob=True).boot(), []; k.uc.hook_add(UC_HOOK_CODE, lambda uc, *_: seen.append((k.loops, *(uc.reg_read(UC_ARM_REG_R0 + i) for i in range(3)))), None, 0x080107DC, 0x080107DC)
        for gaps in ((50, 900), (50, 150, 50, 900), (min(400, want - 100), 900)):        # press, double press, long press
            for i, ms in enumerate(gaps): k.press_knob(i % 2 == 0); k.run(ms)
            seen.append((k.r8(0x2000009D), k.r8(0x2000009F))); k.w8(0x2000009D, 0); k.w8(0x2000009F, 0)
        return seen
    own = cfg['knobPress']; mute = sum(expected_reports(own or 'media:Mute'), [])
    if own and double:                                                                   # the action itself: see test_knob_actions
        a, b = ([e for e in events(i) if len(e) == 2] for i in (ORIGINAL_IMAGE, image))
        check('a double press still switches the profile, a single one does not', a == b and len(a) == 3, b)
    elif own and not (mute and mute[0] != mute[-1]): pass                                 # an action without reports
    elif double:
        a, b = events(ORIGINAL_IMAGE), events(image)
        check('press and double press work as in the original', a == b and len(a) > 3, f'{len(a)} events')
    else:
        k = Keyboard(image, knob=True).boot(); delays = []; before = k.r8(PROFILE), k.erased[:], k.written[:]
        for _ in range(4):                                                                 # four quick presses = four times mute
            k.reports.clear(); k.press_knob(True); k.run(40); early = len(k.reports); k.press_knob(False); ms = 0
            while not k.reports and ms < 1000: k.run(1); ms += 1
            k.run(40); delays.append(ms if k.reports == mute and not early else None)
        check('every press acts at once, also two quick ones', None not in delays and max(delays) <= 20, f'after {delays} ms')
        check('a double press does not switch the profile any more', before == (k.r8(PROFILE), k.erased, k.written) and k.r8(0x2000009D) == 0 == k.r8(0x2000009F))
    k = Keyboard(image, knob=True).boot(); k.press_knob(True); k.run(50); k.press_knob(False); k.run(900); ms = k.hold_knob(want + 500)
    check('hold after a short press' + ('' if exact else ' (original: shorter)'), ms and (abs(ms - want) <= 20) == exact, f'after {ms} ms')

# What the PC must see, written down independently of build_firmware.py: consumer usages of the USB HID standard
MEDIA = dict(PlayPause=0xCD, Stop=0xB7, PreviousTrack=0xB6, NextTrack=0xB5, Mute=0xE2, VolumeUp=0xE9, VolumeDown=0xEA, MediaPlayer=0x183,
             Calculator=0x192, Explorer=0x194, Mail=0x18A, BrowserHome=0x223, BrowserSearch=0x221, BrowserBack=0x224, BrowserForward=0x225,
             BrowserRefresh=0x227, BrowserStop=0x226, BrowserFavorites=0x22A)
def expected_reports(action):
    """Reports while pressed and after the release."""
    kind, _, name = action.partition(':')
    if kind == 'media': return [f'03{MEDIA[name] & 255:02x}{MEDIA[name] >> 8:02x}' + '00' * 5], ['03' + '00' * 7]
    if kind == 'mouse':
        report = bytearray(8); report[0] = 1
        if name.startswith('Wheel'): report[6] = 1 if name == 'WheelUp' else 0xFF
        else: report[1] = 1 << ('Left', 'Right', 'Middle', 'Back', 'Forward').index(name)
        return [report.hex()], ['01' + '00' * 7]
    if kind == 'key':
        *modifiers, key = name.split('+'); usage = B.fn_actions()['key'][key]
        bits = sum(1 << ('Ctrl', 'Shift', 'Alt', 'Win').index(m) for m in modifiers)
        if not modifiers:
            report = bytearray(8)
            if usage >= 0xE0: report[0] = 1 << usage - 0xE0
            else: report[2] = usage
            return [report.hex()], ['00' * 8]
        report = bytearray(16); report[:2] = 0x0A, bits
        if usage >= 0xE0: report[1] |= 1 << usage - 0xE0
        else: report[2 + usage // 8] = 1 << usage % 8
        return [report.hex()], ['0a' + '00' * 15]
    return [], []

def check_action(k, key, action):
    """Presses Fn + key. Returns an error text or None. Brightness keys react only after about 0.1 s, in the original too."""
    kind = action.partition(':')[0]
    press = (lambda down: (k.press_knob(down), k.run(700))) if key == 'Knob' else (lambda down: k.press_key(NUMBER[key], down, 130 if down and kind == 'keyboard' else 20))
    def trigger():
        k.press_key(NUMBER['Fn'], True); k.reports.clear()
        if key == 'Knob': k.press_knob(True); k.run(30); press(False)
        else: press(True); press(False)
        reports = k.reports[:]; k.press_key(NUMBER['Fn'], False); k.run(60); return reports
    return check_effect(k, f'Fn + {key}', action, trigger)

def check_effect(k, title, action, trigger):
    """Does the trigger cause exactly this action, and nothing else?"""
    kind, _, name = action.partition(':')
    if name in ('EffectFaster', 'EffectSlower'): k.w8(SPEED, 10)
    watch = dict(bright=BRIGHT, effect=EFFECT, speed=SPEED, profile=PROFILE, layer=LAYER, light=LIGHT, lock=WIN_LOCK, zones=ZONES)
    colour = lambda: bytes(k.uc.mem_read(0x20001015, 0x143)) + bytes(k.uc.mem_read(0x200018D0, 0x20))
    before, colours = {n: k.r8(a) for n, a in watch.items()}, colour()
    reports = trigger()
    after = {n: k.r8(a) for n, a in watch.items()}; changed = {n: (before[n], after[n]) for n in watch if before[n] != after[n]}
    if reports != sum(expected_reports(action), []): return f'{title} {action}: reports {reports}'
    want = {}
    if kind == 'keyboard':
        step = lambda n, d, low, high: {n: (before[n], low + (before[n] - low + d) % (high - low + 1))}
        want = {'LightOnOff': {'light': (before['light'], 1 - before['light'])}, 'WinLock': {'lock': (before['lock'], 1 - before['lock'])},
                'BrightnessUp': {'bright': (before['bright'], before['bright'] + 1)}, 'BrightnessDown': {'bright': (before['bright'], before['bright'] - 1)},
                'EffectFaster': {'speed': 'less'}, 'EffectSlower': {'speed': 'more'},                  # a stored delay: more = slower
                'EffectNext': {'effect': (before['effect'], before['effect'] + 1)}, 'EffectPrevious': {'effect': (before['effect'], before['effect'] - 1)},
                'ProfileNext': step('profile', 1, 1, 3), 'ProfilePrevious': step('profile', -1, 1, 3), 'LayerNext': step('layer', 1, 1, 3),
                'LayerPrevious': step('layer', -1, 1, 3), 'ZonesNext': step('zones', 1, 0, 6), 'ColorNext': {}}[name]
    if name == 'ColorNext' and colour() == colours: return f'{title} {action}: colour unchanged'
    if 'speed' in want and 'speed' in changed: changed['speed'] = 'less' if changed['speed'][1] < 10 else 'more'      # repeats while held
    if name in ('EffectNext', 'EffectPrevious'): changed.pop('speed', None)                             # every effect has its own speed
    if name.startswith(('Profile', 'Layer')):                                                         # and every profile its own settings
        for n in ('zones', 'speed', 'effect', 'bright', 'lock'): changed.pop(n, None)
    return None if changed == want else f'{title} {action}: changed {changed}, expected {want}'

MOVING = 2          # an effect that has a speed

def test_actions(part, parts=2):
    """Every action that can be put on a Fn key and needs no new code, entered into the tables of the original."""
    print('\n== Fn combinations: every possible action')
    actions, wrong, count = B.fn_actions(), [], 0
    names = ['none'] + [f'{kind}:{n}' for kind in ('media', 'mouse', 'key') for n in actions[kind]] + [f'keyboard:{n}' for n in actions['keyboard'] if n != 'LightOnOff']
    names += ['key:' + '+'.join([*(m for i, m in enumerate(('Ctrl', 'Shift', 'Alt', 'Win')) if bits >> i & 1), key])
              for bits in range(1, 16) for key in (('KeyA', 'F12', 'ArrowUp', 'Delete') if bits % 2 else ('Tab', 'Numpad0', 'Menu', 'MetaLeft' if not bits & 8 else 'Backslash'))]
    def with_actions(pairs):
        image = bytearray(ORIGINAL_IMAGE)
        for key, action in pairs:
            for table, value in zip((B.FN_CODE, B.FN_TYPE), B.fn_entry(action, actions)): image[table - B.BASE + NUMBER[key]] = value
        return Keyboard(image, MOVING, knob=True).boot()
    keys = [k for k in NUMBER if k not in actions['fixedKeys'] and k != 'Knob']
    names = names[part::parts]
    for start in range(0, len(names), len(keys)):
        pairs = list(zip(keys, names[start:])); k = with_actions(pairs)
        for key, action in pairs:
            single = with_actions([(key, action)]) if action.startswith('keyboard:') else k    # effects and profiles influence each other
            error = check_action(single, key, action); count += 1
            if error: wrong.append(error)
    k = with_actions([('Knob', 'keyboard:WinLock')]); error = check_action(k, 'Knob', 'keyboard:WinLock')
    check('the PC and the keyboard get exactly this action, and the release', not wrong and not error, wrong[:4] or error or f'{count + 1} actions')
    if part: return
    k, wrong = Keyboard(ORIGINAL_IMAGE, MOVING, knob=True).boot(), []
    for key, action in actions['defaults'].items():
        error = check_action(k, key, action)
        if error: wrong.append(error)
    check('list of the original Fn combinations is correct', not wrong, wrong[:4] or f'{len(actions["defaults"])} combinations')

def macro_reports(macro):
    """Keyboard, media and mouse reports that the PC must see, with the shortest time since the report before. Not derived from build_firmware.py."""
    usage, modifiers, keys, out, wait = B.fn_actions()['key'], 0, [0] * 6, [], 0
    def change(key, down):
        nonlocal modifiers, wait
        u = usage[key]
        if u >= 0xE0: modifiers = modifiers | 1 << u - 0xE0 if down else modifiers & ~(1 << u - 0xE0)
        elif down: keys[keys.index(0)] = u
        else: keys[keys.index(u)] = 0
        out.append((bytes([modifiers, 0, *keys]).hex(), wait)); wait = 0
    held = []
    for step in macro:
        kind, _, name = step.partition(':')
        if kind == 'wait': wait += int(name)
        elif kind == 'down': change(name, True); held.append(name)
        elif kind == 'up': change(name, False); held.remove(name)
        elif kind == 'key':
            parts = [{'Ctrl': 'ControlLeft', 'Shift': 'ShiftLeft', 'Alt': 'AltLeft', 'Win': 'MetaLeft'}[m] for m in name.split('+')[:-1]] + name.split('+')[-1:]
            for p in parts: change(p, True)
            wait += 20
            for p in reversed(parts): change(p, False)
        else:
            down, up = expected_reports(step); out.append((down[0], wait)); out.append((up[0], 20)); wait = 0
    for name in reversed(held): change(name, False)
    return out

def check_macro(k, macro, trigger):
    k.reports.clear(); k.report_times.clear(); trigger()
    want = macro_reports(macro); limit = k.now + sum(w for _, w in want) + 60 + len(want) * (k.fetch_every + 4)
    while len(k.reports) < len(want) and k.now < limit: k.run(1)
    k.run(40)
    if k.reports != [r for r, _ in want]: return f'reports {k.reports[:12]}, expected {[r for r, _ in want][:12]}'
    gaps = [b - a for a, b in zip(k.report_times, k.report_times[1:])]; slack = 4 + 2 * k.fetch_every
    wrong = [(i, g, w) for i, (g, (_, w)) in enumerate(zip(gaps, want[1:])) if not w <= g <= w + slack]
    return f'times (report, ms, expected) {wrong[:5]}' if wrong else None

def test_knob_actions(name, image, cfg):
    """Turning and pressing the knob, and macros."""
    print(f'\n== {name}: functions of the knob and macros')
    boot = lambda **more: Keyboard(image, MOVING, knob=True, real_time=True, **more).boot()
    def ready(**more): k = boot(**more); k.w32(0x40000010, 3 << 8); k.run(10); k.reports.clear(); return k
    original = dict(knobLeft='media:VolumeDown', knobRight='media:VolumeUp', knobFnLeft='media:VolumeDown', knobFnRight='media:VolumeUp')
    wrong, foreign = [], []
    def turner(k, setting):
        def trigger():
            fn = 'Fn' in setting
            if fn: k.press_key(NUMBER['Fn'], True)
            k.reports.clear(); k.turn_knob('Right' in setting, 6); k.run(60); reports = k.reports[:]
            if fn: k.press_key(NUMBER['Fn'], False)
            k.run(1100); return reports
        return trigger
    for setting, standard in original.items():
        action = cfg[setting] or standard; k = ready()
        if action.startswith('macro:'): error = check_macro(k, cfg['macros'][action[6:]], lambda: k.turn_knob('Right' in setting, 6)) if 'Fn' not in setting else None
        else: error = check_effect(k, setting, action, turner(k, setting)) or check_effect(k, setting, action, turner(k, setting))
        if error: wrong.append(error)
        foreign += k.foreign + k.chip_flash_access
    check('turning left and right, with and without Fn', not wrong, wrong[:3] or ', '.join(cfg[s] or 'original' for s in original))
    wrong = []
    for setting in original:
        action = cfg[setting] or original[setting]; down, up = expected_reports(action)
        if not down: continue
        k = ready(); k.fetch_every = 3
        if 'Fn' in setting: k.press_key(NUMBER['Fn'], True)
        k.reports.clear()
        for _ in range(20): k.turn_knob('Right' in setting, 12)
        k.run(30)
        if k.reports != (down + up) * 20: wrong.append((setting, len(k.reports)))
    check('20 quick notches are 20 actions, none is lost', not wrong, wrong[:3] or '')
    if any(cfg[s] in ('keyboard:BrightnessUp', 'keyboard:BrightnessDown') for s in original):
        setting = next(s for s in original if cfg[s] in ('keyboard:BrightnessUp', 'keyboard:BrightnessDown')); step = 1 if cfg[setting].endswith('Up') else -1
        k = ready(brightness=10); k.erased.clear()
        if 'Fn' in setting: k.press_key(NUMBER['Fn'], True)
        seen = []
        for _ in range(5): k.turn_knob('Right' in setting, 6); k.run(20); seen.append(k.brightness())
        check('every notch changes the brightness at once', seen == [[level(10 + step * (i + 1))] for i in range(5)], seen)
        early = k.erased[:]; k.run(1200)
        check('the level is stored only once, a second after the last notch', not early and len(k.erased) == 2 and k.flash[0x5000 + 7] == 10 + 5 * step, (early, k.erased, k.flash[0x5007]))
        for _ in range(25): k.turn_knob('Right' in setting, 6)
        check('ends at the last level', k.r8(BRIGHT) == (20 if step > 0 else 0) and k.brightness() == [level(20 if step > 0 else 0)], k.r8(BRIGHT))
        k.w8(LIGHT_REQUEST, 1); k.run(5); k.turn_knob('Right' in setting); k.run(1200); check('light that is switched off stays off', k.brightness() == [0]); foreign += k.foreign
    k = ready(); k.suspend(); k.erased.clear(); k.turn_knob(True); k.turn_knob(False); k.run(1300); quiet = not k.sleep_access and not k.erased; k.resume(); k.run(30)
    check('turning while the PC sleeps: no access to LED drivers and flash', quiet, k.sleep_access[:2] or ''); foreign += k.foreign
    if cfg['knobPress']:
        k = ready(); action = cfg['knobPress']
        def press(): k.press_knob(True); k.run(40); k.press_knob(False)
        def pressed(): k.reports.clear(); press(); k.run(700); reports = k.reports[:]; k.run(1100); return reports
        if action.startswith('macro:'): error = check_macro(k, cfg['macros'][action[6:]], lambda: (press(), None if not cfg['knobDoublePress'] else k.run(480)))
        else: error = check_effect(k, 'knobPress', action, pressed)
        check('short press of the knob', not error, error or action)
        ms = k.hold_knob(cfg['knobHoldMs'] + 500); check('holding it still switches the light off', ms and abs(ms - cfg['knobHoldMs']) <= 20 and k.r8(LIGHT) == 0, f'after {ms} ms'); foreign += k.foreign
    test_macros(image, cfg, ready, foreign)
    check('new code writes only to allowed RAM, never to the chip flash', not foreign, foreign[:3] or '')

def test_macros(image, cfg, ready, foreign):
    keys = {a[6:]: key for key, a in cfg['fnKeys'].items() if a.startswith('macro:') and key != 'Knob'}
    if not keys: return
    wrong, count = [], 0
    def start(k, key): k.press_key(NUMBER['Fn'], True); k.press_key(NUMBER[key], True); k.press_key(NUMBER[key], False); k.press_key(NUMBER['Fn'], False)
    for name, key in keys.items():
        for fetch in (1, 8):                                                     # a PC that fetches the reports at once, and a slow one
            k = ready(); k.fetch_every = fetch; error = check_macro(k, cfg['macros'][name], lambda: start(k, key)); count += 1
            if error: wrong.append((name, fetch, error))
            foreign += k.foreign + k.chip_flash_access
    check('macros: right keys, right order, right times, also with a slow PC', not wrong, wrong[:2] or f'{count} runs')
    name = max(keys, key=lambda n: len(macro_reports(cfg['macros'][n]))); key, want = keys[name], macro_reports(cfg['macros'][name]); wrong = []
    for way in ('the same key again', 'USB sleep'):
        for n in range(1, min(len(want), 12)):
            k = ready(); start(k, key); limit = k.now + 20000
            while len(k.reports) < n and k.now < limit: k.run(1)
            if way == 'USB sleep': k.suspend(); k.run(50); k.resume(); k.run(50)
            else: start(k, key)
            k.run(60); idle = all(not any(k.uc.mem_read(a, size)) for a, size in ((0x2000021C, 8), (0x20000015, 7), (0x20000020, 7))); last = len(k.reports); k.run(300)
            if not idle or len(k.reports) != last: wrong.append((way, n, k.reports[-3:]))
    if len(want) > 4 and sum(w for _, w in want) > 200: check('macro stopped halfway (same key again, USB sleep): no key stays pressed', not wrong, wrong[:3] or '')

KNOB_TEST_MACROS = {
    'text': ['key:Shift+KeyH', 'key:KeyA', 'wait:100', 'key:KeyA', 'key:KeyL', 'key:KeyL', 'key:KeyO', 'wait:300', 'key:Enter'],
    'held keys': ['down:ControlLeft', 'down:AltLeft', 'wait:30', 'key:Delete', 'wait:70', 'key:F24', 'wait:1', 'up:AltLeft', 'media:Mute', 'mouse:Left', 'mouse:WheelUp'],   # Ctrl is released at the end
    'six keys': [f'down:Key{c}' for c in 'ASDFGH'] + ['wait:250'] + [f'up:Key{c}' for c in 'DFASHG'],
    'long wait': ['key:Ctrl+Shift+Alt+Win+F13', 'wait:2000', 'key:KeyB'],
}
def knob_selection(number):
    """Firmware builds that together put every action on the knob."""
    actions = B.fn_actions()
    names = ['none'] + [f'{kind}:{n}' for kind in ('keyboard', 'media', 'mouse') for n in actions[kind]] + ['key:F13', 'key:Ctrl+KeyZ', 'key:Ctrl+Shift+Tab', 'key:KeyA', 'key:MetaLeft', 'key:Alt+F4', 'macro:text', 'macro:six keys']
    five = (names[number * 5:] + [None] * 5)[:5]
    if not any(five): return None
    settings = dict(zip(('knobLeft', 'knobRight', 'knobFnLeft', 'knobFnRight', 'knobPress'), five))
    return B.check_config({**B.VARIANTS['lamparray' if number % 2 else 'bugfix'], **settings, 'version': '0A00', 'knobDoublePress': number % 3 == 0, 'macros': KNOB_TEST_MACROS,
                           'fnKeys': dict(zip(('KeyB', 'KeyN', 'KeyM', 'Space'), (f'macro:{m}' for m in KNOB_TEST_MACROS))) if number == 0 else {}})

def test_knob_selection(number):
    cfg = knob_selection(number)
    with tempfile.TemporaryDirectory() as folder:
        B.OUT, B.WORK = Path(folder) / 'out', Path(folder) / 'work'
        with contextlib.redirect_stdout(io.StringIO()): built = B.build_variant('knob', cfg, ORIGINAL_IMAGE)
        image = (B.OUT / 'knob/USB' / built['file']).read_bytes()
    test_knob_actions(f'knob test {number + 1}', image, cfg)

def run_parallel(tests):
    workers = max(1, min(len(tests), (os.cpu_count() or 2) // 2))
    with concurrent.futures.ProcessPoolExecutor(workers, multiprocessing.get_context('fork')) as pool:
        for job in [pool.submit(captured, *t) for t in tests]:
            text, part = job.result(); print(text, end='', flush=True); results.extend(part)

def test_fn_keys(name, image, cfg):
    print(f'\n== {name}: Fn keys')
    wrong, foreign, k = [], [], Keyboard(image, MOVING, knob=True).boot()
    for key, action in cfg['fnKeys'].items():
        if action.startswith('macro:'): continue                                 # see test_macros
        error = check_action(k, key, action) or (check_action(k, key, action) if action == 'keyboard:LightOnOff' else None)     # off and on again
        if error: wrong.append(error)
    if cfg['fnKeys']: check('own Fn combinations', not wrong, wrong[:4] or len(cfg['fnKeys']))
    foreign += k.foreign + k.chip_flash_access
    if 'keyboard:LightOnOff' in cfg['fnKeys'].values():
        key = next(x for x, action in cfg['fnKeys'].items() if action == 'keyboard:LightOnOff'); k = Keyboard(image, knob=True).boot(); flash = (k.erased[:], k.written[:])
        check_action(k, key, 'keyboard:LightOnOff'); off = k.brightness(); check_action(k, key, 'keyboard:LightOnOff')
        check(f'Fn + {key}: light off and on, nothing stored', off == [0] and k.brightness() == [level(8) if cfg['brightnessFix'] else 255] and flash == (k.erased, k.written), (off, k.brightness())); foreign += k.foreign + k.chip_flash_access
    arrows, ram = [NUMBER[x] for x in ('ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight')], lambda k: bytes(k.uc.mem_read(0x20000000, 0x3138))
    if not cfg['profileKeys']:
        k = Keyboard(image, 7, knob=True).boot(); before = ram(k)[0x35:0x37], k.erased[:], k.r8(EFFECT), k.r8(BRIGHT)
        for alt in ('AltLeft', 'AltRight'):
            for key in arrows:
                k.press_key(NUMBER['Fn'], True); k.press_key(NUMBER[alt], True); k.press_key(key, True, 130); k.press_key(key, False); k.press_key(NUMBER[alt], False); k.press_key(NUMBER['Fn'], False); k.run(50)
        check('Fn + Alt + arrow keys do nothing any more', before == (ram(k)[0x35:0x37], k.erased, k.r8(EFFECT), k.r8(BRIGHT)))
        if 'ArrowUp' not in cfg['fnKeys']: k.press_key(NUMBER['Fn'], True); k.press_key(NUMBER['ArrowUp'], True, 130); k.press_key(NUMBER['ArrowUp'], False); k.press_key(NUMBER['Fn'], False); check('Fn + arrow up still changes the brightness', k.r8(BRIGHT) == before[3] + 1)
    foreign += k.foreign + k.chip_flash_access
    check('new code writes only to allowed RAM, never to the chip flash', not foreign, foreign[:3] or '')

def test_other_keys(name, image, cfg, part, parts):
    print(f'\n== {name}: all other keys, part {part + 1} of {parts}')
    a, b, wrong, count = Keyboard(ORIGINAL_IMAGE, 7, knob=True).boot(), Keyboard(image, 7, knob=True).boot(), [], 0
    own = {NUMBER[x] for x in cfg['fnKeys']}; ram = lambda k: bytes(k.uc.mem_read(0x20000000, 0x3138))
    def both(key, down, ms=2): a.press_key(key, down, ms); b.press_key(key, down, ms)
    arrows = [NUMBER[x] for x in ('ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight')]
    plan = [((), x) for x in MATRIX if x != B.KNOB_KEY] + [(('Fn',), x) for x in MATRIX if x not in own and x not in (B.KNOB_KEY, NUMBER['Fn'])]
    if cfg['profileKeys']: plan += [(('Fn', 'AltLeft'), x) for x in arrows if x not in own]
    for held, key in plan[part::parts]:
        for h in held: both(NUMBER[h], True)
        both(key, True); both(key, False)
        for h in held: both(NUMBER[h], False)
        a.run(20); b.run(20); count += 1
        if a.reports != b.reports or ram(a) != ram(b) or (a.erased, a.written) != (b.erased, b.written): wrong.append(('+'.join(held), key)); break
        a.reports.clear(); b.reports.clear()
    check('keys with and without Fn exactly as in the original (reports, RAM, flash)', not wrong, wrong or f'{count} combinations')
    check('new code writes only to allowed RAM, never to the chip flash', not b.foreign and not b.chip_flash_access, b.foreign[:3] or '')

def test_usb_regression(name, image, original, lamparray):
    print(f'\n== {name}: USB answers compared with the original')
    a, b = Keyboard(original).boot(), Keyboard(image).boot()
    requests = [(0x80, 6, 0x200, 0, n) for n in (9, 84, 255)] + [(0x80, 6, 0x300 | i, 0x409, 255) for i in range(4)]
    requests += [(0x81, 6, t << 8, i, n) for i in range(3) for t in (0x21, 0x22) for n in (9, 255, 1024)]
    requests += [(0xA1, 1, t << 8 | r, i, n) for i in range(3) for t in (1, 2, 3) for r in (0, 1, 3, 4, 7) for n in (1, 8, 9, 0x108)]
    requests += [(0xA1, r, 0, i, 1) for r in (2, 3) for i in range(3)] + [(0x80, 0, 0, 0, 2), (0x80, 8, 0, 0, 1)]
    answers = [(q, a.control(*q), b.control(*q)) for q in requests]
    diff = [q for q, x, y in answers if x != y]
    answered = sum(1 for _, x, _ in answers if x)
    hid = [x for q, x, _ in answers if q[0] == 0x81]
    check('test setup: the original really answers', len(hid) == 18 and all(hid) and answered > len(hid), f'{answered} answers with data, {sum(x is None for _, x, _ in answers)} rejected')
    allowed = lambda q: lamparray and (q[1] == 6 and (q[2] == 0x200 and q[4] > 60 or q[3] == 2)
                                       or q[1] == 1 and q[3] == 2 and q[2] in (0x301, 0x303))
    bad = [q for q in diff if not allowed(q)]
    check(f'{len(requests)} read requests', not bad, f'{len(diff)} intended differences' if not bad else bad[:4])
    da, db = (bytearray(x.control(0x80, 6, 0x100, 0, 18)) for x in (a, b))
    check('device descriptor: only the version changed', da[:12] + da[14:] == db[:12] + db[14:], f'{db[13]:02X}{db[12]:02X}')
    same = True
    for cmd in ([7, 1, 1, 1], [7, 2, 7], [7, 7, 1, 1, 7, 0, 1, 0, 8, 0, 2, 7], [7, 8, 0, 0, 0, 0, 0, 0, 0, 1, 0] + [30] * 9,
                [7, 0x10, 1] + [0] * 5 + [9] * 147, [7, 0x10, 2] + [0] * 5 + [8] * 147, [7, 0x10, 3] + [0] * 5 + [7] * 147):
        data = bytes(cmd).ljust(0x108, b'\0')
        ra, rb = a.set_feature(data), b.set_feature(data); a.run(40); b.run(40)
        ma, mb = (bytes(x.uc.mem_read(0x20000000, 0x3000)) for x in (a, b))
        same &= ra == rb is True and ma == mb and (a.erased, a.written) == (b.erased, b.written) and a.pwm == b.pwm
    check('vendor commands: same RAM, flash and LEDs', same)
    check('direct mode 07 10 draws', b.colour(0) == (9, 8, 7), b.colour(0))
    b.set_feature(bytes([7, 0x30]).ljust(0x108, b'\0'))
    check('bootloader command 07 30 arrives', b.r32(0x2000003C) == 0x5AA5A5A5)

def multi(items, flags):
    items = list(items); pad = 8 - len(items)
    return struct.pack('<BBB8H', 4, len(items), flags, *[i for i, _ in items], *[0] * pad) + b''.join(bytes(c) for _, c in items) + bytes(4 * pad)
def rng(first, last, colour, flags=1): return struct.pack('<BBHH4B', 5, flags, first, last, *colour)

def test_lamparray(name, image, cfg):
    print(f'\n== {name}: Windows interface')
    full = cfg['fullBrightnessForWindows']
    during = lambda b: [FULL if full else level(b)]                                    # brightness while Windows controls the lamps
    woken = during(8) if full or cfg['brightnessFix'] else [255]
    text = (B.DRIVER / 'Lamps.g.h').read_text(encoding='utf-8')
    lamps = [tuple(int(v, 0) for v in m) for m in B.re.findall(r'\{\s*(\d+),\s*(\d+),\s*(\d+),\s*(\d+),\s*(0x[0-9A-Fa-f]+)\s*\}', text)]
    box = [int(B.re.search(rf'GMMK3_BOX_{d}_UM (\d+)', text)[1]) for d in ('WIDTH', 'HEIGHT', 'DEPTH')]
    k = Keyboard(image).boot()
    hid = k.control(0x81, 6, 0x2100, 2, 9); size = struct.unpack_from('<H', hid, 7)[0]
    desc = k.control(0x81, 6, 0x2200, 2, size)
    check('descriptor length matches the HID descriptor', len(desc) == size == len(k.control(0x81, 6, 0x2200, 2, 4096)), size)
    check('report sizes from the descriptor', report_sizes(desc) == {7: 264, 1: 23, 2: 3, 3: 29, 4: 51, 5: 10, 6: 2}, report_sizes(desc))
    r = k.get_feature(1, 23)
    check('report 1: count, dimensions, keyboard', struct.unpack('<BH5I', r) == (1, 124, *box, 1, 25000))
    check('report 1 with a larger buffer', k.get_feature(1, 51) == r)
    ok = k.set_feature(struct.pack('<BH', 2, 0)) is True
    for i, (led, x, y, purpose, binding) in enumerate(lamps):
        ok &= struct.unpack('<BH5I6B', k.get_feature(3, 29)) == (3, i, x, y, 0, 25000, purpose, 255, 255, 255, 1, 1, binding)
    check('report 2/3: all 124 lamps in a row', ok)
    k.set_feature(struct.pack('<BH', 2, 77)); check('report 2: one particular lamp', struct.unpack_from('<H', k.get_feature(3, 29), 1)[0] == 77)

    k.run(300)                                                                   # let the profile effect draw first
    own = [k.colour(l[0]) for l in lamps]; effect = k.r8(EFFECT); flash = (k.erased[:], k.written[:])
    k.set_feature(rng(0, 123, (1, 2, 3, 1))); k.run(100)
    check('autonomous mode keeps the own effect', [k.colour(l[0]) for l in lamps] == own)
    k.set_feature(bytes([6, 0])); k.set_feature(rng(0, 123, (255, 0, 0, 1))); k.run(100)
    check('everything red', {k.colour(l[0]) for l in lamps} == {(255, 0, 0)})
    colours = [((i * 7) & 255, (i * 13) & 255, (255 - i) & 255, 1) for i in range(124)]
    for s in range(0, 124, 8):
        k.set_feature(multi([(i, colours[i]) for i in range(s, min(s + 8, 124))], int(s + 8 >= 124)))
        if s == 0: k.run(60); check('incomplete frame is not shown', k.colour(lamps[0][0]) == (255, 0, 0))
    k.run(100)
    check('124 different colours at the right LED', all(k.colour(l[0]) == c[:3] for l, c in zip(lamps, colours)))
    lit = sum(1 for c in k.pwm.values() for v in c if v)
    check('colours arrive at the LED drivers', k.pwm[1] == list(k.uc.mem_read(FRAME1, 216)) and k.pwm[2] == list(k.uc.mem_read(FRAME2, 216)), f'{lit} channels on')
    worst = 0
    for effect_under_test, speed in ((7, 1), (2, 20), (0, 1)):
        k.w8(EFFECT, effect_under_test); k.w8(0x200000E6, speed); k.run(30)
        for n in range(20):
            k.set_feature(rng(0, 123, (n + 1, 100 + n, 200 - n, 1))); ms = 0
            while k.colour(0) != (n + 1, 100 + n, 200 - n) or k.pwm[1] != list(k.uc.mem_read(FRAME1, 216)) or k.pwm[2] != list(k.uc.mem_read(FRAME2, 216)):
                k.run(1); ms += 1
                if ms > 300: break
            worst = max(worst, ms)
    k.w8(EFFECT, effect); k.w8(0x200000E6, 1)
    check('60 frames with three effects: delay to the LED driver', worst <= 10, f'at most {worst} ms')
    k.set_feature(rng(0, 123, (9, 9, 9, 0))); k.run(60); check('intensity 0 = off', {k.colour(l[0]) for l in lamps} == {(0, 0, 0)})
    bad = [rng(0, 124, (1, 1, 1, 1)), rng(5, 4, (1, 1, 1, 1)), multi([(124, (1, 1, 1, 1))], 1), bytes([4, 9]) + bytes(49)]
    check('invalid reports are rejected', all(k.set_feature(x) is None for x in bad) and k.set_feature(bytes([5, 1, 0])) is None)
    k.set_feature(rng(0, 123, (0, 200, 0, 1))); k.run(3000)
    check('static colour stays without further reports', {k.colour(l[0]) for l in lamps} == {(0, 200, 0)})
    check('effect unchanged, no flash access', k.r8(EFFECT) == effect and flash == (k.erased, k.written))

    k.suspend(); k.run(3000); black = set(k.pwm[1] + k.pwm[2])
    check('USB sleep with Windows colours: LEDs off, no hardware access', black == {0} and not k.sleep_access, k.sleep_access[:3] or '')
    k.resume(); k.run(10)
    check('after USB sleep: Windows colours and brightness', k.colour(0) == (0, 200, 0) and k.brightness() == woken and k.pwm[1] == list(k.uc.mem_read(FRAME1, 216)))
    k.w32(STANDBY_MS, 7 * 60000 + 1); k.run(5); k.key = 1; k.run(1); k.key = 0; k.run(100)
    check('after standby: Windows colours and brightness', k.brightness() == during(8) and k.pwm[1] == list(k.uc.mem_read(FRAME1, 216)) and k.colour(0) == (0, 200, 0))
    k.w8(0x200000B0, 1); k.uc.mem_write(0x20001484, bytes([0, 0xFF, 5, 5, 5])); k.run(200)
    check('per-key colours of the profile hide nothing', k.colour(0) == (0, 200, 0)); k.w8(0x200000B0, 0)
    k.w8(0x20000200, 4); k.run(100); side = [l[0] for l in lamps if l[3] != 1]
    check('zones that are switched off stay dark', {k.colour(s) for s in side} == {(0, 0, 0)} and k.colour(0) == (0, 200, 0)); k.w8(0x20000200, 0)
    k.set_feature(bytes([6, 1])); k.run(100)
    check('return to the own effect', [k.colour(l[0]) for l in lamps] == own and k.r8(EFFECT) == effect)
    k.set_feature(bytes([6, 0])); k.run(60); taken = k.colour(0) == (0, 200, 0); k.control(0x81, 6, 0x2200, 2, size); k.run(100)
    check('new enumeration gives control back to the keyboard', taken and [k.colour(l[0]) for l in lamps] == own)
    k.set_feature(bytes([6, 0])); k.w8(0x200000E7, 0); k.w8(BRIGHT, 12); k.w8(0x200000FF, 1); k.run(60)
    saved = k.written[len(flash[1]):]
    check('brightness key during Dynamic Lighting' + (': Windows keeps full power' if full else ''), k.brightness() == during(12) and k.r8(EFFECT) == effect and k.colour(0) == (0, 200, 0))
    entry = 0x5000 + 2                                                             # profile 1, layer 1: effect number, +5 = brightness
    check('the new level is stored in the profile', k.flash[entry] == effect and k.flash[entry + 5] == 12, k.flash[entry + 5])
    k.set_feature(bytes([6, 1])); k.run(20)
    check('and applies after control is given back', k.brightness() == [level(12)], k.brightness())
    check('only the usual sectors are written', {a >> 12 for a in saved} == {effect + 0x32, 5}, sorted({a >> 12 for a in saved}))
    check('new code writes only to allowed RAM, never to the chip flash', not k.foreign and not k.chip_flash_access, k.foreign[:3] or '')
    check('stack reserve', k.min_sp > STACK_LOW, f'{k.min_sp - STACK_LOW} bytes free')

def test_full_power(name, image):
    """Windows gets the whole range, whatever level the keyboard is set to; the keyboard's own level is not lost."""
    print(f'\n== {name}: full power for Windows')
    lamps = [int(m[0]) for m in B.re.findall(r'\{\s*(\d+),\s*(\d+),\s*(\d+),\s*(\d+),\s*(0x[0-9A-Fa-f]+)\s*\}', (B.DRIVER / 'Lamps.g.h').read_text(encoding='utf-8'))]
    failed, order = [], []
    for b in range(21):
        k = Keyboard(image, brightness=b).boot(); k.run(200); flash = (k.erased[:], k.written[:]); start = k.brightness()
        table = bytes(k.uc.mem_read(0x20001015, 0x143)); k.current_log.clear()
        k.set_feature(rng(0, 123, (255, 255, 255, 1))); k.set_feature(bytes([6, 0])); k.run(20)
        during = k.brightness(), {k.colour(l) for l in lamps}; up = k.current_log[:]; white = k.pwm[1] + k.pwm[2]; k.current_log.clear()
        k.set_feature(bytes([6, 1])); k.run(20); down = k.current_log[:]
        if not (start == [level(b)] and during == ([FULL], {(255, 255, 255)}) and k.brightness() == [level(b)] and k.r8(BRIGHT) == b
                and flash == (k.erased, k.written) and bytes(k.uc.mem_read(0x20001015, 0x143)) == table): failed.append((b, start, during[0], k.brightness()))
        # full power only once the Windows colours are in the LED drivers, own level before the own effect is shown
        if not (len(up) == 1 and up[0] == ([FULL], white) and down and all(v == [level(b)] and shown == white for v, shown in down)): order.append((b, len(up), len(down)))
    check('level 0 to 20: Windows gets 100 %, then the own level applies again, no flash access', not failed, failed[:3] or '')
    check('no flash of light when taking over and giving back', not order, order[:3] or '')
    k = Keyboard(image, brightness=0).boot(); k.set_feature(rng(0, 123, (9, 8, 7, 1))); k.set_feature(bytes([6, 0])); k.run(20)
    k.w8(0x200000F7, 1); k.run(50); check('profile or effect change meanwhile', k.brightness() == [FULL] and k.colour(0) == (9, 8, 7))
    k.w8(0x200000A7, 1); k.run(20); off = k.brightness(); k.w8(0x200000A7, 1); k.run(20)
    check('light off with Fn stays off, then full power again', off == [0] and k.brightness() == [FULL], (off, k.brightness()))
    k.suspend(); k.run(50); k.set_feature(bytes([6, 1])); k.run(50); asleep = k.brightness(); k.resume(); k.run(30)
    check('giving back during USB sleep: only after wake-up, own level', asleep == [0] and k.brightness() == [level(0)] and not k.sleep_access, k.sleep_access[:2] or '')
    k = Keyboard(image, brightness=8).boot(); k.set_feature(bytes([6, 0])); k.run(20)
    for part in (1, 2, 3): k.set_feature(bytes([7, 0x10, part] + [0] * 5 + [9] * 147).ljust(0x108, b'\0')); k.run(20)
    check('direct mode of Glorious CORE keeps the own level', k.r8(EFFECT) == 0x13 and k.brightness() == [level(8)], k.brightness())
    check('new code writes only to allowed RAM', not k.foreign and not k.chip_flash_access, k.foreign[:3] or '')

def test_effects(image, original, effects=range(0x13)):
    print(f'\n== lamparray: return to the effects {list(effects)}')
    failed, reference, randomised = [], 0, []
    for e in effects:
        a, k = Keyboard(original, e).boot(), Keyboard(image, e).boot()
        k.set_feature(bytes([6, 0])); k.set_feature(rng(0, 123, (11, 22, 33, 1))); k.run(300); shown = k.colour(0) == (11, 22, 33)
        k.set_feature(bytes([6, 1])); k.run(5)
        def lit(x, ms):
            seen = set()
            for _ in range(ms // 50): x.run(50); seen |= {i for i in range(147) if x.r8(0x0801268F + i) != 0xFF and any(x.colour(i))}
            return seen
        la, lk = lit(a, 6000), lit(k, 6000); reference += len(la) > 0
        same = la == lk
        if not same:                                                             # random effect? then the original differs from itself, too
            b = Keyboard(original, e).boot(); b.run(305); lb = lit(b, 6000)
            same = la != lb and abs(len(la) - len(lk)) <= 5 and len(la & lk) >= 0.8 * len(la); randomised.append(e)
        if not shown or not same or a.r8(EFFECT) != k.r8(EFFECT) or a.r8(0x200000E6) != k.r8(0x200000E6) or bytes(a.uc.mem_read(0x20001015, 0x143)) != bytes(k.uc.mem_read(0x20001015, 0x143)):
            failed.append((e, len(la), len(lk)))
    check('same LEDs and effect data as the original', not failed, failed or f'{reference} of {len(effects)} light up without a key press' + (f', random in the original too: {randomised}' if randomised else ''))

def test_compare(proven, image, effects=range(0x13)):
    """0003 works on a real keyboard. Without Windows traffic 0004 must do exactly the same: same RAM, LEDs and flash writes."""
    print(f'\n== lamparray: identical to 0003 without Windows traffic, effects {list(effects)}')
    different, steps = [], 0
    vendor = ([7, 1, 1, 1], [7, 1, 2, 1], [7, 1, 3, 2], [7, 2, 7], [7, 7, 1, 1, 7, 0, 1, 0, 8, 0, 2, 7],
              [7, 0x10, 1] + [0] * 5 + [9] * 147, [7, 0x10, 2] + [0] * 5 + [8] * 147, [7, 0x10, 3] + [0] * 5 + [7] * 147)
    for e in effects:
        a, b, r = Keyboard(proven, e).boot(), Keyboard(image, e).boot(), random.Random(e)
        for n in range(60):
            event, value, wait = r.randrange(9), r.randrange(1, 21), r.randrange(1, 120)
            command = bytes(r.choice(vendor)).ljust(0x108, b'\0')
            for k in (a, b):
                if event == 0: k.suspend(); k.run(wait * 5); k.resume(by_key=value > 10)
                elif event == 1: k.w32(STANDBY_MS, 7 * 60000 + 1); k.run(3); k.key = 1; k.run(1); k.key = 0
                elif event == 2: k.w8(BRIGHT, value); k.w8(0x200000FF, 1)                    # brightness key
                elif event == 3: k.w8(0x200000F7, 1)                                         # effect reload
                elif event == 4: k.w8(0x200000A7, 1)                                         # light on / off
                elif event == 5: k.w8(0x200000A5, 1)                                         # colour key
                elif event == 6: k.set_feature(command)
                elif event == 7: k.w8(0x20000200, value % 7)                                 # zones off
                k.run(wait)
            steps += 1
            same = {'RAM': bytes(a.uc.mem_read(0x20000000, 0x3138)) == bytes(b.uc.mem_read(0x20000000, 0x3138)), 'LEDs': a.pwm == b.pwm,
                    'brightness': a.current == b.current, 'SPI flash': a.flash == b.flash and (a.erased, a.written) == (b.erased, b.written)}
            if not all(same.values()): different.append((e, n, event, [x for x, ok in same.items() if not ok])); break
    check('RAM, LEDs, brightness and SPI flash equal after every step', not different, different[:3] or f'{steps} steps')

def test_stress(image, seed, rounds=60):
    """Random Windows traffic at random points of the main loop, mixed with sleep, standby, Fn keys and vendor commands."""
    r = random.Random(seed); k = Keyboard(image).boot()
    lamps = [int(m[0]) for m in B.re.findall(r'\{\s*(\d+),\s*(\d+),\s*(\d+),\s*(\d+),\s*(0x[0-9A-Fa-f]+)\s*\}', (B.DRIVER / 'Lamps.g.h').read_text(encoding='utf-8'))]
    pending, frame, host, transfers, wrong, writes = [(0, 0, 0, 0)] * 124, [(0, 0, 0, 0)] * 124, False, 0, [], len(k.written)
    def action():
        nonlocal host, transfers, frame
        transfers += 1; what = r.randrange(12)
        if what < 5:
            items = [(r.randrange(124), tuple(r.randrange(256) for _ in range(3)) + (r.randrange(4) and 1,)) for _ in range(r.randrange(1, 9))]
            flags = r.randrange(2); ok = k.set_feature(multi(items, flags))
            for i, c in items: pending[i] = c
        elif what < 8:
            a, b = sorted(r.randrange(124) for _ in range(2)); c = tuple(r.randrange(256) for _ in range(3)) + (1,); flags = 1
            ok = k.set_feature(rng(a, b, c)); pending[a:b + 1] = [c] * (b + 1 - a)
        elif what == 8: host = bool(r.randrange(4)); flags = 0; ok = k.set_feature(bytes([6, not host]))
        elif what == 9: flags = 0; ok = len(k.get_feature(1, 23)) == 23
        elif what == 10: n = r.randrange(124); flags = 0; ok = k.set_feature(struct.pack('<BH', 2, n)) and struct.unpack_from('<H', k.get_feature(3, 29), 1)[0] == n
        else: flags = 0; ok = len(k.control(0x80, 6, 0x200, 0, 84)) == 84
        if flags: frame = pending[:]
        if not ok: wrong.append(('transfer', what))
    for n in range(rounds):
        k.run_interrupted(r.randrange(5, 40), r, action)
        event = r.randrange(6)
        if event == 0: k.suspend(); k.run(r.randrange(1, 1500)); k.resume(by_key=bool(r.randrange(2)))
        elif event == 1: k.w32(STANDBY_MS, 7 * 60000 + 1); k.run(3); k.key = 1; k.run(1); k.key = 0
        elif event == 2: k.w8(BRIGHT, r.randrange(21)); k.w8(0x200000FF, 1)                    # brightness key
        elif event == 3: k.w8(0x200000F7, 1)                                                      # profile / effect reload
        k.run(15)
        if host:
            want = [c[:3] if c[3] else (0, 0, 0) for c in frame]
            if [k.colour(l) for l in lamps] != want: wrong.append((n, 'colours'))
        if k.pwm[1] != list(k.uc.mem_read(FRAME1, 216)) or k.pwm[2] != list(k.uc.mem_read(FRAME2, 216)): wrong.append((n, 'LED driver'))
        if k.brightness() != [FULL if host else level(k.r8(BRIGHT))]: wrong.append((n, 'brightness', k.brightness(), k.r8(BRIGHT)))
    return transfers, wrong, k

def run_stress(image, seeds):
    print('\n== lamparray: stress test with interrupts at random places')
    total, wrong, sleep, chip, foreign, low = 0, [], [], [], [], STACK_TOP
    for s in seeds:
        t, w, k = test_stress(image, s); total += t; wrong += [(s, x) for x in w]
        sleep += k.sleep_access; chip += k.chip_flash_access; foreign += k.foreign; low = min(low, k.min_sp)
    check('colours, LED drivers and brightness always correct', not wrong, wrong[:4] or f'{total} USB transfers, {len(seeds) * 60} rounds')
    check('no hardware access during sleep', not sleep, sleep[:3] or '')
    check('new code writes only to allowed RAM', not foreign, foreign[:3] or '')
    check('flash controller of the chip never accessed', not chip, chip[:3] or '')
    check('stack reserve', low > STACK_LOW, f'{low - STACK_LOW} bytes free')

def test_bootloader(name, image, original, changes):
    """Feeds the image to the REAL Glorious bootloader (from a dump of the own keyboard) in the same blocks as FWUpdate.exe."""
    print(f'\n== {name}: acceptance by the Glorious bootloader')
    diff = {i for i in range(len(original)) if image[i] != original[i]}
    listed = {int(c['address'], 16) - B.BASE + i for c in changes for i in range(len(c['new']) // 2)}
    check('only the listed places of the original area are changed', diff <= listed, f'{len(diff)} bytes')
    path = B.PACKAGE / 'bootloader.bin'
    if not path.is_file(): print('  [SKIPPED] vendor/bootloader.bin is missing (see vendor/README.md)'); return
    loader = path.read_bytes()
    def flash_with(data, checksum):
        uc = Uc(UC_ARCH_ARM, UC_MODE_THUMB | UC_MODE_MCLASS)
        uc.mem_map(0x08000000, 0x40000); uc.mem_write(0x08000000, loader); uc.mem_write(B.BASE, original)
        uc.mem_map(0x20000000, 0x9000); uc.mem_map(0x40000000, 0x100000)
        pages, latch = [], 0x40017900
        def ret(): uc.reg_write(UC_ARM_REG_PC, uc.reg_read(UC_ARM_REG_LR) | 1)
        def erase(*_): a = uc.reg_read(UC_ARM_REG_R0); pages.append(a); uc.mem_write(a, bytes(256)); ret()
        def program(*_): uc.mem_write(uc.reg_read(UC_ARM_REG_R0), bytes(uc.mem_read(latch, 256))); ret()
        uc.hook_add(UC_HOOK_CODE, erase, None, 0x08000818, 0x08000818)
        uc.hook_add(UC_HOOK_CODE, lambda *_: ret(), None, 0x080007FC, 0x080007FC)
        uc.hook_add(UC_HOOK_CODE, program, None, 0x08000848, 0x08000848)
        uc.hook_add(UC_HOOK_CODE, lambda *_: uc.emu_stop(), None, RETURN, RETURN)
        last = len(data) // 2048; padded = data.ljust((last + 1) * 2048, b'\0'); marker = []
        for n in range(last + 1):
            tail = struct.pack('>H', checksum) if n == last else b'\0\0'
            uc.mem_write(0x200001AE, bytes([7, 0x32, n, last]) + tail + b'\0\0' + padded[n * 2048:(n + 1) * 2048])
            uc.mem_write(0x20001800, struct.pack('<BBBBBBH', 0x21, 9, 7, 3, 2, 0, 0x808))
            uc.reg_write(UC_ARM_REG_R0, 1); uc.reg_write(UC_ARM_REG_SP, 0x20001D78); uc.reg_write(UC_ARM_REG_LR, RETURN | 1)
            uc.emu_start(0x0800250C | 1, 0xFFFFFFFF, count=2_000_000)
            marker.append(bytes(uc.mem_read(0x08006800, 4)))
        ok = bytes(uc.mem_read(B.BASE, len(padded))) == padded and bytes(uc.mem_read(0x08000000, len(loader))) == loader
        return ok, marker, min(pages), last + 1
    total = sum(image) & 0xFFFF
    ok, marker, lowest, blocks = flash_with(image, total)
    check('image written completely, bootloader unchanged', ok, f'{blocks} blocks, lowest page 0x{lowest:08X}')
    check('marked as unfinished while writing', set(marker[:-1]) == {bytes.fromhex('12345678')})
    check('checksum accepted, app is released', marker[-1] == bytes(4), f'0x{total:04X}')
    check('cross-check: a wrong checksum blocks the app', flash_with(image, total ^ 1)[1][-1] != bytes(4))

def report_sizes(desc):
    """Minimal HID parser: bytes per feature report including the ID."""
    i, bits, size, count, rid, depth = 0, {}, 0, 0, 0, 0
    while i < len(desc):
        p = desc[i]; n = (0, 1, 2, 4)[p & 3]; v = int.from_bytes(desc[i + 1:i + 1 + n], 'little'); i += 1 + n
        if p & 0xFC == 0x74: size = v
        elif p & 0xFC == 0x94: count = v
        elif p & 0xFC == 0x84: rid = v
        elif p & 0xFC == 0xB0: bits[rid] = bits.get(rid, 0) + size * count
        elif p & 0xFC == 0xA0: depth += 1
        elif p & 0xFC == 0xC0: depth -= 1
    assert depth == 0 and i == len(desc)
    return {r: b // 8 + 1 for r, b in bits.items()}

def captured(test, arguments):
    results.clear()
    with contextlib.redirect_stdout(io.StringIO()) as text: test(*arguments)
    return text.getvalue(), results[:]

def test_variant(name, image, cfg, changes):
    """Everything that depends on the chosen patches. Used for 0003, 0004 and your own selection. The parts run at the same time."""
    tests = [(test_bootloader, (name, image, ORIGINAL_IMAGE, changes)), (test_brightness, (name, image, cfg)), (test_knob, (name, image, cfg)), (test_knob_press, (name, image, cfg)),
             (test_fn_keys, (name, image, cfg)), (test_usb_regression, (name, image, ORIGINAL_IMAGE, cfg['dynamicLighting']))]
    tests += [(test_other_keys, (name, image, cfg, part, 6)) for part in range(6)]
    if cfg['dynamicLighting']: tests.append((test_lamparray, (name, image, cfg)))
    if cfg['fullBrightnessForWindows']: tests.append((test_full_power, (name, image)))
    if B.own_actions(cfg): tests.append((test_knob_actions, (name, image, cfg)))
    run_parallel(tests)

def main():
    manifest = json.loads((B.OUT / 'manifest.json').read_text())
    images = {n: (B.OUT / n / 'USB' / m['file']).read_bytes() for n, m in manifest.items()}
    config = {n: {**m['config'], 'version': m['version']} for n, m in manifest.items()}
    for n, cfg in B.VARIANTS.items():
        if config[n] != B.check_config(cfg): raise SystemExit(f'{n} was built from other settings - run build_firmware.py first.')
    only = sys.argv[1] if len(sys.argv) > 1 else None
    if only == 'custom' and only not in images: raise SystemExit('There is no custom build yet: build_firmware.py --config custom-firmware.json')
    if only in (None, 'original'): test_brightness('Original 0002', ORIGINAL_IMAGE, B.DEFAULTS); test_knob('Original 0002', ORIGINAL_IMAGE, B.DEFAULTS); test_knob_press('Original 0002', ORIGINAL_IMAGE, B.DEFAULTS)
    for part in range(2):
        if only in (None, f'actions{part}'): test_actions(part)
    if only in (None, 'knob'): run_parallel([(test_knob_selection, (n,)) for n in range(20) if knob_selection(n)])
    for n, image in images.items():
        if only in (None, n): test_variant(n, image, config[n], manifest[n]['changes'])
    if only is None: test_effects(images['lamparray'], ORIGINAL_IMAGE)
    elif only.startswith('effects'): test_effects(images['lamparray'], ORIGINAL_IMAGE, range(int(only[7:]), 0x13, 7))      # effects0 .. effects6
    if only is None: test_compare(images['bugfix'], images['lamparray'])
    elif only.startswith('compare'): test_compare(images['bugfix'], images['lamparray'], range(int(only[7:]), 0x13, 7))      # compare0 .. compare6
    if only is None or only.startswith('stress'):
        first = int(only[6:] or 1) if only else 1; run_stress(images['lamparray'], range(first * 100, first * 100 + 12))
    print(f'\n{sum(results)} of {len(results)} checks passed.')
    return 0 if all(results) else 1

if __name__ == '__main__': sys.exit(main())
