using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace SensorProbe;

internal static class Program
{
    private const string MetricsEventName = "AMDCPUMetricsSafeStart";

    public static void Main()
    {
        Console.OutputEncoding = Encoding.UTF8;

        var server = Process.GetProcessesByName("CPUMetricsServer").FirstOrDefault();
        Console.WriteLine($"CPUMetricsServer: {(server is null ? "未运行" : $"PID={server.Id}")}");
        Console.WriteLine($"事件 {MetricsEventName}: {TryOpenEvent(MetricsEventName)}");
        Console.WriteLine();

        DumpDirectoryMatches(@"\BaseNamedObjects", "AMD", "CPU", "Metrics", "Ryzen");
        Console.WriteLine();
        ProbeMappingCandidates(new[]
        {
            "AMDCPUMetrics",
            "AMDCPUMetricsShared",
            "AMDCPUMETRICS",
            "AMDRyzenMaster",
            "RyzenMaster",
            "CPUMetrics",
            "CPU_METRICS",
            "tagCPUMETRICSSHAREDSTRUCT"
        });
        Console.WriteLine();

        if (server is not null)
        {
            DumpProcessHandles(server.Id);
        }
    }

    private static bool TryOpenEvent(string name)
    {
        var handle = OpenEvent(EventAccessRights.Synchronize, false, name);
        if (handle == IntPtr.Zero)
        {
            return false;
        }

        CloseHandle(handle);
        return true;
    }

