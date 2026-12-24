// Gmmk3LampArray - UMDF2 virtual HID LampArray for the Glorious GMMK 3 100% Wired ISO (unofficial).
//
// Windows Dynamic Lighting talks to this virtual HID device (root-enumerated, mshidumdf.sys as function driver).
// The driver forwards the lamp colours to the real keyboard using the firmware's RAM-only direct mode
// (feature report 7, command 0x10, one report per colour channel; see docs/protocol.md).
// No flash writes, no firmware patch. If the driver stops sending, the keyboard returns to its own profile
// after about one second.

#include <windows.h>
#include <wdf.h>
#include <initguid.h>
// hidclass.h (GUID_DEVINTERFACE_HID) comes in through hidport.h
#include <hidport.h>
#include <hidsdi.h>
#include <hidpi.h>
#include <cfgmgr32.h>
#include <strsafe.h>

#include "LampArray.h"
#include "Lamps.g.h"

// ---------------------------------------------------------------------------------------------------------------------
// Configuration

// WARNING: 1209:0001 is the pid.codes TEST ID. It is not unique and only meant for private testing on your own PC.
// Do not distribute a compiled driver with it; get your own free ID first: https://pid.codes
// (The real keyboard's ID is not used on purpose: the virtual device must not look like the keyboard.)
#define VIRTUAL_VENDOR_ID      0x1209
#define VIRTUAL_PRODUCT_ID     0x0001
#define VIRTUAL_VERSION        0x0100

#define KBD_VID_PID_TAG        L"vid_342d&pid_e3d1&mi_02"
#define KBD_USAGE_PAGE         0xFF01
#define KBD_USAGE              0x0001
#define KBD_FEATURE_LENGTH     264
#define KBD_REPORT_ID          0x07
#define KBD_CMD_DIRECT         0x10
#define KBD_DIRECT_DATA_OFFSET 8
#define KBD_DIRECT_LED_COUNT   147

#define MIN_FRAME_INTERVAL_MS  22    // 3 reports take ~21 ms (measured: 47.6 frames/s)
#define KEEPALIVE_INTERVAL_MS  250   // firmware falls back after ~1000 ms without a direct report
#define REOPEN_INTERVAL_MS     2000
#define REPORTED_MIN_UPDATE_US 25000
#define REPORTED_LATENCY_US    25000

static const WCHAR g_Manufacturer[] = L"GMMK3 LampArray (unofficial)";
static const WCHAR g_Product[]      = L"GMMK 3 100% ISO LampArray";
static const WCHAR g_Serial[]       = L"GMMK3-ISO-0001";

// ---------------------------------------------------------------------------------------------------------------------
// Device context

typedef struct _DEVICE_CONTEXT {
    WDFDEVICE  Device;
    WDFQUEUE   ReadQueue;          // parks IOCTL_HID_READ_REPORT (we have no input reports)

    SRWLOCK    Lock;               // protects everything below
    LAMP_COLOR Pending[GMMK3_LAMP_COUNT];   // colours being assembled by the host
    LAMP_COLOR Frame[GMMK3_LAMP_COUNT];     // last complete frame
    USHORT     NextAttributesLampId;
    BOOL       Autonomous;         // TRUE: keyboard shows its own effects, we send nothing
    ULONG      FrameSerial;        // incremented on every completed frame

    HANDLE     StopEvent;
    HANDLE     WakeEvent;
    HANDLE     Worker;
} DEVICE_CONTEXT, *PDEVICE_CONTEXT;

WDF_DECLARE_CONTEXT_TYPE_WITH_NAME(DEVICE_CONTEXT, GetDeviceContext)

EVT_WDF_DRIVER_DEVICE_ADD         EvtDeviceAdd;
EVT_WDF_DEVICE_D0_ENTRY           EvtDeviceD0Entry;
EVT_WDF_DEVICE_D0_EXIT            EvtDeviceD0Exit;
EVT_WDF_OBJECT_CONTEXT_CLEANUP    EvtDeviceCleanup;
EVT_WDF_IO_QUEUE_IO_DEVICE_CONTROL EvtIoDeviceControl;

