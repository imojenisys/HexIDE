using System;
using System.Runtime.InteropServices;
using Avalonia.Controls;

namespace HexIDE.Runtime.AvaloniaInterop;

/// <summary>Native top-level stacking without activation for Form.ZOrder (#9378).</summary>
internal static partial class FormWindowStacking
{
    private const nint HwndTop = 0;
    private const nint HwndBottom = 1;
    private const uint NoSize = 0x0001;
    private const uint NoMove = 0x0002;
    private const uint NoActivate = 0x0010;

    internal static void SendToBack(Window window)
    {
        if (OperatingSystem.IsWindows() && window.TryGetPlatformHandle() is { HandleDescriptor: "HWND", Handle: not 0 } handle)
            SetWindowPos(handle.Handle, HwndBottom, 0, 0, 0, 0, NoSize | NoMove | NoActivate);
    }

    internal static void BringToFront(Window window)
    {
        if (window.TryGetPlatformHandle() is not { Handle: not 0 } handle)
            return;
        if (OperatingSystem.IsWindows() && handle.HandleDescriptor == "HWND")
            SetWindowPos(handle.Handle, HwndTop, 0, 0, 0, 0, NoSize | NoMove | NoActivate);
        else if (OperatingSystem.IsMacOS() && handle.HandleDescriptor == "NSWindow")
            SendMessage(handle.Handle, RegisterSelector("orderFront:"), 0);
        else if (OperatingSystem.IsLinux() && handle.HandleDescriptor == "XID")
        {
            var display = XOpenDisplay(0);
            if (display == 0)
                return;
            try
            {
                XRaiseWindow(display, handle.Handle);
                XFlush(display);
            }
            finally { XCloseDisplay(display); }
        }
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [LibraryImport("/usr/lib/libobjc.A.dylib", EntryPoint = "sel_registerName", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint RegisterSelector(string name);

    [LibraryImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static partial void SendMessage(nint window, nint selector, nint sender);

    [LibraryImport("libX11.so.6")]
    private static partial nint XOpenDisplay(nint name);

    [LibraryImport("libX11.so.6")]
    private static partial int XRaiseWindow(nint display, nint window);

    [LibraryImport("libX11.so.6")]
    private static partial int XFlush(nint display);

    [LibraryImport("libX11.so.6")]
    private static partial int XCloseDisplay(nint display);
}
