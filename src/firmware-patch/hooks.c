// Additions to the Glorious GMMK 3 100% ISO wired firmware v0002 (WB32FQ95, Cortex-M3).
// This code is linked behind the original image; build_firmware.py redirects single BL instructions of the original to it.
//
// build_firmware.py switches every part on or off with these macros (1 or 0), see docs/custom-firmware.md:
//   FIX_BRIGHTNESS      own brightness after USB sleep and after switching the light on
//   FIX_LIGHT_SWITCH    the keyboard remembers correctly that the light is on again
//   KNOB_DOUBLE_PRESS   1 = a double press of the knob switches the profile (original), 0 = every press counts at once
//   PROFILE_KEYS        1 = Fn + Alt + arrow keys switch profile and layer (original), 0 = they do nothing
//   FN_FUNCTION         needed for PROFILE_KEYS = 0 and for the light switch and macros as action
//   ACTIONS             own functions for turning and pressing the knob, and macros
//   LAMPARRAY           native HID LampArray (Windows Dynamic Lighting)
//   FULL_POWER          Windows gets the whole brightness range, only with LAMPARRAY
//
// Rules: no flash writes, no blocking, no use of original RAM except the variables listed below.
#include <stdint.h>

typedef uint8_t  u8;
typedef uint16_t u16;
typedef uint32_t u32;

// ---- original firmware v0002: functions (Thumb) and variables -------------------------------------------------------
#define FW(addr, ret, ...) ((ret (*)(__VA_ARGS__))((addr) | 1))
#define fw_led_wake          FW(0x08007724, void, void)   // re-initialises the LED drivers, sets ALL currents to 0xFF
#define fw_apply_brightness  FW(0x080099EC, void, void)   // writes the configured brightness to the LED drivers
#define fw_knob              FW(0x080113B0, void, int, int) // press, double press and hold of the knob (matrix row, column)

#define EFFECT          (*(volatile u8 *)0x200000EC)      // 0..0x12 profile effects, 0x13 vendor direct mode, 0x14 self test
#define EFFECT_TABLE    ((volatile u8 *)0x20001015)       // 19 entries of 0x11 bytes, +0x10 = brightness
#define EFFECT_COUNT    0x13
#define LIGHT_ON        (*(volatile u8 *)0x200000F4)      // light switch: 1 on, 0 switched off by holding the knob
#define LIGHT_REQUEST   (*(volatile u8 *)0x200000A7)      // 1 = the main loop switches the light on or off
#define fw_function          FW(0x08008780, void, int, int, int)    // keyboard functions of the Fn keys: code, type, released
#define MODIFIERS       (*(volatile u8 *)0x200000AC)      // held together with Fn: 1 Ctrl, 2 Alt
#define KNOB_STATE      (*(volatile u8 *)0x20000000)      // 0 = idle, 2 = released, waits for a second press
#define KNOB_TIMER      (*(volatile u16 *)0x20000002)     // ms, counted by the timer interrupt while KNOB_STATE is not 0

#if ACTIONS
#define BRIGHTNESS      (*(volatile u8 *)0x200000E4)      // 0..20
#endif

#if LAMPARRAY
#define FRAME_SIZE      216                               // LED driver channels per chip
static u8 g_painting;           // main loop only: the lamps show Windows colours
#endif

#if FULL_POWER
// ---- full power while Windows controls the lamps --------------------------------------------------------------------
// The keyboard's brightness level (0-20) sets the current of the LED drivers, Windows only sets the colour values below
// that limit: at level 8 the Windows slider would end at 40 %, at level 0 nothing would light up at all. So the current is
// that of level 20 while Windows controls the lamps. The keyboard's own level is kept and applied again afterwards.
#define fw_fill_leds    FW(0x08007888, void, int, int, int, int, int)   // chips, register page, start, count, value
#define fw_send_frame   FW(0x080099B8, void, void)        // sends the colours to the LED drivers
#ifndef BRIGHTNESS
#define BRIGHTNESS      (*(volatile u8 *)0x200000E4)      // 0..20
#endif
#define FULL_CURRENT    252                               // what fw_apply_brightness() writes at level 20
static void full_power(void)
{
    fw_fill_leds(3, 2, 0, FRAME_SIZE, FULL_CURRENT);
}

