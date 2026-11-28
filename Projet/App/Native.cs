using System;
using System.Runtime.InteropServices;
using System.Text;

namespace DeclicEmoji
{
    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)] internal struct Rect { internal int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] internal struct GuiInfo
        {
            internal int Size, Flags;
            internal IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret;
            internal Rect CaretRect;
        }
        [StructLayout(LayoutKind.Sequential)] private struct MouseInput
        {
            internal int X, Y;
            internal uint Data, Flags, Time;
            internal IntPtr Extra;
        }
        [StructLayout(LayoutKind.Sequential)] private struct KeyboardInput
        {
            internal ushort Key, Scan;
            internal uint Flags, Time;
            internal IntPtr Extra;
        }
        [StructLayout(LayoutKind.Explicit)] private struct InputData
        {
            [FieldOffset(0)] internal KeyboardInput Keyboard;
            [FieldOffset(0)] internal MouseInput Mouse;
        }
        [StructLayout(LayoutKind.Sequential)] private struct Input
        {
            internal uint Type;
            internal InputData Data;
        }
        internal delegate void WinEvent(IntPtr hook, uint evt, IntPtr hwnd, int obj, int child, uint thread, uint time);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern bool IsWindowEnabled(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint process);
        [DllImport("user32.dll")] internal static extern bool GetGUIThreadInfo(uint thread, ref GuiInfo info);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int size);
        [DllImport("user32.dll", EntryPoint="GetWindowLongW")] internal static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        private static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint message, IntPtr wParam, string text, uint flags, uint timeout, out IntPtr result);
        [DllImport("user32.dll", SetLastError=true)] private static extern uint SendInput(uint count, Input[] inputs, int size);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] internal static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEvent proc, uint process, uint thread, uint flags);
        [DllImport("user32.dll")] internal static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr window, int id);
        [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        internal static string ClassName(IntPtr hwnd)
        {
            var buffer = new StringBuilder(256);
            GetClassName(hwnd, buffer, buffer.Capacity);
            return buffer.ToString();
        }
        internal static IntPtr FocusedChild(uint thread)
        {
            var info = new GuiInfo { Size = Marshal.SizeOf(typeof(GuiInfo)) };
            return thread != 0 && GetGUIThreadInfo(thread, ref info) ? info.Focus : IntPtr.Zero;
        }
        internal static bool IsNativeEditor(IntPtr hwnd)
        {
            string name = ClassName(hwnd);
            return name.Equals("Edit", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("RichEdit", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("WindowsForms10.EDIT.", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("WindowsForms10.RichEdit", StringComparison.OrdinalIgnoreCase);
        }
        internal static bool CanWriteNative(IntPtr hwnd)
        {
            const int readOnlyOrPassword = 0x800 | 0x20;
            return IsWindowEnabled(hwnd) && (GetWindowLong(hwnd, -16) & readOnlyOrPassword) == 0;
        }
        internal static bool ReplaceSelection(IntPtr hwnd, string text)
        {
            IntPtr ignored;
            return SendMessageTimeout(hwnd, 0x00C2, new IntPtr(1), text, 0x0002 | 0x0020, 350, out ignored) != IntPtr.Zero;
        }
        internal static bool ModifiersDown()
        {
            return GetAsyncKeyState(0x10) < 0 || GetAsyncKeyState(0x11) < 0 || GetAsyncKeyState(0x12) < 0 ||
                GetAsyncKeyState(0x5B) < 0 || GetAsyncKeyState(0x5C) < 0;
        }
        internal static bool TypeUnicode(string text)
        {
            var inputs = new Input[text.Length * 2];
            for (int i = 0; i < text.Length; i++)
            {
                var stroke = new KeyboardInput { Scan = text[i], Flags = 4 };
                inputs[2*i] = new Input { Type = 1, Data = new InputData { Keyboard = stroke } };
                stroke.Flags |= 2;
                inputs[2*i+1] = new Input { Type = 1, Data = new InputData { Keyboard = stroke } };
            }
            return SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Input))) == inputs.Length;
        }
        internal static bool PasteClipboard()
        {
            if (ModifiersDown()) return false;
            var keys = new Input[4];
            keys[0] = new Input { Type = 1, Data = new InputData { Keyboard = new KeyboardInput { Key = 0x11 } } };
            keys[1] = new Input { Type = 1, Data = new InputData { Keyboard = new KeyboardInput { Key = 0x56 } } };
            keys[2] = new Input { Type = 1, Data = new InputData { Keyboard = new KeyboardInput { Key = 0x56, Flags = 2 } } };
            keys[3] = new Input { Type = 1, Data = new InputData { Keyboard = new KeyboardInput { Key = 0x11, Flags = 2 } } };
            return SendInput(4, keys, Marshal.SizeOf(typeof(Input))) == 4;
        }
    }
}