// ---------------------------------------------------------------------------------------------------------------------
// Keyboard side

static HANDLE OpenKeyboard()
{
    ULONG length = 0;
    if (CM_Get_Device_Interface_List_SizeW(&length, (LPGUID)&GUID_DEVINTERFACE_HID, nullptr,
                                           CM_GET_DEVICE_INTERFACE_LIST_PRESENT) != CR_SUCCESS || length == 0)
        return INVALID_HANDLE_VALUE;

    PWSTR list = (PWSTR)HeapAlloc(GetProcessHeap(), HEAP_ZERO_MEMORY, length * sizeof(WCHAR));
    if (!list) return INVALID_HANDLE_VALUE;

    HANDLE result = INVALID_HANDLE_VALUE;
    if (CM_Get_Device_Interface_ListW((LPGUID)&GUID_DEVINTERFACE_HID, nullptr, list, length,
                                      CM_GET_DEVICE_INTERFACE_LIST_PRESENT) == CR_SUCCESS) {
        for (PWSTR path = list; *path && result == INVALID_HANDLE_VALUE; path += wcslen(path) + 1) {
            WCHAR lower[512];
            if (FAILED(StringCchCopyW(lower, ARRAYSIZE(lower), path))) continue;
            _wcslwr_s(lower, ARRAYSIZE(lower));
            if (!wcsstr(lower, KBD_VID_PID_TAG)) continue;

            // Access 0 is enough for HidD_SetFeature and does not conflict with other users of the collection.
            HANDLE h = CreateFileW(path, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, nullptr, OPEN_EXISTING, 0, nullptr);
            if (h == INVALID_HANDLE_VALUE) continue;

            PHIDP_PREPARSED_DATA ppd = nullptr;
            HIDP_CAPS caps = {};
            BOOL match = HidD_GetPreparsedData(h, &ppd) && HidP_GetCaps(ppd, &caps) == HIDP_STATUS_SUCCESS &&
                         caps.UsagePage == KBD_USAGE_PAGE && caps.Usage == KBD_USAGE &&
                         caps.FeatureReportByteLength == KBD_FEATURE_LENGTH;
            if (ppd) HidD_FreePreparsedData(ppd);
            if (match) result = h; else CloseHandle(h);
        }
    }
    HeapFree(GetProcessHeap(), 0, list);
    return result;
}

static BOOL SendFrame(HANDLE keyboard, const LAMP_COLOR* frame)
{
    for (int channel = 0; channel < 3; channel++) {
        UCHAR report[KBD_FEATURE_LENGTH] = {};
        report[0] = KBD_REPORT_ID;
        report[1] = KBD_CMD_DIRECT;
        report[2] = (UCHAR)(channel + 1);   // 1 = red, 2 = green, 3 = blue
        for (int i = 0; i < GMMK3_LAMP_COUNT; i++) {
            const LAMP_COLOR& c = frame[i];
            UCHAR v = channel == 0 ? c.Red : channel == 1 ? c.Green : c.Blue;
            if (c.Intensity == 0) v = 0;    // IntensityLevelCount = 1: intensity is on/off
            report[KBD_DIRECT_DATA_OFFSET + g_Gmmk3Lamps[i].led] = v;
        }
        if (!HidD_SetFeature(keyboard, report, sizeof(report))) return FALSE;
    }
    return TRUE;
}