// Replaces fw_apply_brightness() in the main loop (brightness keys, profile change) and after the keyboard's own standby.
void gd_apply_brightness(void)
{
    if (!g_painting) {
        fw_apply_brightness();
        return;
    }
    full_power();
    u8 effect = EFFECT;         // the original notes the level here before it saves the profile
    if (effect < EFFECT_COUNT) EFFECT_TABLE[effect * 0x11 + 0x10] = BRIGHTNESS;
}
#endif

// ---- 1. brightness fix ----------------------------------------------------------------------------------------------
// The original restores the brightness only after its own standby, not after USB resume and not after switching the
// light back on. Called instead of fw_led_wake() at exactly these places.
// fw_apply_brightness() also stores the value in EFFECT_TABLE[EFFECT]; with the vendor direct mode (0x13) that is one
// entry behind the end of the table, so use entry 0 for the call and put its byte back.
#if FIX_BRIGHTNESS || FULL_POWER || ACTIONS
static void apply_own_brightness(void)
{
    u8 effect = EFFECT;
    if (effect < EFFECT_COUNT) {
        fw_apply_brightness();
    } else {
        u8 saved = EFFECT_TABLE[0x10];
        EFFECT = 0;
        fw_apply_brightness();
        EFFECT_TABLE[0x10] = saved;
        EFFECT = effect;
    }
}
#endif

// ---- 2. light switch (hold the knob) ----------------------------------------------------------------------------------
// The original switches the LEDs on after USB sleep and after its own standby, but still remembers "switched off". The
// next hold then only "switches on" what is already on: a short flicker. So note that the light is on.
void gd_led_wake(void)
{
    fw_led_wake();
#if FIX_LIGHT_SWITCH
    LIGHT_ON = 1;
#endif
#if FULL_POWER
    if (g_painting) {
        full_power();
        return;
    }
#endif
#if FIX_BRIGHTNESS
    apply_own_brightness();
#endif
}

#if FIX_LIGHT_SWITCH
// End of the keyboard's own standby. The original applies the brightness itself right after this call.
void gd_standby_wake(void)
{
    fw_led_wake();
    LIGHT_ON = 1;
}
#endif

// The original does not reset the timer after a short press, so the next hold would be up to 0.5 s too short.
void gd_knob(int row, int column)
{
#if !KNOB_DOUBLE_PRESS
    if (KNOB_STATE == 2) KNOB_TIMER = 500;      // do not wait for a second press
#endif
    fw_knob(row, column);
    if (KNOB_STATE == 0) KNOB_TIMER = 0;
}

// ---- 3. Fn keys -------------------------------------------------------------------------------------------------------
// New Fn combinations are only entries in the Fn tables of the original, see build_firmware.py. Code is needed for two things:
// the original has no Fn function for the light switch, and no way to switch off Fn + Alt + arrow keys.
#if FN_FUNCTION
#define LIGHT_ON_OFF    0x40                // new function code, see fn-actions.json
#define FIRST_MACRO     0x80                // function codes from here on start a macro
#if ACTIONS
static void start_macro(int macro, int mayStop);
#endif
void gd_function(int code, int type, int released)
{
#if ACTIONS
    if (code >= FIRST_MACRO) {
        if (!released) start_macro(code - FIRST_MACRO, 1);
        return;
    }
#endif
    if (code == LIGHT_ON_OFF) {
        if (!released) LIGHT_REQUEST = 1;
        return;
    }
#if !PROFILE_KEYS
    if (MODIFIERS == 2 && !released && (code == 1 || code == 2 || code == 8 || code == 9)) return;
#endif
    fw_function(code, type, released);
}
#endif

#if ACTIONS
// ---- 4. knob and macros ------------------------------------------------------------------------------------------------
// The original sends its macros to Glorious CORE, which then types on the PC. These macros run in the keyboard itself.
#define fw_reports      FW(0x08010A58, void, void)            // sends changed key, media and mouse reports to the PC
#define fw_timer_ack    FW(0x0800EB08, void, void *, int)     // in the interrupt that comes every millisecond
#define fw_turn         FW(0x08008130, int, void)             // turning the knob, returns 1 if there was something to do
#define fw_key_event    FW(0x080107DC, void, int, int, int)   // matrix row, column, released
#define fw_key          FW(0x0801149C, void, int, int, int)   // these four: code, type, released
#define fw_media        FW(0x08010454, void, int, int, int)
#define fw_switch       FW(0x0800AA60, void, int, int, int)   // profile and layer
#define fw_mouse        FW(0x0800A810, void, int, int, int)
#define fw_combination  FW(0x0801035C, void, int, int, int)   // key together with Ctrl, Shift, Alt, Win
#define TURNED_LEFT       (*(volatile u8 *)0x20000097)
#define TURNED_RIGHT      (*(volatile u8 *)0x20000096)
#define FN_HELD           (*(volatile u8 *)0x200000A9)
#define SPEED             (*(volatile u8 *)0x200000E6)        // 1..20, a delay: more is slower
#define SPEED_CHANGED     (*(volatile u8 *)0x200000E7)        // 1 = the main loop stores the speed
#define BRIGHTNESS_CHANGED (*(volatile u8 *)0x200000FF)       // 1 = the main loop applies and stores the brightness
#define USB_STATE         (*(volatile u8 *)0x20002EEE)        // 2 = configured, 3 = suspended

