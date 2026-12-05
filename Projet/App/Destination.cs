using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;

namespace DeclicEmoji
{
    // Remember only the external foreground window. Taskbar clicks temporarily focus Explorer.
    internal sealed class ForegroundTracker : IDisposable
    {
        private readonly uint ownId = (uint)Process.GetCurrentProcess().Id;
        private readonly Native.WinEvent callback;
        private readonly IntPtr hook;
        private IntPtr last;
        internal ForegroundTracker()
        {
            callback = (h, e, w, o, c, t, ms) => Remember(w);
            hook = Native.SetWinEventHook(3, 3, IntPtr.Zero, callback, 0, 0, 2);
            Remember(Native.GetForegroundWindow());
        }
        private static bool IsTray(string name)
        {
            return name == "Shell_TrayWnd" || name == "Shell_SecondaryTrayWnd" || name == "NotifyIconOverflowWindow" ||
                name == "TopLevelWindowForOverflowXamlIsland" || name == "XamlExplorerHostIslandWindow";
        }
        private static bool IsDesktop(string name) { return name == "Progman" || name == "WorkerW"; }
        private void Remember(IntPtr window)
        {
            if (window == IntPtr.Zero) return;
            uint process;
            Native.GetWindowThreadProcessId(window, out process);
            string name = Native.ClassName(window);
            if (process == ownId || IsTray(name)) return;
            last = IsDesktop(name) ? IntPtr.Zero : window;
        }
        internal Destination Capture(bool fromTray)
        {
            var active = Native.GetForegroundWindow();
            string name = Native.ClassName(active);
            uint activeProcess;
            Native.GetWindowThreadProcessId(active, out activeProcess);
            if (fromTray && (IsTray(name) || activeProcess == ownId)) active = last;
            else if (IsTray(name) || IsDesktop(name)) return null;
            uint process;
            uint thread = Native.GetWindowThreadProcessId(active, out process);
            if (active == IntPtr.Zero || thread == 0 || process == ownId || !Native.IsWindowVisible(active) || Native.IsIconic(active)) return null;
            return new Destination(active, process, thread, Native.FocusedChild(thread));
        }
        public void Dispose() { if (hook != IntPtr.Zero) Native.UnhookWinEvent(hook); }
    }

    internal sealed class Destination
    {
        private readonly IntPtr window, initialChild;
        private readonly uint process, thread;
        private int[] initialRuntimeId;
        private IntPtr previousForeground;
        private bool knownReadOnly;
        private static int probing;
        internal Destination(IntPtr window, uint process, uint thread, IntPtr initialChild)
        {
            this.window = window; this.process = process; this.thread = thread; this.initialChild = initialChild;
        }
        internal string ApplicationId
        {
            get
            {
                try { using (var app = Process.GetProcessById((int)process)) return app.ProcessName.ToLowerInvariant(); }
                catch (ArgumentException) { return null; }
                catch (InvalidOperationException) { return null; }
                catch (System.ComponentModel.Win32Exception) { return null; }
            }
        }

        private bool SameWindow()
        {
            uint currentProcess;
            return Native.GetWindowThreadProcessId(window, out currentProcess) == thread && currentProcess == process &&
                Native.IsWindowVisible(window) && !Native.IsIconic(window);
        }

        private IntPtr Focus()
        {
            if (!SameWindow() || Native.GetForegroundWindow() != window) return IntPtr.Zero;
            var child = Native.FocusedChild(thread);
            if (child == IntPtr.Zero || Native.GetAncestor(child, 2) != window || !Native.IsWindowEnabled(child)) return IntPtr.Zero;
            if (initialChild != IntPtr.Zero && child != initialChild) return IntPtr.Zero;
            return child;
        }

