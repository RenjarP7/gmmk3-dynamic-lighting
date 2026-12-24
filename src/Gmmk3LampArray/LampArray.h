// HID LampArray report descriptor and report layouts (HID Usage Tables, page 0x59 "Lighting and Illumination").
// Report IDs: 1 LampArrayAttributes (get), 2 LampAttributesRequest (set), 3 LampAttributesResponse (get),
//             4 LampMultiUpdate (set), 5 LampRangeUpdate (set), 6 LampArrayControl (set).
#pragma once

#define LAMPARRAY_REPORT_ATTRIBUTES          1
#define LAMPARRAY_REPORT_ATTRIBUTES_REQUEST  2
#define LAMPARRAY_REPORT_ATTRIBUTES_RESPONSE 3
#define LAMPARRAY_REPORT_MULTI_UPDATE        4
#define LAMPARRAY_REPORT_RANGE_UPDATE        5
#define LAMPARRAY_REPORT_CONTROL             6

#define LAMPARRAY_MULTI_UPDATE_MAX           8
#define LAMP_UPDATE_FLAG_COMPLETE            0x01

#define LAMPARRAY_KIND_KEYBOARD              1
#define LAMP_PURPOSE_CONTROL                 0x01
#define LAMP_PURPOSE_ACCENT                  0x02
#define LAMP_PURPOSE_BRANDING                0x04