static DWORD WINAPI WorkerThread(LPVOID param)
{
    PDEVICE_CONTEXT ctx = (PDEVICE_CONTEXT)param;
    HANDLE keyboard = INVALID_HANDLE_VALUE;
    ULONGLONG lastOpenAttempt = 0, lastSend = 0;
    ULONG sentSerial = (ULONG)-1;
    HANDLE events[2] = { ctx->StopEvent, ctx->WakeEvent };
    LAMP_COLOR frame[GMMK3_LAMP_COUNT];

    for (;;) {
        DWORD wait = WaitForMultipleObjects(2, events, FALSE, KEEPALIVE_INTERVAL_MS);
        if (wait == WAIT_OBJECT_0) break;

        AcquireSRWLockShared(&ctx->Lock);
        BOOL autonomous = ctx->Autonomous;
        ULONG serial = ctx->FrameSerial;
        memcpy(frame, ctx->Frame, sizeof(frame));
        ReleaseSRWLockShared(&ctx->Lock);

        if (autonomous) {
            // Stop sending; the firmware restores the profile effect by itself after ~1 s.
            if (keyboard != INVALID_HANDLE_VALUE) { CloseHandle(keyboard); keyboard = INVALID_HANDLE_VALUE; }
            sentSerial = (ULONG)-1;
            continue;
        }

        ULONGLONG now = GetTickCount64();
        BOOL keepAliveDue = now - lastSend >= KEEPALIVE_INTERVAL_MS;
        if (serial == sentSerial && !keepAliveDue) continue;
        if (now - lastSend < MIN_FRAME_INTERVAL_MS) {
            // coalesce bursts: wait for the rest of the interval (or stop), then send the newest frame
            if (WaitForSingleObject(ctx->StopEvent, (DWORD)(MIN_FRAME_INTERVAL_MS - (now - lastSend))) == WAIT_OBJECT_0)
                break;
            AcquireSRWLockShared(&ctx->Lock);
            serial = ctx->FrameSerial;
            memcpy(frame, ctx->Frame, sizeof(frame));
            autonomous = ctx->Autonomous;
            ReleaseSRWLockShared(&ctx->Lock);
            if (autonomous) continue;
        }

        if (keyboard == INVALID_HANDLE_VALUE) {
            if (GetTickCount64() - lastOpenAttempt < REOPEN_INTERVAL_MS) continue;
            lastOpenAttempt = GetTickCount64();
            keyboard = OpenKeyboard();
            if (keyboard == INVALID_HANDLE_VALUE) continue;
        }

        if (SendFrame(keyboard, frame)) {
            sentSerial = serial;
        } else {
            CloseHandle(keyboard);   // unplugged or busy: reopen later
            keyboard = INVALID_HANDLE_VALUE;
        }
        lastSend = GetTickCount64();
    }

    if (keyboard != INVALID_HANDLE_VALUE) CloseHandle(keyboard);
    return 0;
}

// ---------------------------------------------------------------------------------------------------------------------
// Driver / device setup

extern "C" NTSTATUS DriverEntry(_In_ PDRIVER_OBJECT DriverObject, _In_ PUNICODE_STRING RegistryPath)
{
    WDF_DRIVER_CONFIG config;
    WDF_DRIVER_CONFIG_INIT(&config, EvtDeviceAdd);
    return WdfDriverCreate(DriverObject, RegistryPath, WDF_NO_OBJECT_ATTRIBUTES, &config, WDF_NO_HANDLE);
}

