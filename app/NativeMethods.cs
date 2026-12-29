using System.Runtime.InteropServices;

namespace McServerManager.App.Interop;

internal static partial class NativeMethods
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AppBarData
    {
        public uint Size;
        public nint Window;
        public uint CallbackMessage;
        public uint Edge;
        public Rect Bounds;
        public nint Param;
    }

    [LibraryImport("shell32.dll")]
    private static partial nuint SHAppBarMessage(uint message, ref AppBarData data);

    /// <summary>
    /// La barra de tareas si está abajo, o null. Con "ocultar automáticamente" no se descuenta del
    /// área de trabajo, así que hay que preguntar por ella.
    /// </summary>
    internal static Rect? BottomTaskbar()
    {
        const uint getTaskbarPosition = 5;
        const uint bottomEdge = 3;

        var data = new AppBarData { Size = (uint)Marshal.SizeOf<AppBarData>() };

        return SHAppBarMessage(getTaskbarPosition, ref data) != 0 && data.Edge == bottomEdge ? data.Bounds : null;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetCursorPos(out Point point);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    internal static void SetTopmost(nint window)
    {
        const nint topmost = -1;
        const uint noSizeNoMoveNoActivate = 0x0001 | 0x0002 | 0x0010;

        SetWindowPos(window, topmost, 0, 0, 0, 0, noSizeNoMoveNoActivate);
    }

    [LibraryImport("user32.dll")]
    internal static partial uint GetDoubleClickTime();

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForWindow(nint window);

    /// <summary>La escala del monitor en el que está la ventana.</summary>
    internal static double ScaleOf(nint window) => GetDpiForWindow(window) / 96.0;

    [LibraryImport("user32.dll")]
    private static partial nint MonitorFromPoint(Point point, uint flags);

    [LibraryImport("shcore.dll")]
    private static partial int GetDpiForMonitor(nint monitor, int type, out uint dpiX, out uint dpiY);

    /// <summary>La escala del monitor de ese punto: AppWindow trabaja en píxeles físicos.</summary>
    internal static double ScaleAt(Point point)
    {
        const uint nearest = 2;

        return GetDpiForMonitor(MonitorFromPoint(point, nearest), 0, out var dpi, out _) == 0 ? dpi / 96.0 : 1;
    }
}