// clang-format off
static const UCHAR g_LampArrayReportDescriptor[] = {
    0x05, 0x59,                    // Usage Page (Lighting And Illumination)
    0x09, 0x01,                    // Usage (LampArray)
    0xA1, 0x01,                    // Collection (Application)

    0x85, LAMPARRAY_REPORT_ATTRIBUTES,
    0x09, 0x02,                    //   Usage (LampArrayAttributesReport)
    0xA1, 0x02,                    //   Collection (Logical)
    0x09, 0x03,                    //     Usage (LampCount)
    0x15, 0x00,                    //     Logical Minimum (0)
    0x27, 0xFF, 0xFF, 0x00, 0x00,  //     Logical Maximum (65535)
    0x75, 0x10,                    //     Report Size (16)
    0x95, 0x01,                    //     Report Count (1)
    0xB1, 0x03,                    //     Feature (Const,Var,Abs)
    0x09, 0x04,                    //     Usage (BoundingBoxWidthInMicrometers)
    0x09, 0x05,                    //     Usage (BoundingBoxHeightInMicrometers)
    0x09, 0x06,                    //     Usage (BoundingBoxDepthInMicrometers)
    0x09, 0x07,                    //     Usage (LampArrayKind)
    0x09, 0x08,                    //     Usage (MinUpdateIntervalInMicroseconds)
    0x15, 0x00,                    //     Logical Minimum (0)
    0x27, 0xFF, 0xFF, 0xFF, 0x7F,  //     Logical Maximum (2147483647)
    0x75, 0x20,                    //     Report Size (32)
    0x95, 0x05,                    //     Report Count (5)
    0xB1, 0x03,                    //     Feature (Const,Var,Abs)
    0xC0,                          //   End Collection

    0x85, LAMPARRAY_REPORT_ATTRIBUTES_REQUEST,
    0x09, 0x20,                    //   Usage (LampAttributesRequestReport)
    0xA1, 0x02,                    //   Collection (Logical)
    0x09, 0x21,                    //     Usage (LampId)
    0x15, 0x00,                    //     Logical Minimum (0)
    0x27, 0xFF, 0xFF, 0x00, 0x00,  //     Logical Maximum (65535)
    0x75, 0x10,                    //     Report Size (16)
    0x95, 0x01,                    //     Report Count (1)
    0xB1, 0x02,                    //     Feature (Data,Var,Abs)
    0xC0,                          //   End Collection

    0x85, LAMPARRAY_REPORT_ATTRIBUTES_RESPONSE,
    0x09, 0x22,                    //   Usage (LampAttributesResponseReport)
    0xA1, 0x02,                    //   Collection (Logical)
    0x09, 0x21,                    //     Usage (LampId)
    0x15, 0x00,                    //     Logical Minimum (0)
    0x27, 0xFF, 0xFF, 0x00, 0x00,  //     Logical Maximum (65535)
    0x75, 0x10,                    //     Report Size (16)
    0x95, 0x01,                    //     Report Count (1)
    0xB1, 0x02,                    //     Feature (Data,Var,Abs)
    0x09, 0x23,                    //     Usage (PositionXInMicrometers)
    0x09, 0x24,                    //     Usage (PositionYInMicrometers)
    0x09, 0x25,                    //     Usage (PositionZInMicrometers)
    0x09, 0x27,                    //     Usage (UpdateLatencyInMicroseconds)
    0x09, 0x26,                    //     Usage (LampPurposes)
    0x15, 0x00,                    //     Logical Minimum (0)
    0x27, 0xFF, 0xFF, 0xFF, 0x7F,  //     Logical Maximum (2147483647)
    0x75, 0x20,                    //     Report Size (32)
    0x95, 0x05,                    //     Report Count (5)
    0xB1, 0x02,                    //     Feature (Data,Var,Abs)
    0x09, 0x28,                    //     Usage (RedLevelCount)
    0x09, 0x29,                    //     Usage (GreenLevelCount)
    0x09, 0x2A,                    //     Usage (BlueLevelCount)
    0x09, 0x2B,                    //     Usage (IntensityLevelCount)
    0x09, 0x2C,                    //     Usage (IsProgrammable)
    0x09, 0x2D,                    //     Usage (InputBinding)
    0x15, 0x00,                    //     Logical Minimum (0)
    0x26, 0xFF, 0x00,              //     Logical Maximum (255)
    0x75, 0x08,                    //     Report Size (8)
    0x95, 0x06,                    //     Report Count (6)
    0xB1, 0x02,                    //     Feature (Data,Var,Abs)
    0xC0,                          //   End Collection

    0x85, LAMPARRAY_REPORT_MULTI_UPDATE,
    0x09, 0x50,                    //   Usage (LampMultiUpdateReport)
    0xA1, 0x02,                    //   Collection (Logical)
    0x09, 0x03,                    //     Usage (LampCount)
    0x09, 0x55,                    //     Usage (LampUpdateFlags)
    0x15, 0x00,                    //     Logical Minimum (0)
    0x25, 0x08,                    //     Logical Maximum (8)
    0x75, 0x08,                    //     Report Size (8)
    0x95, 0x02,                    //     Report Count (2)
    0xB1, 0x02,                    //     Feature (Data,Var,Abs)
    0x09, 0x21, 0x09, 0x21, 0x09, 0x21, 0x09, 0x21, //     Usage (LampId) x8
    0x09, 0x21, 0x09, 0x21, 0x09, 0x21, 0x09, 0x21,
    0x15, 0x00,                    //     Logical Minimum (0)
    0x27, 0xFF, 0xFF, 0x00, 0x00,  //     Logical Maximum (65535)
    0x75, 0x10,                    //     Report Size (16)
    0x95, 0x08,                    //     Report Count (8)
    0xB1, 0x02,                    //     Feature (Data,Var,Abs)
    0x09, 0x51, 0x09, 0x52, 0x09, 0x53, 0x09, 0x54, //     Usage (Red, Green, Blue, Intensity UpdateChannel) x8
    0x09, 0x51, 0x09, 0x52, 0x09, 0x53, 0x09, 0x54,
    0x09, 0x51, 0x09, 0x52, 0x09, 0x53, 0x09, 0x54,
    0x09, 0x51, 0x09, 0x52, 0x09, 0x53, 0x09, 0x54,
    0x09, 0x51, 0x09, 0x52, 0x09, 0x53, 0x09, 0x54,
    0x09, 0x51, 0x09, 0x52, 0x09, 0x53, 0x09, 0x54,
    0x09, 0x51, 0x09, 0x52, 0x09, 0x53, 0x09, 0x54,
    0x09, 0x51, 0x09, 0x52, 0x09, 0x53, 0x09, 0x54,
    0x15, 0x00,                    //     Logical Minimum (0)
    0x26, 0xFF, 0x00,              //     Logical Maximum (255)
    0x75, 0x08,                    //     Report Size (8)
    0x95, 0x20,                    //     Report Count (32)
    0xB1, 0x02,                    //     Feature (Data,Var,Abs)
    0xC0,                          //   End Collection

    0x85, LAMPARRAY_REPORT_RANGE_UPDATE,
    0x09, 0x60,                    //   Usage (LampRangeUpdateReport)
    0xA1, 0x02,                    //   Collection (Logical)
    0x09, 0x55,                    //     Usage (LampUpdateFlags)
    0x15, 0x00,                    //     Logical Minimum (0)
    0x25, 0x08,                    //     Logical Maximum (8)
    0x75, 0x08,                    //     Report Size (8)
    0x95, 0x01,                    //     Report Count (1)
    0xB1, 0x02,                    //     Feature (Data,Var,Abs)
    0x09, 0x61,                    //     Usage (LampIdStart)
    0x09, 0x62,                    //     Usage (LampIdEnd)
    0x15, 0x00,                    //     Logical Minimum (0)
    0x27, 0xFF, 0xFF, 0x00, 0x00,  //     Logical Maximum (65535)
    0x75, 0x10,                    //     Report Size (16)
    0x95, 0x02,                    //     Report Count (2)
    0xB1, 0x02,                    //     Feature (Data,Var,Abs)
    0x09, 0x51, 0x09, 0x52, 0x09, 0x53, 0x09, 0x54, //     Usage (Red, Green, Blue, Intensity UpdateChannel)
    0x15, 0x00,                    //     Logical Minimum (0)
    0x26, 0xFF, 0x00,              //     Logical Maximum (255)
    0x75, 0x08,                    //     Report Size (8)
    0x95, 0x04,                    //     Report Count (4)
    0xB1, 0x02,                    //     Feature (Data,Var,Abs)
    0xC0,                          //   End Collection

    0x85, LAMPARRAY_REPORT_CONTROL,
    0x09, 0x70,                    //   Usage (LampArrayControlReport)
    0xA1, 0x02,                    //   Collection (Logical)
    0x09, 0x71,                    //     Usage (AutonomousMode)
    0x15, 0x00,                    //     Logical Minimum (0)
    0x25, 0x01,                    //     Logical Maximum (1)
    0x75, 0x08,                    //     Report Size (8)
    0x95, 0x01,                    //     Report Count (1)
    0xB1, 0x02,                    //     Feature (Data,Var,Abs)
    0xC0,                          //   End Collection

    0xC0                           // End Collection
};
// clang-format on

