using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using static Gmmk3.Hid.NativeMethods;

namespace Gmmk3.Hid;

/// <summary>Chip information returned by the WB32 ROM bootloader (GET_INFO, id 0).</summary>
public sealed record Wb32ChipInfo(byte BootloaderVersion, uint ChipId, uint FlashSize, uint SramSize)
{
    /// <summary>Same plausibility check as Westberry's wb32-dfu-updater.</summary>
    public bool IsWb32 => (ChipId & 0x3FFF) == 0x2980;
}

public sealed class Wb32ReadProtectedException : Exception
{
    public Wb32ReadProtectedException() : base("The chip is read protected (status 0x1A).") { }
}

/// <summary>
/// Access to the WB32 ROM bootloader ("WB Device in DFU Mode", USB 342D:DFA0) via WinUSB.
/// Protocol from Westberry's wb32-dfu-updater (Apache-2.0): bulk OUT 0x01 = command, bulk IN 0x81 = reply
/// [?, status, data...]. The public methods only send GET_INFO (0x01) and READ (0x72). Erase and write exist only in
/// <see cref="Wb32AppWriter"/> (app area only, see there). Reset (0x83) and go (0x9B) are never sent.
/// </summary>
public sealed class Wb32DfuDevice : IDisposable
{
    public const ushort VendorId = 0x342D;
    public const ushort ProductId = 0xDFA0;
    public const uint FlashBase = 0x08000000;
    public const int MaxReadChunk = 256;

    /// <summary>DeviceInterfaceGUID set by helper-scripts/recovery/Wb32DfuWinUsb.inf.</summary>
    public static readonly Guid InterfaceGuid = new("4F3C2B1A-8D7E-4A6B-9C5D-2E1F0A9B8C7D");

    private const byte CmdGetInfo = 0x01;
    private const byte CmdRead = 0x72;
    private const byte StatusSuccess = 0x00;
    private const byte StatusReadProtect = 0x1A;
    private const byte PipeOut = 0x01;
    private const byte PipeIn = 0x81;

    private readonly SafeFileHandle _file;
    private IntPtr _winUsb;

    public string Manufacturer { get; }
    public string Product { get; }

    private Wb32DfuDevice(SafeFileHandle file, IntPtr winUsb, string manufacturer, string product)
    {
        _file = file; _winUsb = winUsb; Manufacturer = manufacturer; Product = product;
    }