typedef struct { u8 code, type; } Action;                     // like an entry of the Fn tables
typedef struct { u8 code, type; u16 wait; } Step;             // type 0 = only wait, + 0x80 = release; then wait in ms
#define ORIGINAL 0xFF                                         // type: the original firmware handles it
#include "actions.h"    // generated: gd_turn_actions[4] (left, right, Fn + left, Fn + right), gd_press_action, gd_steps[], gd_macros[]

static volatile u32 g_ms;       // counted by the interrupt
static u32 g_stepTime, g_saveTime;
static u16 g_step, g_wait;
static u8 g_macro;              // running macro + 1, 0 = none
static u8 g_saveBrightness, g_saveSpeed;
static u8 g_pressed;            // the own action of the knob press is held
static Action g_turned;         // action of the last turn that still has to be released, type 0 = none

void gd_tick(void *timer, int flag)
{
    fw_timer_ack(timer, flag);
    g_ms++;
}

static int equal(u32 a, u32 b, int size)
{
    while (size--) if (((volatile u8 *)a)[size] != ((volatile u8 *)b)[size]) return 0;
    return 1;
}

// A key that is pressed and released again before the PC has got the first report would be lost.
static int reports_sent(void)
{
    return equal(0x2000021C, 0x200000C6, 8) && equal(0x2000028F, 0x20000C16, 0x4F) && equal(0x2000026D, 0x20000BFD, 15)
        && equal(0x20000015, 0x200000CF, 7) && equal(0x20000020, 0x200000DA, 7);
}

static void send(int code, int type, int released)
{
    if (type == 3) fw_media(code, type, released);
    else if (type == 8) fw_switch(code, type, released);
    else if (type == 9) fw_mouse(code, type, released);
    else if (type >= 0xE0) fw_combination(code, type & 0xEF, released);
    else if (type) fw_key(code, type, released);
}

static void stop_macro(void)
{
    for (int i = gd_macros[g_macro - 1]; i < g_step; i++)     // release everything it has pressed so far
        if (gd_steps[i].type && gd_steps[i].type < 0x80) send(gd_steps[i].code, gd_steps[i].type, 1);
    g_macro = 0;
}

static void start_macro(int macro, int mayStop)
{
    if (g_macro) {
        if (mayStop) stop_macro();
        return;
    }
    g_step = gd_macros[macro];
    g_wait = 0;
    g_macro = (u8)(macro + 1);
}

static void run_macro(void)
{
    if (!g_macro) return;
    if (USB_STATE != 2) {
        stop_macro();
        return;
    }
    if (!reports_sent()) {
        g_stepTime = g_ms;                    // a wait starts when the PC has got the step before
        return;
    }
    if (g_wait && g_ms - g_stepTime <= g_wait) return;
    if (g_step == gd_macros[g_macro]) {
        g_macro = 0;
        return;
    }
    const Step *step = &gd_steps[g_step++];
    send(step->code, step->type & 0x7F, step->type >> 7);
    g_wait = step->wait;
    g_stepTime = g_ms;
}

// Brightness and speed react at once, but are stored only when the knob has been still for a second: storing erases two
// sectors of the flash chip, and the original would do that at every notch.
static void change_brightness(int step)
{
    int level = BRIGHTNESS + step;
    if (!LIGHT_ON || level < 0 || level > 20) return;
    BRIGHTNESS = (u8)level;
#if FULL_POWER
    if (!g_painting)
#endif
        apply_own_brightness();
    g_saveBrightness = 1;
    g_saveTime = g_ms;
}