NTSTATUS EvtDeviceAdd(_In_ WDFDRIVER Driver, _Inout_ PWDFDEVICE_INIT DeviceInit)
{
    UNREFERENCED_PARAMETER(Driver);

    // mshidumdf.sys is the function driver; this UMDF driver is a filter below it.
    WdfFdoInitSetFilter(DeviceInit);

    WDF_PNPPOWER_EVENT_CALLBACKS pnp;
    WDF_PNPPOWER_EVENT_CALLBACKS_INIT(&pnp);
    pnp.EvtDeviceD0Entry = EvtDeviceD0Entry;
    pnp.EvtDeviceD0Exit = EvtDeviceD0Exit;
    WdfDeviceInitSetPnpPowerEventCallbacks(DeviceInit, &pnp);

    WDF_OBJECT_ATTRIBUTES attributes;
    WDF_OBJECT_ATTRIBUTES_INIT_CONTEXT_TYPE(&attributes, DEVICE_CONTEXT);
    attributes.EvtCleanupCallback = EvtDeviceCleanup;

    WDFDEVICE device;
    NTSTATUS status = WdfDeviceCreate(&DeviceInit, &attributes, &device);
    if (!NT_SUCCESS(status)) return status;

    PDEVICE_CONTEXT ctx = GetDeviceContext(device);
    ctx->Device = device;
    InitializeSRWLock(&ctx->Lock);
    ctx->Autonomous = TRUE;
    for (int i = 0; i < GMMK3_LAMP_COUNT; i++) {
        ctx->Pending[i] = { 0, 0, 0, 1 };
        ctx->Frame[i] = { 0, 0, 0, 1 };
    }
    ctx->StopEvent = CreateEventW(nullptr, TRUE, FALSE, nullptr);
    ctx->WakeEvent = CreateEventW(nullptr, FALSE, FALSE, nullptr);
    if (!ctx->StopEvent || !ctx->WakeEvent) return STATUS_INSUFFICIENT_RESOURCES;

    WDF_IO_QUEUE_CONFIG queueConfig;
    WDF_IO_QUEUE_CONFIG_INIT_DEFAULT_QUEUE(&queueConfig, WdfIoQueueDispatchParallel);
    queueConfig.EvtIoDeviceControl = EvtIoDeviceControl;
    WDFQUEUE queue;
    status = WdfIoQueueCreate(device, &queueConfig, WDF_NO_OBJECT_ATTRIBUTES, &queue);
    if (!NT_SUCCESS(status)) return status;

    WDF_IO_QUEUE_CONFIG_INIT(&queueConfig, WdfIoQueueDispatchManual);
    return WdfIoQueueCreate(device, &queueConfig, WDF_NO_OBJECT_ATTRIBUTES, &ctx->ReadQueue);
}

NTSTATUS EvtDeviceD0Entry(_In_ WDFDEVICE Device, _In_ WDF_POWER_DEVICE_STATE PreviousState)
{
    UNREFERENCED_PARAMETER(PreviousState);
    PDEVICE_CONTEXT ctx = GetDeviceContext(Device);
    ResetEvent(ctx->StopEvent);
    ctx->Worker = CreateThread(nullptr, 0, WorkerThread, ctx, 0, nullptr);
    return ctx->Worker ? STATUS_SUCCESS : STATUS_INSUFFICIENT_RESOURCES;
}

NTSTATUS EvtDeviceD0Exit(_In_ WDFDEVICE Device, _In_ WDF_POWER_DEVICE_STATE TargetState)
{
    UNREFERENCED_PARAMETER(TargetState);
    PDEVICE_CONTEXT ctx = GetDeviceContext(Device);
    if (ctx->Worker) {
        SetEvent(ctx->StopEvent);
        WaitForSingleObject(ctx->Worker, INFINITE);
        CloseHandle(ctx->Worker);
        ctx->Worker = nullptr;
    }
    return STATUS_SUCCESS;
}

VOID EvtDeviceCleanup(_In_ WDFOBJECT Object)
{
    PDEVICE_CONTEXT ctx = GetDeviceContext((WDFDEVICE)Object);
    if (ctx->StopEvent) CloseHandle(ctx->StopEvent);
    if (ctx->WakeEvent) CloseHandle(ctx->WakeEvent);
}

// ---------------------------------------------------------------------------------------------------------------------
// HID requests

static NTSTATUS CopyToRequest(WDFREQUEST request, const void* data, size_t size)
{
    WDFMEMORY memory;
    NTSTATUS status = WdfRequestRetrieveOutputMemory(request, &memory);
    if (!NT_SUCCESS(status)) return status;
    size_t length;
    WdfMemoryGetBuffer(memory, &length);
    if (length < size) return STATUS_INVALID_BUFFER_SIZE;
    status = WdfMemoryCopyFromBuffer(memory, 0, (PVOID)data, size);
    if (NT_SUCCESS(status)) WdfRequestSetInformation(request, size);
    return status;
}

