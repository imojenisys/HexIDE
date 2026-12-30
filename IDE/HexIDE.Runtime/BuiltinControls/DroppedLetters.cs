using System;
using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace HexIDE.Runtime.BuiltinControls;

/// <summary>
/// Keeps Avalonia from dropping the letter of a key on Windows. When the focus goes to another text box, as by SetFocus in KeyDown, Avalonia resets the input method in a job of its
/// own, and that tells the window to ignore the next character, whether anything is being composed or not (Imm32InputMethod.Reset, line 138 in 12.1.6). If the job runs
/// between the key and its letter, the letter is gone: up to seven of sixty in a program whose KeyDown sends the focus on (measured with real keys, sw83, #9058). A WM_SYSKEYUP
/// without a key takes the ignoring back and does nothing else. Avalonia 12.2 takes a key's letter out of the queue together with the key, so this can go with the move to it: a plain
/// program lost 30 letters of 540 with 12.1.6 and none with 12.2.2.
/// </summary>
/// <remarks>Only a program's forms are watched. HexIDE's own windows stay as Avalonia has them.</remarks>
internal static partial class DroppedLetters
{
    private const uint KeyDown = 0x100, KeyUp = 0x101, Character = 0x102, SystemKeyDown = 0x104, SystemKeyUp = 0x105;
    private const uint StartComposition = 0x10D, EndComposition = 0x10E, Composition = 0x10F;
    // The key is an input method's, and so is what it makes of it.
    private const int ProcessedByInputMethod = 0xE5;

    // The last key that came to one of the windows, until it's released.
    private static bool ownKey;
    // Its KeyDown as Avalonia raised it. Whoever handled that wants no letter.
    private static bool expected;
    private static KeyEventArgs? raised;

    /// <summary>Whether the text that's arriving has another one of the same key behind it. Windows sends two for a dead key and a letter that it doesn't go with, as
    /// <c>'</c> and then <c>x</c>, and both have been waiting since the letter was pressed.</summary>
    internal static bool AnotherFollows { get; set; }

    /// <summary>Has a window's messages seen. Tests count what it's called for.</summary>
    internal static Action<TopLevel> Hook { get; set; } = window =>
    {
        if (OperatingSystem.IsWindows())
            Win32Properties.AddWndProcHookCallback(window, Seen);
    };

    /// <summary>A form is being made. Its window is there from now on, however often it's hidden and shown.</summary>
    internal static void Watch(VBFormRuntime form) => Hook(form);

    internal static void Attach()
    {
        if (!OperatingSystem.IsWindows())
            return;
        InputElement.KeyDownEvent.AddClassHandler<TopLevel>((_, e) =>
        {
            if (!expected)
                return;
            expected = false;
            raised = e;
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private static nint Seen(nint window, uint message, nint first, nint second, ref bool handled)
    {
        switch (message)
        {
            case KeyDown or SystemKeyDown:
                (ownKey, expected, raised, AnotherFollows) = (message == KeyDown && first != ProcessedByInputMethod, true, null, false);
                break;
            case KeyUp or SystemKeyUp when first != 0:
                ownKey = false;
                break;
            // The characters that follow are what was composed. Avalonia has them already, and would write them twice.
            case StartComposition or EndComposition or Composition:
                ownKey = false;
                break;
            case Character:
                // One that somebody else has posted has another scan code.
                AnotherFollows = ownKey && PeekMessage(out var next, window, Character, Character, LeaveItThere) && ScanCode(next.Second) == ScanCode(second);
                if (Belongs(first, ownKey, raised?.Handled == true))
                    SendMessage(window, SystemKeyUp, 0, 0);
                break;
        }
        return 0;
    }

    /// <summary>Whether a character is the letter of a key that nobody has handled, and so has to arrive.</summary>
    internal static bool Belongs(nint character, bool ownKey, bool handled) => character >= ' ' && ownKey && !handled;

    private static nint ScanCode(nint keyData) => keyData >> 16 & 0xFF;

    // Without yielding to another thread. A filter for posted messages passes over the letters of a key.
    private const uint LeaveItThere = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Window;
        public uint Kind;
        public nint First, Second;
        public uint Time;
        public int X, Y;
    }

    [LibraryImport("user32.dll", EntryPoint = "PeekMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PeekMessage(out Message message, nint window, uint from, uint to, uint what);

    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    private static partial nint SendMessage(nint window, uint message, nint first, nint second);
}
