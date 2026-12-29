using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Microsoft.Win32.SafeHandles;

namespace McServerManager.Core;

/// <summary>Las llamadas a Windows para saber quién usa un fichero y escribir en otra consola.</summary>
internal static class ProcessInterop
{
    #region Restart Manager

    private const int ErrorMoreData = 234;

    [StructLayout(LayoutKind.Sequential)]
    private struct UniqueProcess
    {
        public int ProcessId;
        public FILETIME StartTime;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessInfo
    {
        public UniqueProcess Process;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string ApplicationName;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string ServiceName;

        public int ApplicationType;
        public uint Status;
        public uint SessionId;

        [MarshalAs(UnmanagedType.Bool)]
        public bool Restartable;
    }

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    private static extern int RmStartSession(out uint session, int flags, char[] key);

    [DllImport("rstrtmgr.dll")]
    private static extern int RmEndSession(uint session);

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    private static extern int RmRegisterResources(
        uint session, uint files, string[] fileNames, uint applications, nint applicationList, uint services, nint serviceNames);

    [DllImport("rstrtmgr.dll")]
    private static extern int RmGetList(
        uint session, out uint needed, ref uint count, [In, Out] ProcessInfo[]? processes, ref uint rebootReasons);

    /// <summary>Los ids de los procesos Java que tienen abierto alguno de los ficheros.</summary>
    public static IReadOnlyList<int> JavaProcessesUsing(string[] files)
    {
        if (files.Length == 0 || RmStartSession(out var session, 0, new char[33]) != 0)
            return [];

        try
        {
            if (RmRegisterResources(session, (uint)files.Length, files, 0, 0, 0, 0) != 0)
                return [];

            var reasons = 0u;
            var count = 0u;

            if (RmGetList(session, out var needed, ref count, null, ref reasons) != ErrorMoreData)
                return [];

            var processes = new ProcessInfo[needed];
            count = needed;

            if (RmGetList(session, out _, ref count, processes, ref reasons) != 0)
                return [];

            return processes.Take((int)count)
                .Select(info => info.Process.ProcessId)
                .Where(IsJava)
                .ToList();
        }
        finally
        {
            RmEndSession(session);
        }
    }

    private static bool IsJava(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return process.ProcessName.StartsWith("java", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            // Ha terminado entre tanto.
            return false;
        }
    }

    #endregion

    #region Console input

    private const uint GenericReadWrite = 0xC0000000;
    private const uint ShareReadWrite = 3;
    private const uint OpenExisting = 3;
    private const ushort KeyEvent = 1;
    private const uint AttachParent = 0xFFFFFFFF;

    [StructLayout(LayoutKind.Explicit, CharSet = CharSet.Unicode)]
    private struct InputRecord
    {
        [FieldOffset(0)] public ushort EventType;
        [FieldOffset(4)] public int KeyDown;
        [FieldOffset(8)] public ushort RepeatCount;
        [FieldOffset(10)] public ushort VirtualKeyCode;
        [FieldOffset(12)] public ushort VirtualScanCode;
        [FieldOffset(14)] public char Character;
        [FieldOffset(16)] public uint ControlKeyState;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FreeConsole();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(uint processId);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFileW(
        string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool WriteConsoleInputW(SafeFileHandle input, InputRecord[] records, uint count, out uint written);

    [DllImport("kernel32.dll")]
    private static extern nint GetStdHandle(int handle);

    [DllImport("kernel32.dll")]
    private static extern bool SetStdHandle(int handle, nint value);

    // Entrada, salida y errores.
    private static readonly int[] StandardHandles = [-10, -11, -12];

    /// <summary>
    /// Teclea una línea en la consola de otro proceso. Un proceso solo puede estar en una consola:
    /// deja la suya, escribe y vuelve a ella.
    /// </summary>
    public static void TypeLine(int processId, string line)
    {
        var own = StandardHandles.Select(GetStdHandle).ToArray();

        FreeConsole();

        try
        {
            if (!AttachConsole((uint)processId))
                throw new Win32Exception(Marshal.GetLastPInvokeError());

            using var input = CreateFileW("CONIN$", GenericReadWrite, ShareReadWrite, 0, OpenExisting, 0, 0);

            // Se borra lo que hubiera a medio escribir (Escape) antes del comando.
            var records = ("\u001b" + line + "\r").SelectMany(KeyPress).ToArray();

            if (input.IsInvalid || !WriteConsoleInputW(input, records, (uint)records.Length, out _))
                throw new Win32Exception(Marshal.GetLastPInvokeError());

            FreeConsole();
        }
        finally
        {
            AttachConsole(AttachParent);

            for (var i = 0; i < StandardHandles.Length; i++)
                SetStdHandle(StandardHandles[i], own[i]);
        }
    }

    private static IEnumerable<InputRecord> KeyPress(char character)
    {
        var key = character switch { '\r' => (ushort)0x0D, '\u001b' => (ushort)0x1B, _ => (ushort)0 };

        foreach (var down in new[] { 1, 0 })
        {
            yield return new InputRecord
            {
                EventType = KeyEvent,
                KeyDown = down,
                RepeatCount = 1,
                VirtualKeyCode = key,
                Character = character
            };
        }
    }

    #endregion
}