static void change_speed(int step)
{
    int speed = SPEED + step;
    if (speed < 1 || speed > 20) return;
    SPEED = (u8)speed;
    g_saveSpeed = 1;
    g_saveTime = g_ms;
}

static void save_later(void)
{
    if (!(g_saveBrightness | g_saveSpeed) || g_ms - g_saveTime < 1000 || USB_STATE == 3) return;
    if (g_saveBrightness && LIGHT_ON) BRIGHTNESS_CHANGED = 1;
    if (g_saveSpeed) SPEED_CHANGED = 1;
    g_saveBrightness = g_saveSpeed = 0;
}

static void run_action(int code, int type, int released, int turned)
{
    if (type != 6) send(code, type, released);
    else if (code >= 1 && code <= 4) {        // the original reacts to these only while a key is held for some time
        if (released) return;
        if (code <= 2) change_brightness(code == 1 ? 1 : -1);
        else change_speed(code == 3 ? 1 : -1);
    } else if (code >= FIRST_MACRO && turned) {
        if (!released) start_macro(code - FIRST_MACRO, 0);    // turning on must not stop the macro again
    } else gd_function(code, type, released);
}

// Replaces the handling of the knob rotation, once per millisecond. What has no own action goes to the original.
int gd_turn(void)
{
    const Action *actions = gd_turn_actions + (FN_HELD ? 2 : 0);
    int left = TURNED_LEFT && actions[0].type != ORIGINAL, right = TURNED_RIGHT && actions[1].type != ORIGINAL;
    if (left) TURNED_LEFT = 0;
    if (right) TURNED_RIGHT = 0;
    int busy = fw_turn();
    if (g_turned.type && reports_sent()) {
        run_action(g_turned.code, g_turned.type, 1, 1);
        g_turned.type = 0;
    } else if ((left || right) && USB_STATE != 3) {
        if (g_turned.type) {                  // the PC has not got the last one yet: try again in a millisecond
            if (left) TURNED_LEFT = 1;
            if (right) TURNED_RIGHT = 1;
        } else {
            g_turned = actions[left ? 0 : 1];
            run_action(g_turned.code, g_turned.type, 0, 1);
            if (left && right) TURNED_RIGHT = 1;
            return 1;
        }
    }
    return busy | left | right;
}

// Replaces the key event of a short press of the knob. Fn + knob is an entry in the Fn tables.
void gd_press(int row, int column, int released)
{
    if (gd_press_action.type == ORIGINAL || (released ? !g_pressed : FN_HELD)) {
        fw_key_event(row, column, released);
        return;
    }
    g_pressed = !released;
    run_action(gd_press_action.code, gd_press_action.type, released, 0);
}

// Replaces the sending of the reports in the main loop.
void gd_reports(void)
{
    fw_reports();
    run_macro();
    save_later();
}
#endif

#if LAMPARRAY
// ---- 5. LampArray ---------------------------------------------------------------------------------------------------
#define fw_get_hid_descriptor FW(0x0800F588, const void *, int, int, u16 *)
#define fw_get_report         FW(0x0800F634, int, void)
#define fw_set_report         FW(0x0800F6A0, int, int)
#define fw_render             FW(0x08009548, void, void)
#define fw_standby            FW(0x0800E610, void, int)   // standby check, activity = key pressed
#define fw_overlay            FW(0x0800A914, void, void)  // per-key colours of the profile
#define fw_zone_mask          FW(0x08009158, void, void)  // zones switched off in the profile (logo / side lights / keys)
#define fw_put_led            FW(0x0800FC20, void, int, int, int, int, int)
#define FRAME_CHAIN1          ((volatile u8 *)0x20000CB5) // colours sent to the LED drivers, 216 bytes each
#define FRAME_CHAIN2          ((volatile u8 *)0x20000D8D)
#define LED_CHAIN             ((const u8 *)0x080125FC)
#define LED_OFFSET            ((const u8 *)0x0801268F)

typedef struct {
    u8  bmRequestType, bRequest, wValueL, wValueH, wIndexL, wIndexH;
    u16 wLength;
    const void *data;       // +8  source / destination of the data stage
    u16 remaining;          // +12
    u16 done;               // +14
    u8  configuration;      // +16
    u8  remoteWakeup;       // +17
    u8  state;              // +18  1 addressed, 2 configured, 3 suspended
} UsbControl;
#define USB (*(volatile UsbControl *)0x20002EDC)