    /// <summary>Device paths of the WinUSB interface (empty if the keyboard is not in DFU mode or WinUSB is not bound).</summary>
    public static IReadOnlyList<string> FindPaths()
    {
        var result = new List<string>();
        Guid guid = InterfaceGuid;
        IntPtr set = SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
        if (set == new IntPtr(-1)) return result;
        try
        {
            for (int index = 0; ; index++)
            {
                var data = new SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf<SP_DEVICE_INTERFACE_DATA>() };
                if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, index, ref data)) break;
                string? path = HidEnumerator.GetDevicePath(set, ref data);
                if (path != null) result.Add(path);
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return result;
    }

    /// <summary>Opens the device and verifies VID/PID and the strings the bootloader reports.</summary>
    public static Wb32DfuDevice Open(string path)
    {
        SafeFileHandle file = CreateFile(path, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE,
            IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_OVERLAPPED, IntPtr.Zero);
        if (file.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error(), $"CreateFile failed: {path}");
        if (!WinUsb_Initialize(file, out IntPtr winUsb))
        {
            int error = Marshal.GetLastWin32Error();
            file.Dispose();
            throw new Win32Exception(error, "WinUsb_Initialize failed");
        }
        try
        {
            byte[] dd = GetDescriptor(winUsb, 1, 0, 0, 18);
            ushort vid = BitConverter.ToUInt16(dd, 8), pid = BitConverter.ToUInt16(dd, 10);
            if (vid != VendorId || pid != ProductId) throw new InvalidOperationException($"Wrong device {vid:X4}:{pid:X4}");
            string manufacturer = GetString(winUsb, dd[14]), product = GetString(winUsb, dd[15]);
            if (manufacturer != "Westberry Tech." || product != "WB Device in DFU Mode")
                throw new InvalidOperationException($"Unexpected identification: '{manufacturer}' / '{product}'");
            uint timeout = 2000;
            WinUsb_SetPipePolicy(winUsb, PipeOut, PIPE_TRANSFER_TIMEOUT, 4, ref timeout);
            WinUsb_SetPipePolicy(winUsb, PipeIn, PIPE_TRANSFER_TIMEOUT, 4, ref timeout);
            return new Wb32DfuDevice(file, winUsb, manufacturer, product);
        }
        catch
        {
            WinUsb_Free(winUsb);
            file.Dispose();
            throw;
        }
    }

    public Wb32ChipInfo GetInfo()
    {
        byte[] reply = Transact(new byte[] { CmdGetInfo, 0x00 }, 64, out int length);
        if (length < 3 || reply[1] != StatusSuccess) throw new IOException($"GET_INFO: status 0x{reply[1]:X2}, {length} bytes");
        int dataLength = Math.Min(reply[2], length - 3);
        if (dataLength < 13) throw new IOException($"GET_INFO: only {dataLength} data bytes");
        return new Wb32ChipInfo(reply[3], BitConverter.ToUInt32(reply, 4), BitConverter.ToUInt32(reply, 8), BitConverter.ToUInt32(reply, 12));
    }

    /// <summary>Reads up to 256 bytes. Throws <see cref="Wb32ReadProtectedException"/> on status 0x1A (nothing is changed).</summary>
    public byte[] Read(uint address, int count)
    {
        if (count < 1 || count > MaxReadChunk) throw new ArgumentOutOfRangeException(nameof(count));
        if (address < FlashBase) throw new ArgumentOutOfRangeException(nameof(address));
        var command = new byte[10];
        command[0] = CmdRead;
        BitConverter.GetBytes(address).CopyTo(command, 4);
        BitConverter.GetBytes((ushort)count).CopyTo(command, 8);
        byte[] reply = Transact(command, MaxReadChunk + 64, out int length);
        if (length >= 2 && reply[1] == StatusReadProtect) throw new Wb32ReadProtectedException();
        if (length < 2 || reply[1] != StatusSuccess) throw new IOException($"READ 0x{address:X8}: status 0x{(length >= 2 ? reply[1] : 0xFF):X2}, {length} bytes");
        if (length < 2 + count) throw new IOException($"READ 0x{address:X8}: answer has only {length} bytes");
        return reply.AsSpan(2, count).ToArray();
    }

    /// <summary>Writer for the app area (see its safety rules).</summary>
    public Wb32AppWriter CreateAppWriter(uint flashSize) => new((command, capacity) =>
    {
        byte[] reply = Transact(command, capacity, out int length);
        return reply.AsSpan(0, length).ToArray();
    }, flashSize);

    private byte[] Transact(byte[] command, int replyCapacity, out int replyLength)
    {
        if (!WinUsb_WritePipe(_winUsb, PipeOut, command, command.Length, out int written, IntPtr.Zero) || written != command.Length)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "WinUsb_WritePipe failed");
        var reply = new byte[replyCapacity];
        if (!WinUsb_ReadPipe(_winUsb, PipeIn, reply, reply.Length, out replyLength, IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "WinUsb_ReadPipe failed");
        return reply;
    }

    private static byte[] GetDescriptor(IntPtr winUsb, byte type, byte index, ushort language, int length)
    {
        var buffer = new byte[length];
        if (!WinUsb_GetDescriptor(winUsb, type, index, language, buffer, buffer.Length, out int got) || got < 2)
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"Cannot read descriptor {type}/{index}");
        return buffer.AsSpan(0, got).ToArray();
    }

    private static string GetString(IntPtr winUsb, byte index)
    {
        if (index == 0) return "";
        byte[] d = GetDescriptor(winUsb, 3, index, 0x0409, 255);
        return System.Text.Encoding.Unicode.GetString(d, 2, Math.Max(0, d[0] - 2));
    }

    public void Dispose()
    {
        if (_winUsb != IntPtr.Zero) { WinUsb_Free(_winUsb); _winUsb = IntPtr.Zero; }
        _file.Dispose();
    }

    private const uint FILE_FLAG_OVERLAPPED = 0x40000000;
    private const uint PIPE_TRANSFER_TIMEOUT = 0x03;

    [DllImport("winusb.dll", SetLastError = true)]
    private static extern bool WinUsb_Initialize(SafeFileHandle deviceHandle, out IntPtr interfaceHandle);

    [DllImport("winusb.dll", SetLastError = true)]
    private static extern bool WinUsb_Free(IntPtr interfaceHandle);

    [DllImport("winusb.dll", SetLastError = true)]
    private static extern bool WinUsb_GetDescriptor(IntPtr interfaceHandle, byte descriptorType, byte index, ushort languageId,
        byte[] buffer, int bufferLength, out int lengthTransferred);

    [DllImport("winusb.dll", SetLastError = true)]
    private static extern bool WinUsb_SetPipePolicy(IntPtr interfaceHandle, byte pipeId, uint policyType, uint valueLength, ref uint value);

    [DllImport("winusb.dll", SetLastError = true)]
    private static extern bool WinUsb_WritePipe(IntPtr interfaceHandle, byte pipeId, byte[] buffer, int bufferLength,
        out int lengthTransferred, IntPtr overlapped);

    [DllImport("winusb.dll", SetLastError = true)]
    private static extern bool WinUsb_ReadPipe(IntPtr interfaceHandle, byte pipeId, byte[] buffer, int bufferLength,
        out int lengthTransferred, IntPtr overlapped);
}