// UMDF HID transfer buffers:
//   GET_FEATURE: the report is written to the OUTPUT buffer; the requested report ID is the first byte of the
//                INPUT buffer (HidD_GetFeature puts it in buffer[0]).
//   SET_FEATURE: the report is in the INPUT buffer and its FIRST BYTE is the report ID. There is an output
//                buffer too, but it does NOT carry the report ID (it is zero-filled) - reading the ID from it
//                is wrong and makes every SetFeature fail with STATUS_INVALID_PARAMETER.
static NTSTATUS GetXferBuffers(WDFREQUEST request, bool toHost, PUCHAR* report, size_t* reportLength, UCHAR* reportId)
{
    WDFMEMORY reportMemory;
    NTSTATUS status = toHost ? WdfRequestRetrieveOutputMemory(request, &reportMemory)
                             : WdfRequestRetrieveInputMemory(request, &reportMemory);
    if (!NT_SUCCESS(status)) return status;
    *report = (PUCHAR)WdfMemoryGetBuffer(reportMemory, reportLength);
    if (*reportLength < 1) return STATUS_INVALID_BUFFER_SIZE;

    if (toHost) {
        // GET: the report ID is the first byte of the input buffer; fall back to the output buffer's first byte.
        WDFMEMORY idMemory;
        *reportId = (*report)[0];
        if (NT_SUCCESS(WdfRequestRetrieveInputMemory(request, &idMemory))) {
            size_t idLength;
            PUCHAR id = (PUCHAR)WdfMemoryGetBuffer(idMemory, &idLength);
            if (idLength >= 1) *reportId = id[0];
        }
    } else {
        // SET: the report ID is the first byte of the report data itself.
        *reportId = (*report)[0];
    }
    return STATUS_SUCCESS;
}

static void FillLampAttributes(USHORT lampId, LAMP_ATTRIBUTES_RESPONSE_REPORT* r)
{
    const GMMK3_LAMP& lamp = g_Gmmk3Lamps[lampId];
    r->ReportId = LAMPARRAY_REPORT_ATTRIBUTES_RESPONSE;
    r->LampId = lampId;
    r->PositionXInMicrometers = (ULONG)lamp.xUm;
    r->PositionYInMicrometers = (ULONG)lamp.yUm;
    r->PositionZInMicrometers = 0;
    r->UpdateLatencyInMicroseconds = REPORTED_LATENCY_US;
    r->LampPurposes = lamp.purposes;
    r->RedLevelCount = 255;
    r->GreenLevelCount = 255;
    r->BlueLevelCount = 255;
    r->IntensityLevelCount = 1;
    r->IsProgrammable = 1;
    r->InputBinding = lamp.inputBinding;
}

static NTSTATUS GetFeature(PDEVICE_CONTEXT ctx, WDFREQUEST request)
{
    PUCHAR report; size_t length; UCHAR id;
    NTSTATUS status = GetXferBuffers(request, true, &report, &length, &id);
    if (!NT_SUCCESS(status)) return status;

    switch (id) {
    case LAMPARRAY_REPORT_ATTRIBUTES: {
        if (length < sizeof(LAMPARRAY_ATTRIBUTES_REPORT)) return STATUS_INVALID_BUFFER_SIZE;
        LAMPARRAY_ATTRIBUTES_REPORT r = {};
        r.ReportId = id;
        r.LampCount = GMMK3_LAMP_COUNT;
        r.BoundingBoxWidthInMicrometers = GMMK3_BOX_WIDTH_UM;
        r.BoundingBoxHeightInMicrometers = GMMK3_BOX_HEIGHT_UM;
        r.BoundingBoxDepthInMicrometers = GMMK3_BOX_DEPTH_UM;
        r.LampArrayKind = LAMPARRAY_KIND_KEYBOARD;
        r.MinUpdateIntervalInMicroseconds = REPORTED_MIN_UPDATE_US;
        memcpy(report, &r, sizeof(r));
        WdfRequestSetInformation(request, sizeof(r));
        return STATUS_SUCCESS;
    }
    case LAMPARRAY_REPORT_ATTRIBUTES_RESPONSE: {
        if (length < sizeof(LAMP_ATTRIBUTES_RESPONSE_REPORT)) return STATUS_INVALID_BUFFER_SIZE;
        LAMP_ATTRIBUTES_RESPONSE_REPORT r = {};
        AcquireSRWLockExclusive(&ctx->Lock);
        USHORT lampId = ctx->NextAttributesLampId;
        // The host reads the lamps one after another: advance automatically (wraps at the end).
        ctx->NextAttributesLampId = (USHORT)((lampId + 1) % GMMK3_LAMP_COUNT);
        ReleaseSRWLockExclusive(&ctx->Lock);
        FillLampAttributes(lampId, &r);
        memcpy(report, &r, sizeof(r));
        WdfRequestSetInformation(request, sizeof(r));
        return STATUS_SUCCESS;
    }
    default:
        return STATUS_INVALID_PARAMETER;
    }
}