#define VENDOR_INTERFACE     2
#define REPORT_TYPE_FEATURE  3
#define DESCRIPTOR_REPORT    0x22
#define USB_CONFIGURED       2
#define USB_SUSPENDED        3

enum { RID_ATTRIBUTES = 1, RID_REQUEST, RID_RESPONSE, RID_MULTI, RID_RANGE, RID_CONTROL };

#include "report_descriptor.h"   // GD_REPORT_DESCRIPTOR: original vendor collection (24 bytes) + LampArray
#include "lamps.h"               // generated: GD_LAMP_COUNT, GD_BOX_*, gd_lamps[]

const u8 gd_report_descriptor[] = { GD_REPORT_DESCRIPTOR };
const u32 gd_report_descriptor_size = sizeof(gd_report_descriptor);

typedef struct { u8 r, g, b, i; } Color;
#define PACKED __attribute__((packed))
typedef struct PACKED { u8 id; u16 count; u32 width, height, depth, kind, minInterval; } Attributes;
typedef struct PACKED { u8 id; u16 lamp; u32 x, y, z, latency, purposes; u8 levels[4], programmable, binding; } Response;
typedef struct PACKED { u8 id; u16 lamp; } Request;
typedef struct PACKED { u8 id, count, flags; u16 lamps[8]; Color colors[8]; } Multi;
typedef struct PACKED { u8 id, flags; u16 first, last; Color color; } Range;
typedef struct PACKED { u8 id, autonomous; } Control;
_Static_assert(sizeof(Attributes) == 23 && sizeof(Response) == 29 && sizeof(Request) == 3, "report size");
_Static_assert(sizeof(Multi) == 51 && sizeof(Range) == 10 && sizeof(Control) == 2, "report size");

static const Attributes g_attributes = {
    RID_ATTRIBUTES, GD_LAMP_COUNT, GD_BOX_WIDTH_UM, GD_BOX_HEIGHT_UM, GD_BOX_DEPTH_UM, 1 /* keyboard */, 25000
};

// All in .bss behind the original stack; build_firmware.py extends the original start-up clearing to it.
static union { u8 raw[64]; Request request; Multi multi; Range range; Control control; } g_rx;
static Response g_response;
static Color g_pending[GD_LAMP_COUNT];      // colours being collected
static Color g_frame[GD_LAMP_COUNT];        // last complete frame
static u16 g_nextLamp;
static volatile u8 g_hostControl;           // 0 = autonomous (keyboard shows its own effect)
static volatile u8 g_dirty;                 // new complete frame, not yet painted

static int reply(const void *data, u16 size)
{
    USB.data = data;
    if (USB.remaining > size) USB.remaining = size;
    return 1;
}

// GET_DESCRIPTOR (HID / report). Windows reads the report descriptor on every enumeration: back to autonomous mode.
const void *gd_get_hid_descriptor(int interface, int type, u16 *length)
{
    if (interface == VENDOR_INTERFACE && type == DESCRIPTOR_REPORT) {
        g_hostControl = 0;
        g_nextLamp = 0;
        *length = sizeof(gd_report_descriptor);
        return gd_report_descriptor;
    }
    return fw_get_hid_descriptor(interface, type, length);
}

int gd_get_report(void)
{
    if (USB.wIndexL == VENDOR_INTERFACE && USB.wValueH == REPORT_TYPE_FEATURE) {
        if (USB.wValueL == RID_ATTRIBUTES) return reply(&g_attributes, sizeof(g_attributes));
        if (USB.wValueL == RID_RESPONSE) {
            const GdLamp *lamp = &gd_lamps[g_nextLamp];
            g_response.id = RID_RESPONSE;
            g_response.lamp = g_nextLamp;
            g_response.x = lamp->x * 100u;
            g_response.y = lamp->y * 100u;
            g_response.z = 0;
            g_response.latency = 25000;
            g_response.purposes = lamp->purposes;
            g_response.levels[0] = g_response.levels[1] = g_response.levels[2] = 255;
            g_response.levels[3] = 1;       // intensity: on/off
            g_response.programmable = 1;
            g_response.binding = lamp->binding;
            g_nextLamp = (u16)(g_nextLamp + 1 < GD_LAMP_COUNT ? g_nextLamp + 1 : 0);
            return reply(&g_response, sizeof(g_response));
        }
    }
    return fw_get_report();
}

