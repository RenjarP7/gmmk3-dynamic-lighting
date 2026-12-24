using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using static Gmmk3.Hid.NativeMethods;

namespace Gmmk3.Hid;

/// <summary>Description of one HID top-level collection (one Windows HID device interface).</summary>
public sealed record HidDeviceInfo(
    string Path,
    ushort VendorId,
    ushort ProductId,
    ushort VersionNumber,
    ushort UsagePage,
    ushort Usage,
    ushort InputReportLength,
    ushort OutputReportLength,
    ushort FeatureReportLength,
    string? Product)
{
    public override string ToString() =>
        $"{VendorId:X4}:{ProductId:X4} rev {VersionNumber:X4}  UsagePage 0x{UsagePage:X4} Usage 0x{Usage:X4}  " +
        $"In {InputReportLength} / Out {OutputReportLength} / Feature {FeatureReportLength}  {Product}\n    {Path}";
}

public static class HidEnumerator
{
    /// <summary>
    /// Enumerates all present HID collections. Devices are opened with access 0 (query only),
    /// which never sends anything to the device.
    /// </summary>
    public static IReadOnlyList<HidDeviceInfo> Enumerate(ushort? vendorId = null, ushort? productId = null)
    {
        var result = new List<HidDeviceInfo>();
        HidD_GetHidGuid(out Guid hidGuid);
        IntPtr set = SetupDiGetClassDevs(ref hidGuid, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
        if (set == new IntPtr(-1)) throw new Win32Exception();
        try
        {
            for (int index = 0; ; index++)
            {
                var data = new SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf<SP_DEVICE_INTERFACE_DATA>() };
                if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hidGuid, index, ref data)) break;

                string? path = GetDevicePath(set, ref data);
                if (path is null) continue;

                using SafeFileHandle handle = CreateFile(path, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                if (handle.IsInvalid) continue;

                var attributes = new HIDD_ATTRIBUTES { Size = Marshal.SizeOf<HIDD_ATTRIBUTES>() };
                if (!HidD_GetAttributes(handle, ref attributes)) continue;
                if (vendorId is not null && attributes.VendorID != vendorId) continue;
                if (productId is not null && attributes.ProductID != productId) continue;

                HIDP_CAPS caps = default;
                if (HidD_GetPreparsedData(handle, out IntPtr preparsed))
                {
                    try { HidP_GetCaps(preparsed, out caps); }
                    finally { HidD_FreePreparsedData(preparsed); }
                }

                var product = new char[128];
                string? productString = HidD_GetProductString(handle, product, product.Length * 2)
                    ? new string(product).TrimEnd('\0')
                    : null;

                result.Add(new HidDeviceInfo(path, attributes.VendorID, attributes.ProductID, attributes.VersionNumber,
                    caps.UsagePage, caps.Usage, caps.InputReportByteLength, caps.OutputReportByteLength,
                    caps.FeatureReportByteLength, productString));
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(set);
        }
        return result;
    }

    internal static string? GetDevicePath(IntPtr set, ref SP_DEVICE_INTERFACE_DATA data)
    {
        SetupDiGetDeviceInterfaceDetail(set, ref data, IntPtr.Zero, 0, out int size, IntPtr.Zero);
        if (size <= 0) return null;
        IntPtr buffer = Marshal.AllocHGlobal(size);
        try
        {
            // SP_DEVICE_INTERFACE_DETAIL_DATA_W.cbSize: 8 on x64, 6 on x86
            Marshal.WriteInt32(buffer, IntPtr.Size == 8 ? 8 : 6);
            if (!SetupDiGetDeviceInterfaceDetail(set, ref data, buffer, size, out _, IntPtr.Zero)) return null;
            return Marshal.PtrToStringUni(buffer + 4);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }
}

/// <summary>An opened HID collection that supports feature reports.</summary>
public sealed class HidFeatureDevice : IDisposable
{
    private readonly SafeFileHandle _handle;

    public HidDeviceInfo Info { get; }

    private HidFeatureDevice(HidDeviceInfo info, SafeFileHandle handle)
    {
        Info = info;
        _handle = handle;
    }

    public static HidFeatureDevice Open(HidDeviceInfo info)
    {
        SafeFileHandle handle = CreateFile(info.Path, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE,
            IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
        if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error(), $"CreateFile failed for {info.Path}");
        return new HidFeatureDevice(info, handle);
    }

    /// <summary>Sends a feature report. <paramref name="report"/>[0] must be the report ID; the buffer is padded to the collection's feature length.</summary>
    public void SetFeature(ReadOnlySpan<byte> report)
    {
        byte[] buffer = new byte[Info.FeatureReportLength];
        if (report.Length > buffer.Length) throw new ArgumentException($"Report is {report.Length} bytes, device accepts {buffer.Length}.");
        report.CopyTo(buffer);
        if (!HidD_SetFeature(_handle, buffer, buffer.Length))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "HidD_SetFeature failed");
    }

    /// <summary>Reads a feature report (read-only operation on the device).</summary>
    public byte[] GetFeature(byte reportId)
    {
        byte[] buffer = new byte[Info.FeatureReportLength];
        buffer[0] = reportId;
        if (!HidD_GetFeature(_handle, buffer, buffer.Length))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "HidD_GetFeature failed");
        return buffer;
    }

    public void Dispose() => _handle.Dispose();
}