static void CommitFrameLocked(PDEVICE_CONTEXT ctx)
{
    memcpy(ctx->Frame, ctx->Pending, sizeof(ctx->Frame));
    ctx->FrameSerial++;
}

static NTSTATUS SetFeature(PDEVICE_CONTEXT ctx, WDFREQUEST request)
{
    PUCHAR report; size_t length; UCHAR id;
    NTSTATUS status = GetXferBuffers(request, false, &report, &length, &id);
    if (!NT_SUCCESS(status)) return status;
    BOOL wake = FALSE;

    switch (id) {
    case LAMPARRAY_REPORT_ATTRIBUTES_REQUEST: {
        if (length < sizeof(LAMP_ATTRIBUTES_REQUEST_REPORT)) return STATUS_INVALID_BUFFER_SIZE;
        auto r = (const LAMP_ATTRIBUTES_REQUEST_REPORT*)report;
        AcquireSRWLockExclusive(&ctx->Lock);
        ctx->NextAttributesLampId = r->LampId < GMMK3_LAMP_COUNT ? r->LampId : 0;
        ReleaseSRWLockExclusive(&ctx->Lock);
        break;
    }
    case LAMPARRAY_REPORT_MULTI_UPDATE: {
        if (length < sizeof(LAMP_MULTI_UPDATE_REPORT)) return STATUS_INVALID_BUFFER_SIZE;
        auto r = (const LAMP_MULTI_UPDATE_REPORT*)report;
        if (r->LampCount > LAMPARRAY_MULTI_UPDATE_MAX) return STATUS_INVALID_PARAMETER;
        for (int i = 0; i < r->LampCount; i++)
            if (r->LampIds[i] >= GMMK3_LAMP_COUNT) return STATUS_INVALID_PARAMETER;
        AcquireSRWLockExclusive(&ctx->Lock);
        for (int i = 0; i < r->LampCount; i++) ctx->Pending[r->LampIds[i]] = r->Colors[i];
        if (r->LampUpdateFlags & LAMP_UPDATE_FLAG_COMPLETE) { CommitFrameLocked(ctx); wake = TRUE; }
        ReleaseSRWLockExclusive(&ctx->Lock);
        break;
    }
    case LAMPARRAY_REPORT_RANGE_UPDATE: {
        if (length < sizeof(LAMP_RANGE_UPDATE_REPORT)) return STATUS_INVALID_BUFFER_SIZE;
        auto r = (const LAMP_RANGE_UPDATE_REPORT*)report;
        if (r->LampIdStart > r->LampIdEnd || r->LampIdEnd >= GMMK3_LAMP_COUNT) return STATUS_INVALID_PARAMETER;
        AcquireSRWLockExclusive(&ctx->Lock);
        for (int i = r->LampIdStart; i <= r->LampIdEnd; i++) ctx->Pending[i] = r->Color;
        if (r->LampUpdateFlags & LAMP_UPDATE_FLAG_COMPLETE) { CommitFrameLocked(ctx); wake = TRUE; }
        ReleaseSRWLockExclusive(&ctx->Lock);
        break;
    }
    case LAMPARRAY_REPORT_CONTROL: {
        if (length < sizeof(LAMPARRAY_CONTROL_REPORT)) return STATUS_INVALID_BUFFER_SIZE;
        auto r = (const LAMPARRAY_CONTROL_REPORT*)report;
        AcquireSRWLockExclusive(&ctx->Lock);
        ctx->Autonomous = r->AutonomousMode != 0;
        ReleaseSRWLockExclusive(&ctx->Lock);
        wake = TRUE;
        break;
    }
    default:
        return STATUS_INVALID_PARAMETER;
    }

    if (wake) SetEvent(ctx->WakeEvent);
    WdfRequestSetInformation(request, length);
    return STATUS_SUCCESS;
}