static void commit(u8 flags)
{
    if (!(flags & 1)) return;       // LampUpdateComplete
    for (int i = 0; i < GD_LAMP_COUNT; i++) g_frame[i] = g_pending[i];
    g_dirty = 1;
}

static int handle_report(u8 id)
{
    if (g_rx.raw[0] != id) return 0;
    switch (id) {
    case RID_REQUEST:
        g_nextLamp = g_rx.request.lamp < GD_LAMP_COUNT ? g_rx.request.lamp : 0;
        return 1;
    case RID_MULTI:
        if (g_rx.multi.count > 8) return 0;
        for (int i = 0; i < g_rx.multi.count; i++)
            if (g_rx.multi.lamps[i] >= GD_LAMP_COUNT) return 0;
        for (int i = 0; i < g_rx.multi.count; i++) g_pending[g_rx.multi.lamps[i]] = g_rx.multi.colors[i];
        commit(g_rx.multi.flags);
        return 1;
    case RID_RANGE:
        if (g_rx.range.first > g_rx.range.last || g_rx.range.last >= GD_LAMP_COUNT) return 0;
        for (int i = g_rx.range.first; i <= g_rx.range.last; i++) g_pending[i] = g_rx.range.color;
        commit(g_rx.range.flags);
        return 1;
    default:            // RID_CONTROL
        g_hostControl = g_rx.control.autonomous == 0;
        return 1;
    }
}

// Called twice by the original: dataReceived = 0 after SETUP (provide a buffer), 1 after the data stage.
int gd_set_report(int dataReceived)
{
    if (USB.wIndexL == VENDOR_INTERFACE && USB.wValueH == REPORT_TYPE_FEATURE) {
        u8 id = USB.wValueL;
        u16 need = id == RID_REQUEST ? sizeof(Request) : id == RID_MULTI ? sizeof(Multi) :
                   id == RID_RANGE ? sizeof(Range) : id == RID_CONTROL ? sizeof(Control) : 0;
        if (need) {
            if (USB.wLength < need || USB.wLength > sizeof(g_rx)) return 0;
            if (dataReceived) return handle_report(id);
            USB.data = g_rx.raw;
            return 1;
        }
    }
    return fw_set_report(dataReceived);
}

static int host_active(void)
{
    return g_hostControl && USB.state == USB_CONFIGURED && EFFECT < EFFECT_COUNT;
}

static void paint(void)
{
    g_dirty = 0;            // before reading the frame: a frame arriving meanwhile is painted in the next round
    for (int i = 0; i < GD_LAMP_COUNT; i++) {
        Color c = g_frame[i];
        if (c.i == 0) c.r = c.g = c.b = 0;
        u8 led = gd_lamps[i].led;
        fw_put_led(LED_CHAIN[led], LED_OFFSET[led], c.r, c.g, c.b);
    }
    fw_zone_mask();
}

// Replaces the periodic call of the effect renderer in the main loop (only 5-9 times per second, depending on the
// effect). The profile effect number stays untouched, so Fn keys, saving and profile switching keep working while
// Windows controls the lamps. Taking over and giving back happens only in gd_loop_end().
// While the PC sleeps (USB suspend) the main loop keeps running with a slow clock and the SPI pins switched off. The
// LampArray code then never touches hardware, only RAM, and keeps the Windows picture until the PC is back.
void gd_render(void)
{
    if (!g_painting) fw_render();
    else if (host_active()) paint();
}

// Replaces the standby check at the end of every main loop round: shows new frames at once, independent of the
// effect speed, and gives the lamps back. The original sends the frame buffers to the LED drivers every 5 ms.
void gd_loop_end(int activity)
{
    if (host_active()) {
        if (!g_painting) {      // take over: first the new colours, then full power, so the own effect does not flash up
            g_painting = 1;
            paint();
#if FULL_POWER
            fw_send_frame();
            full_power();
#endif
        } else if (g_dirty) {
            paint();
        }
    } else if (g_painting && USB.state != USB_SUSPENDED) {
        g_painting = 0;         // give back: first the own brightness, then the own colours
#if FULL_POWER
        apply_own_brightness();
#endif
        for (int i = 0; i < FRAME_SIZE; i++) FRAME_CHAIN1[i] = FRAME_CHAIN2[i] = 0;
        fw_render();        // the profile effect was never changed, it simply continues
    }
    fw_standby(activity);
}

// Per-key colours of the profile would hide the Windows colours.
void gd_overlay(void)
{
    if (!g_painting) fw_overlay();
}
#endif