    private static void DumpDirectoryMatches(string path, params string[] filters)
    {
        Console.WriteLine($"枚举对象目录: {path}");

        foreach (var entry in NtDirectory.Enumerate(path))
        {
            if (!filters.Any(filter =>
                    entry.Name.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                    entry.TypeName.Contains(filter, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            Console.WriteLine($"- [{entry.TypeName}] {entry.Name}");
        }
    }

    private static void ProbeMappingCandidates(IEnumerable<string> names)
    {
        Console.WriteLine("探测共享内存候选名:");
        foreach (var name in names)
        {
            var mapping = OpenFileMapping(FileMapAccessRights.Read, false, name);
            if (mapping == IntPtr.Zero)
            {
                Console.WriteLine($"- {name}: 不存在");
                continue;
            }

            Console.WriteLine($"- {name}: 存在");
            var view = MapViewOfFile(mapping, FileMapAccessRights.Read, 0, 0, (UIntPtr)4096);
            if (view != IntPtr.Zero)
            {
                var bytes = new byte[128];
                Marshal.Copy(view, bytes, 0, bytes.Length);
                Console.WriteLine($"  {BitConverter.ToString(bytes.Take(64).ToArray())}");
                UnmapViewOfFile(view);
            }

            CloseHandle(mapping);
        }
    }

    private static void DumpProcessHandles(int pid)
    {
        Console.WriteLine($"枚举进程句柄: PID={pid}");
        foreach (var handle in NtSystemHandles.EnumerateProcessHandles(pid))
        {
            if (handle.TypeName is not ("Section" or "Event" or "Mutant" or "Semaphore"))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(handle.Name) &&
                handle.TypeName is not "Section")
            {
                continue;
            }

            Console.WriteLine(
                $"- [{handle.TypeName}] Handle=0x{handle.HandleValue:X} Access=0x{handle.GrantedAccess:X8} Name={handle.Name}");
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenEvent(EventAccessRights desiredAccess, bool inheritHandle, string name);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenFileMapping(FileMapAccessRights desiredAccess, bool inheritHandle, string name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr MapViewOfFile(
        IntPtr fileMappingObject,
        FileMapAccessRights desiredAccess,
        uint fileOffsetHigh,
        uint fileOffsetLow,
        UIntPtr numberOfBytesToMap);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnmapViewOfFile(IntPtr baseAddress);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);
}

[Flags]
internal enum EventAccessRights : uint
{
    Synchronize = 0x00100000
}

[Flags]
internal enum FileMapAccessRights : uint
{
    Read = 0x0004
}

internal static class NtDirectory
{
    private const uint DirectoryQuery = 0x0001;
    private const int NtStatusNoMoreEntries = unchecked((int)0x8000001A);

    public static IReadOnlyList<Entry> Enumerate(string path)
    {
        using var unicodePath = new UnicodeString(path);
        var attributes = new ObjectAttributes(unicodePath);
        var entries = new List<Entry>();

        var status = NtOpenDirectoryObject(out var handle, DirectoryQuery, ref attributes);
        if (status != 0 || handle == IntPtr.Zero)
        {
            Console.WriteLine($"无法打开目录 {path}: 0x{status:X8}");
            return entries;
        }

        try
        {
            var context = 0u;
            var returnLength = 0u;
            var buffer = Marshal.AllocHGlobal(8 * 1024);

            try
            {
                while (true)
                {
                    status = NtQueryDirectoryObject(
                        handle,
                        buffer,
                        8 * 1024,
                        true,
                        false,
                        ref context,
                        ref returnLength);

                    if (status == NtStatusNoMoreEntries)
                    {
                        break;
                    }

                    if (status != 0)
                    {
                        Console.WriteLine($"查询目录失败: 0x{status:X8}");
                        break;
                    }

                    var item = Marshal.PtrToStructure<ObjectDirectoryInformation>(buffer);
                    if (item.Name.Length == 0 && item.TypeName.Length == 0)
                    {
                        break;
                    }

                    entries.Add(new Entry(
                        item.Name.ToManagedString(),
                        item.TypeName.ToManagedString()));
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        finally
        {
            NativeMethods.CloseHandle(handle);
        }

        return entries;
    }

    public sealed record Entry(string Name, string TypeName);

    [DllImport("ntdll.dll")]
    private static extern int NtOpenDirectoryObject(
        out IntPtr directoryHandle,
        uint desiredAccess,
        ref ObjectAttributes objectAttributes);

    [DllImport("ntdll.dll")]
    private static extern int NtQueryDirectoryObject(
        IntPtr directoryHandle,
        IntPtr buffer,
        uint length,
        [MarshalAs(UnmanagedType.Bool)] bool returnSingleEntry,
        [MarshalAs(UnmanagedType.Bool)] bool restartScan,
        ref uint context,
        ref uint returnLength);

    [StructLayout(LayoutKind.Sequential)]
    private struct ObjectAttributes
    {
        public int Length;
        public IntPtr RootDirectory;
        public IntPtr ObjectName;
        public uint Attributes;
        public IntPtr SecurityDescriptor;
        public IntPtr SecurityQualityOfService;

        public ObjectAttributes(UnicodeString name)
        {
            Length = Marshal.SizeOf<ObjectAttributes>();
            RootDirectory = IntPtr.Zero;
            ObjectName = name.Pointer;
            Attributes = 0x40;
            SecurityDescriptor = IntPtr.Zero;
            SecurityQualityOfService = IntPtr.Zero;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ObjectDirectoryInformation
    {
        public NativeUnicodeString Name;
        public NativeUnicodeString TypeName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeUnicodeString
    {
        public ushort Length;
        public ushort MaximumLength;
        public IntPtr Buffer;

        public string ToManagedString()
        {
            return Buffer == IntPtr.Zero || Length == 0
                ? string.Empty
                : Marshal.PtrToStringUni(Buffer, Length / 2) ?? string.Empty;
        }
    }

    private sealed class UnicodeString : IDisposable
    {
        public IntPtr Pointer { get; }
        private readonly IntPtr _stringBuffer;

        public UnicodeString(string value)
        {
            _stringBuffer = Marshal.StringToHGlobalUni(value);
            var native = new NativeUnicodeString
            {
                Length = (ushort)(value.Length * 2),
                MaximumLength = (ushort)((value.Length + 1) * 2),
                Buffer = _stringBuffer
            };

            Pointer = Marshal.AllocHGlobal(Marshal.SizeOf<NativeUnicodeString>());
            Marshal.StructureToPtr(native, Pointer, false);
        }

        public void Dispose()
        {
            Marshal.FreeHGlobal(_stringBuffer);
            Marshal.FreeHGlobal(Pointer);
        }
    }
}

internal static class NativeMethods
{
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern IntPtr OpenProcess(uint desiredAccess, bool inheritHandle, int processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DuplicateHandle(
        IntPtr sourceProcessHandle,
        IntPtr sourceHandle,
        IntPtr targetProcessHandle,
        out IntPtr targetHandle,
        uint desiredAccess,
        bool inheritHandle,
        uint options);

    public static readonly IntPtr CurrentProcess = new(-1);
}

internal static class NtSystemHandles
{
    private const int SystemExtendedHandleInformation = 64;
    private const int ObjectNameInformation = 1;
    private const int ObjectTypeInformation = 2;
    private const uint ProcessDupHandle = 0x0040;
    private const uint DuplicateSameAccess = 0x00000002;
    private const int StatusInfoLengthMismatch = unchecked((int)0xC0000004);

    public static IReadOnlyList<HandleEntry> EnumerateProcessHandles(int pid)
    {
        var processHandle = NativeMethods.OpenProcess(ProcessDupHandle, false, pid);
        if (processHandle == IntPtr.Zero)
        {
            Console.WriteLine($"无法打开进程 {pid}: {Marshal.GetLastWin32Error()}");
            return [];
        }

        try
        {
            var bufferLength = 0x100000;
            IntPtr buffer = IntPtr.Zero;

            try
            {
                while (true)
                {
                    buffer = Marshal.AllocHGlobal(bufferLength);
                    var status = NtQuerySystemInformation(
                        SystemExtendedHandleInformation,
                        buffer,
                        bufferLength,
                        out var returnLength);

                    if (status == 0)
                    {
                        break;
                    }

                    Marshal.FreeHGlobal(buffer);
                    buffer = IntPtr.Zero;

                    if (status != StatusInfoLengthMismatch)
                    {
                        Console.WriteLine($"NtQuerySystemInformation 失败: 0x{status:X8}");
                        return [];
                    }

                    bufferLength = Math.Max(bufferLength * 2, returnLength.ToInt32() + 0x10000);
                }

                var handleCount = Marshal.ReadIntPtr(buffer).ToInt64();
                var offset = IntPtr.Size * 2;
                var entrySize = Marshal.SizeOf<SystemHandleTableEntryInfoEx>();
                var results = new List<HandleEntry>();

                for (long index = 0; index < handleCount; index++)
                {
                    var entryPtr = buffer + offset + (int)(index * entrySize);
                    var entry = Marshal.PtrToStructure<SystemHandleTableEntryInfoEx>(entryPtr);
                    if (entry.UniqueProcessId.ToInt64() != pid)
                    {
                        continue;
                    }

                    if (!NativeMethods.DuplicateHandle(
                            processHandle,
                            entry.HandleValue,
                            NativeMethods.CurrentProcess,
                            out var duplicatedHandle,
                            0,
                            false,
                            DuplicateSameAccess))
                    {
                        continue;
                    }

                    try
                    {
                        var typeName = QueryObjectTypeName(duplicatedHandle);
                        var name = QueryObjectName(duplicatedHandle);
                        results.Add(new HandleEntry(
                            entry.HandleValue.ToInt64(),
                            entry.GrantedAccess,
                            typeName,
                            name));
                    }
                    finally
                    {
                        NativeMethods.CloseHandle(duplicatedHandle);
                    }
                }

                return results;
            }
            finally
            {
                if (buffer != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
        }
        finally
        {
            NativeMethods.CloseHandle(processHandle);
        }
    }

    private static string QueryObjectTypeName(IntPtr handle)
    {
        return QueryUnicodeString(handle, ObjectTypeInformation);
    }

    private static string QueryObjectName(IntPtr handle)
    {
        return QueryUnicodeString(handle, ObjectNameInformation);
    }

    private static string QueryUnicodeString(IntPtr handle, int infoClass)
    {
        var length = 0x1000;
        var buffer = Marshal.AllocHGlobal(length);
        try
        {
            var status = NtQueryObject(handle, infoClass, buffer, length, out var returnLength);
            if (status == StatusInfoLengthMismatch)
            {
                Marshal.FreeHGlobal(buffer);
                length = returnLength.ToInt32() + 2;
                buffer = Marshal.AllocHGlobal(length);
                status = NtQueryObject(handle, infoClass, buffer, length, out returnLength);
            }

            if (status != 0)
            {
                return string.Empty;
            }

            var unicode = Marshal.PtrToStructure<UnicodeStringNative>(buffer);
            return unicode.Buffer == IntPtr.Zero || unicode.Length == 0
                ? string.Empty
                : Marshal.PtrToStringUni(unicode.Buffer, unicode.Length / 2) ?? string.Empty;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    [DllImport("ntdll.dll")]
    private static extern int NtQuerySystemInformation(
        int systemInformationClass,
        IntPtr systemInformation,
        int systemInformationLength,
        out IntPtr returnLength);

    [DllImport("ntdll.dll")]
    private static extern int NtQueryObject(
        IntPtr handle,
        int objectInformationClass,
        IntPtr objectInformation,
        int objectInformationLength,
        out IntPtr returnLength);

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemHandleTableEntryInfoEx
    {
        public IntPtr Object;
        public IntPtr UniqueProcessId;
        public IntPtr HandleValue;
        public uint GrantedAccess;
        public ushort CreatorBackTraceIndex;
        public ushort ObjectTypeIndex;
        public uint HandleAttributes;
        public uint Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct UnicodeStringNative
    {
        public ushort Length;
        public ushort MaximumLength;
        public IntPtr Buffer;
    }

    public sealed record HandleEntry(long HandleValue, uint GrantedAccess, string TypeName, string Name);
}