#include <pshpack1.h>
typedef struct {
    UCHAR  ReportId;
    USHORT LampCount;
    ULONG  BoundingBoxWidthInMicrometers;
    ULONG  BoundingBoxHeightInMicrometers;
    ULONG  BoundingBoxDepthInMicrometers;
    ULONG  LampArrayKind;
    ULONG  MinUpdateIntervalInMicroseconds;
} LAMPARRAY_ATTRIBUTES_REPORT;

typedef struct {
    UCHAR  ReportId;
    USHORT LampId;
} LAMP_ATTRIBUTES_REQUEST_REPORT;

typedef struct {
    UCHAR  ReportId;
    USHORT LampId;
    ULONG  PositionXInMicrometers;
    ULONG  PositionYInMicrometers;
    ULONG  PositionZInMicrometers;
    ULONG  UpdateLatencyInMicroseconds;
    ULONG  LampPurposes;
    UCHAR  RedLevelCount;
    UCHAR  GreenLevelCount;
    UCHAR  BlueLevelCount;
    UCHAR  IntensityLevelCount;
    UCHAR  IsProgrammable;
    UCHAR  InputBinding;
} LAMP_ATTRIBUTES_RESPONSE_REPORT;

typedef struct {
    UCHAR Red;
    UCHAR Green;
    UCHAR Blue;
    UCHAR Intensity;
} LAMP_COLOR;

typedef struct {
    UCHAR      ReportId;
    UCHAR      LampCount;
    UCHAR      LampUpdateFlags;
    USHORT     LampIds[LAMPARRAY_MULTI_UPDATE_MAX];
    LAMP_COLOR Colors[LAMPARRAY_MULTI_UPDATE_MAX];
} LAMP_MULTI_UPDATE_REPORT;

typedef struct {
    UCHAR      ReportId;
    UCHAR      LampUpdateFlags;
    USHORT     LampIdStart;
    USHORT     LampIdEnd;
    LAMP_COLOR Color;
} LAMP_RANGE_UPDATE_REPORT;

typedef struct {
    UCHAR ReportId;
    UCHAR AutonomousMode;
} LAMPARRAY_CONTROL_REPORT;
#include <poppack.h>

static_assert(sizeof(LAMPARRAY_ATTRIBUTES_REPORT) == 23, "report 1 size");
static_assert(sizeof(LAMP_ATTRIBUTES_REQUEST_REPORT) == 3, "report 2 size");
static_assert(sizeof(LAMP_ATTRIBUTES_RESPONSE_REPORT) == 29, "report 3 size");
static_assert(sizeof(LAMP_MULTI_UPDATE_REPORT) == 51, "report 4 size");
static_assert(sizeof(LAMP_RANGE_UPDATE_REPORT) == 10, "report 5 size");
static_assert(sizeof(LAMPARRAY_CONTROL_REPORT) == 2, "report 6 size");