        private sealed class Field
        {
            internal bool Editable;
            internal int[] Id;
        }
        private Field Inspect()
        {
            try
            {
                if (Focus() == IntPtr.Zero) return null;
                var element = AutomationElement.FocusedElement;
                if (element == null || !element.Current.HasKeyboardFocus || Focus() == IntPtr.Zero) return null;
                var field = new Field { Id = element.GetRuntimeId() };
                var current = element.Current;
                if (!current.IsEnabled || current.IsPassword) return field;
                if (current.ControlType != ControlType.Edit && current.ControlType != ControlType.Document &&
                    current.ControlType != ControlType.Custom && current.ControlType != ControlType.Pane) return field;
                object pattern;
                if (element.TryGetCurrentPattern(ValuePattern.Pattern, out pattern))
                {
                    var value = (ValuePattern)pattern;
                    if (value.Current.IsReadOnly) return field;
                    if (current.ControlType == ControlType.Edit || current.ControlType == ControlType.Document)
                    { field.Editable = true; return field; }
                }
                if (element.TryGetCurrentPattern(TextPattern.Pattern, out pattern))
                {
                    var ranges = ((TextPattern)pattern).GetSelection();
                    if (ranges.Length > 0)
                    {
                        object readOnly = ranges[0].GetAttributeValue(TextPattern.IsReadOnlyAttribute);
                        field.Editable = readOnly is bool && !(bool)readOnly;
                    }
                }
                return field;
            }
            catch (ElementNotAvailableException) { return null; }
            catch (ElementNotEnabledException) { return null; }
            catch (InvalidOperationException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (COMException) { return null; }
            catch (NotSupportedException) { return null; }
            catch (ArgumentException) { return null; }
            catch (TimeoutException) { return null; }
        }
        private async Task<Field> ProbeAsync(int timeout)
        {
            // UI Automation providers live in other applications. A stalled one must not freeze the palette.
            if (Interlocked.CompareExchange(ref probing, 1, 0) != 0) return null;
            var task = Task.Run(() => { try { return Inspect(); } finally { Interlocked.Exchange(ref probing, 0); } });
            var winner = await Task.WhenAny(task, Task.Delay(timeout));
            return winner == task ? await task : null;
        }
        internal async Task SnapshotAsync()
        {
            var child = Focus();
            if (child == IntPtr.Zero) return;
            if (Native.IsNativeEditor(child)) { knownReadOnly = !Native.CanWriteNative(child); return; }
            var field = await ProbeAsync(200);
            if (field != null) { initialRuntimeId = field.Id; knownReadOnly = !field.Editable; }
        }
        internal bool Activate()
        {
            previousForeground = Native.GetForegroundWindow();
            return !knownReadOnly && SameWindow() &&
                (previousForeground == window || Native.SetForegroundWindow(window));
        }
        internal async Task<bool> InsertAsync(string text, Func<string, Task<bool>> copy = null, bool preserveClipboard = false)
        {
            // The application that regains focus may restore its document after its top-level HWND.
            for (int i = 0; i < 10 && Focus() == IntPtr.Zero; i++)
            {
                var foreground = Native.GetForegroundWindow();
                if (foreground != IntPtr.Zero && foreground != window && foreground != previousForeground) return false;
                await Task.Delay(20);
            }
            IntPtr child = Focus();
            if (child == IntPtr.Zero || knownReadOnly) return false;
            if (Native.IsNativeEditor(child))
                return Native.CanWriteNative(child) && Focus() == child && Native.ReplaceSelection(child, text);
            var field = await ProbeAsync(550);
            if (field == null || !field.Editable || (initialRuntimeId != null && !initialRuntimeId.SequenceEqual(field.Id))) return false;
            if (Native.ModifiersDown() || Focus() != child) return false;
            // Browser and chat editors often process paste events, including emoji sequences,
            // more reliably than isolated UTF-16 key strokes. The clipboard keeps the chosen text.
            if (copy != null)
            {
                var previous = preserveClipboard ? ClipboardOutput.Capture() : null;
                if (await copy(text))
                {
                    bool pasted = Focus() == child && Native.PasteClipboard();
                    if (preserveClipboard) await ClipboardOutput.RestoreAsync(previous, text);
                    if (pasted) return true;
                }
            }
            return Focus() == child && Native.TypeUnicode(text);
        }
    }

    internal static class ClipboardOutput
    {
        internal sealed class Snapshot
        {
            internal System.Windows.IDataObject Data;
            internal bool Valid;
        }
        internal static Snapshot Capture()
        {
            try { return new Snapshot { Data = Clipboard.GetDataObject(), Valid = true }; }
            catch (ExternalException) { return null; }
        }
        internal static async Task RestoreAsync(Snapshot previous, string text)
        {
            if (previous == null || !previous.Valid) return;
            // Give the destination time to consume the paste, and leave a newer user copy intact.
            await Task.Delay(180);
            try
            {
                if (!Clipboard.ContainsText() || Clipboard.GetText() != text) return;
                if (previous.Data == null) Clipboard.Clear();
                else Clipboard.SetDataObject(previous.Data, true);
            }
            catch (ExternalException) { }
        }
        internal static async Task<bool> CopyAsync(string emoji)
        {
            for (int attempt = 0; attempt < 6; attempt++)
            {
                try { Clipboard.SetDataObject(new DataObject(DataFormats.UnicodeText, emoji), true); return true; }
                catch (ExternalException) { if (attempt < 5) await Task.Delay(50); }
            }
            return false;
        }
    }
}