static NTSTATUS GetString(WDFREQUEST request)
{
    WDFMEMORY memory;
    NTSTATUS status = WdfRequestRetrieveInputMemory(request, &memory);
    if (!NT_SUCCESS(status)) return status;
    size_t length;
    PVOID buffer = WdfMemoryGetBuffer(memory, &length);
    if (length < sizeof(ULONG)) return STATUS_INVALID_BUFFER_SIZE;
    ULONG stringId = (*(PULONG)buffer) & 0xFFFF;   // low word: string id, high word: language

    const WCHAR* text;
    switch (stringId) {
    case HID_STRING_ID_IMANUFACTURER: text = g_Manufacturer; break;
    case HID_STRING_ID_IPRODUCT:      text = g_Product; break;
    case HID_STRING_ID_ISERIALNUMBER: text = g_Serial; break;
    default: return STATUS_INVALID_PARAMETER;
    }
    return CopyToRequest(request, text, (wcslen(text) + 1) * sizeof(WCHAR));
}

VOID EvtIoDeviceControl(_In_ WDFQUEUE Queue, _In_ WDFREQUEST Request, _In_ size_t OutputBufferLength,
                        _In_ size_t InputBufferLength, _In_ ULONG IoControlCode)
{
    UNREFERENCED_PARAMETER(OutputBufferLength);
    UNREFERENCED_PARAMETER(InputBufferLength);
    PDEVICE_CONTEXT ctx = GetDeviceContext(WdfIoQueueGetDevice(Queue));
    NTSTATUS status;

    switch (IoControlCode) {
    case IOCTL_HID_GET_DEVICE_DESCRIPTOR: {
        HID_DESCRIPTOR d = {};
        d.bLength = sizeof(d);
        d.bDescriptorType = HID_HID_DESCRIPTOR_TYPE;
        d.bcdHID = 0x0101;
        d.bCountry = 0;
        d.bNumDescriptors = 1;
        d.DescriptorList[0].bReportType = HID_REPORT_DESCRIPTOR_TYPE;
        d.DescriptorList[0].wReportLength = sizeof(g_LampArrayReportDescriptor);
        status = CopyToRequest(Request, &d, sizeof(d));
        break;
    }
    case IOCTL_HID_GET_REPORT_DESCRIPTOR:
        status = CopyToRequest(Request, g_LampArrayReportDescriptor, sizeof(g_LampArrayReportDescriptor));
        break;
    case IOCTL_HID_GET_DEVICE_ATTRIBUTES: {
        HID_DEVICE_ATTRIBUTES a = {};
        a.Size = sizeof(a);
        a.VendorID = VIRTUAL_VENDOR_ID;
        a.ProductID = VIRTUAL_PRODUCT_ID;
        a.VersionNumber = VIRTUAL_VERSION;
        status = CopyToRequest(Request, &a, sizeof(a));
        break;
    }
    case IOCTL_HID_READ_REPORT:
        // No input reports: park the read until the device goes away (the framework cancels it then).
        status = WdfRequestForwardToIoQueue(Request, ctx->ReadQueue);
        if (NT_SUCCESS(status)) return;
        break;
    case IOCTL_UMDF_HID_GET_FEATURE:
        status = GetFeature(ctx, Request);
        break;
    case IOCTL_UMDF_HID_SET_FEATURE:
        status = SetFeature(ctx, Request);
        break;
    case IOCTL_HID_GET_STRING:
        status = GetString(Request);
        break;
    default:
        status = STATUS_NOT_IMPLEMENTED;
        break;
    }
    WdfRequestComplete(Request, status);
}
