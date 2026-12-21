using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("Déclic Emoji")]
[assembly: AssemblyProduct("Déclic Emoji")]
[assembly: AssemblyDescription("Palette d’emoji multilingue pour Windows")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]

namespace DeclicEmoji
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            if (args.Contains("--self-test", StringComparer.OrdinalIgnoreCase))
            {
                try { new Application(); SelfTest.Run(); Environment.ExitCode = 0; }
                catch (Exception error) { Console.Error.WriteLine(error); Environment.ExitCode = 1; }
                return;
            }
            bool first;
            using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\DeclicEmoji.Palette.1"))
            using (var mutex = new Mutex(false, @"Local\DeclicEmoji.Instance.1", out first))
            {
                if (!first) { if (!args.Contains("--startup", StringComparer.OrdinalIgnoreCase)) signal.Set(); return; }
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var preferences = new Preferences(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "DeclicEmoji", "preferences.txt"));
                var startup = StartupSetting.Current(preferences);
                startup.Initialize();
                using (var resident = new Resident(app, signal, preferences, ClipboardOutput.CopyAsync, startup)) app.Run();
            }
        }
    }

    internal sealed class Resident : IDisposable
    {
        private readonly Application app;
        private readonly Preferences preferences;
        private readonly Func<string, Task<bool>> copy;
        private readonly ForegroundTracker tracker;
        private readonly Forms.NotifyIcon tray;
        private readonly SmileyAnimation animation;
        private readonly StartupSetting startup;
        private readonly Forms.ContextMenuStrip trayMenu;
        private readonly HwndSource receiver;
        private readonly RegisteredWaitHandle wait;
        private bool shortcut;
        private bool repeatShortcut;
        private int registeredIndex;
        private int registeredRepeatIndex;
        private Palette palette;
        private Destination target;
        private bool busy, opening, disposed;
        private const int HotkeyId = 0xDEE;
        private const int RepeatHotkeyId = 0xDEF;

        internal Resident(Application app, EventWaitHandle signal, Preferences preferences, Func<string, Task<bool>> copy, StartupSetting startup)
        {
            this.app = app;
            this.preferences = preferences;
            this.startup = startup;
            this.copy = copy;
            tracker = new ForegroundTracker();
            receiver = new HwndSource(new HwndSourceParameters("Déclic Emoji · commandes") {
                ParentWindow = new IntPtr(-3), WindowStyle = 0, Width = 0, Height = 0 });
            receiver.AddHook(OnMessage);
            registeredIndex = preferences.HotkeyIndex;
            var initial = HotkeySetting.Options[registeredIndex];
            shortcut = Native.RegisterHotKey(receiver.Handle, HotkeyId, initial.Modifiers, initial.Key);
            registeredRepeatIndex = preferences.RepeatHotkeyIndex;
            if (registeredRepeatIndex > 0 && registeredRepeatIndex - 1 != registeredIndex)
            {
                var repeat = HotkeySetting.Options[registeredRepeatIndex - 1];
                repeatShortcut = Native.RegisterHotKey(receiver.Handle, RepeatHotkeyId, repeat.Modifiers, repeat.Key);
            }
            wait = ThreadPool.RegisterWaitForSingleObject(signal, (state, timedOut) => {
                if (!app.Dispatcher.HasShutdownStarted) app.Dispatcher.BeginInvoke(new Action(() => Open(true)));
            }, null, Timeout.Infinite, false);
            trayMenu = new Forms.ContextMenuStrip();
            trayMenu.Items.Add("Ouvrir la palette", null, (s, e) => Open(true));
            trayMenu.Items.Add("À propos et crédits", null, (s, e) => About());
            trayMenu.Items.Add(new Forms.ToolStripSeparator());
            trayMenu.Items.Add("Quitter Déclic Emoji", null, (s, e) => app.Shutdown());
            tray = new Forms.NotifyIcon { Text = "Déclic Emoji · Ouvrir la palette", ContextMenuStrip = trayMenu };
            animation = new SmileyAnimation(tray);
            tray.Visible = true;
            tray.MouseUp += (s, e) => { if (e.Button == Forms.MouseButtons.Left) Open(true); };
            if (!preferences.Welcomed)
            {
                tray.ShowBalloonTip(3500, "Déclic Emoji est prêt", shortcut ?
                    "Clique sur le smiley près de l'horloge ou appuie sur " + initial.Label + "." :
                    "Clique sur le smiley près de l’horloge pour ouvrir la palette.", Forms.ToolTipIcon.None);
                preferences.Welcomed = true; preferences.Save();
            }
        }
        private bool TryHotkey(int index)
        {
            if (index < 0 || index >= HotkeySetting.Options.Length) return false;
            if (index + 1 == preferences.RepeatHotkeyIndex) return false;
            if (shortcut && index == registeredIndex) return true;
            if (shortcut) Native.UnregisterHotKey(receiver.Handle, HotkeyId);
            var choice = HotkeySetting.Options[index];
            if (Native.RegisterHotKey(receiver.Handle, HotkeyId, choice.Modifiers, choice.Key))
            { shortcut = true; registeredIndex = index; return true; }
            var previous = HotkeySetting.Options[registeredIndex];
            shortcut = Native.RegisterHotKey(receiver.Handle, HotkeyId, previous.Modifiers, previous.Key);
            return false;
        }
        private bool TryRepeatHotkey(int index)
        {
            if (index < 0 || index > HotkeySetting.Options.Length || index == preferences.HotkeyIndex + 1) return false;
            if (index == 0)
            {
                if (repeatShortcut) Native.UnregisterHotKey(receiver.Handle, RepeatHotkeyId);
                repeatShortcut = false; registeredRepeatIndex = 0;
                return true;
            }
            if (repeatShortcut && index == registeredRepeatIndex) return true;
            if (repeatShortcut) Native.UnregisterHotKey(receiver.Handle, RepeatHotkeyId);
            var choice = HotkeySetting.Options[index - 1];
            if (Native.RegisterHotKey(receiver.Handle, RepeatHotkeyId, choice.Modifiers, choice.Key))
            { repeatShortcut = true; registeredRepeatIndex = index; return true; }
            if (registeredRepeatIndex > 0)
            {
                var previous = HotkeySetting.Options[registeredRepeatIndex - 1];
                repeatShortcut = Native.RegisterHotKey(receiver.Handle, RepeatHotkeyId, previous.Modifiers, previous.Key);
            }
            return false;
        }
        private IntPtr OnMessage(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == 0x0312 && w.ToInt32() == HotkeyId) { handled = true; Open(false); }
            else if (msg == 0x0312 && w.ToInt32() == RepeatHotkeyId) { handled = true; RepeatLast(); }
            return IntPtr.Zero;
        }
        private async void RepeatLast()
        {
            if (disposed || busy || opening || (palette != null && palette.IsVisible)) return;
            if (preferences.Recent.Count == 0)
            {
                tray.ShowBalloonTip(1800, "Déclic Emoji", "Choisis d’abord un emoji dans la palette.", Forms.ToolTipIcon.None);
                return;
            }
            busy = true;
            try
            {
                string text = preferences.Recent[0];
                var destination = tracker.Capture(false);
                if (destination != null) await destination.SnapshotAsync();
                if (disposed) return;
                for (int i = 0; i < 50 && Native.ModifiersDown(); i++) await Task.Delay(20);
                if (Native.ModifiersDown() || disposed) return;
                bool inserted = destination != null && destination.Activate() &&
                    await destination.InsertAsync(text, copy, preferences.PreserveClipboard);
                if (!inserted && !await copy(text))
                {
                    tray.ShowBalloonTip(1800, "Déclic Emoji", "Presse-papiers occupé. Réessaie le raccourci.", Forms.ToolTipIcon.None);
                    return;
                }
                preferences.Used(text);
                if (!inserted) tray.ShowBalloonTip(1800, "Emoji copié", text + "  ·  Ctrl + V pour le coller.", Forms.ToolTipIcon.None);
            }
            finally { busy = false; }
        }
        private async void Open(bool fromTray)
        {
            if (disposed || busy || opening) return;
            if (palette != null && palette.IsVisible) { palette.Hide(); return; }
            opening = true;
            try
            {
                target = tracker.Capture(fromTray);
                if (target != null) await target.SnapshotAsync();
                if (disposed) return;
                if (palette == null)
                {
                    palette = new Palette(new Catalog(), preferences, startup, TryHotkey, TryRepeatHotkey, () => shortcut, Place);
                    palette.Picked += Choose;
                    palette.Activated += (s, e) => palette.UpdateApplication(tracker.Capture(true)?.ApplicationId);
                    palette.Deactivated += (s, e) => palette.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => {
                        if (!busy && !opening && !palette.IsActive && !palette.OptionsOpen && !palette.Pinned && palette.IsVisible) palette.Hide();
                    }));
                }
                palette.Prepare(shortcut, target?.ApplicationId);
                Place();
                palette.Show();
                Place();
                palette.Activate();
                palette.SearchBox.Focus();
            }
            finally { opening = false; }
        }

        [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(System.Drawing.Point point, uint flags);
        [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
        private void Place()
        {
            var pointer = Forms.Cursor.Position;
            var area = Forms.Screen.FromPoint(pointer).WorkingArea;
            uint dpiX, dpiY;
            if (GetDpiForMonitor(MonitorFromPoint(pointer, 2), 0, out dpiX, out dpiY) != 0 || dpiX == 0 || dpiY == 0) dpiX = dpiY = 96;
            double sx = dpiX / 96.0, sy = dpiY / 96.0;
            int gap = (int)Math.Round(12 * sx);
            int[] widths = { 540, 620, 760 }, heights = { 500, 590, 690 };
            int width = Math.Max(1, Math.Min((int)Math.Round(widths[preferences.WindowSize] * sx), area.Width - 2 * gap));
            int height = Math.Max(1, Math.Min((int)Math.Round(heights[preferences.WindowSize] * sy), area.Height - 2 * gap));
            palette.Width = width / sx; palette.Height = height / sy;
            var handle = new WindowInteropHelper(palette).EnsureHandle();
            Native.SetWindowPos(handle, IntPtr.Zero, area.Right - width - gap, area.Bottom - height - gap, width, height, 0x0014);
        }
        private async void Choose(Emoji item, bool forceCopy)
        {
            if (busy || !palette.IsVisible) return;
            busy = true;
            try
            {
                var destination = palette.Pinned ? tracker.Capture(true) ?? target : target;
                if (disposed || !palette.IsVisible) return;
                target = palette.Pinned ? destination : null;
                bool restored = !forceCopy && destination != null && destination.Activate();
                if (!palette.Pinned) palette.Hide();
                bool inserted = restored && await destination.InsertAsync(item.Text, copy, preferences.PreserveClipboard);
                if (!inserted && !await copy(item.Text))
                {
                    target = destination;
                    palette.Show(); palette.Activate();
                    palette.Error("Presse-papiers occupé. Clique de nouveau pour réessayer.");
                    return;
                }
                preferences.Used(item.Text);
                if (!inserted) tray.ShowBalloonTip(1800, "Emoji copié", item.Text + "  ·  Ctrl + V pour le coller.", Forms.ToolTipIcon.None);
            }
            finally { busy = false; }
        }
        private void About()
        {
            if (palette != null) palette.Hide();
            var assembly = Assembly.GetExecutingAssembly();
            var names = assembly.GetManifestResourceNames().Where(n => n.StartsWith("Credit.", StringComparison.Ordinal))
                .OrderBy(n => n == "Credit.Credits.txt" ? "" : n, StringComparer.Ordinal);
            var content = new System.Text.StringBuilder("Déclic Emoji 1.3.0\n\nUn clic sur le smiley près de l'horloge ouvre la palette. " +
                "Choisis un emoji pour l'insérer au curseur ou le copier. Le clic droit ajoute ou retire un favori. Le bouton Options donne accès à la copie et aux variantes.\n\n" +
                "La recherche accepte 14 langues hors ligne. Les favoris, les 36 derniers emoji et les préférences sont conservés sur cet ordinateur.\n\n");
            foreach (var name in names)
                using (var reader = new StreamReader(assembly.GetManifestResourceStream(name))) content.AppendLine(reader.ReadToEnd()).AppendLine();
            var dialog = new Window { Title = "Déclic Emoji · À propos et crédits", Width = 530, Height = 430, MinWidth = 310, MinHeight = 230,
                WindowStartupLocation = WindowStartupLocation.CenterScreen, Content = new TextBox { Text = content.ToString(), IsReadOnly = true,
                    TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(16),
                    BorderThickness = new Thickness(0), FontSize = 13 } };
            dialog.ShowDialog();
        }
        public void Dispose()
        {
            disposed = true;
            wait.Unregister(null);
            tray.Visible = false;
            animation.Dispose();
            tray.Dispose();
            trayMenu.Dispose();
            if (shortcut) Native.UnregisterHotKey(receiver.Handle, HotkeyId);
            if (repeatShortcut) Native.UnregisterHotKey(receiver.Handle, RepeatHotkeyId);
            receiver.Dispose(); tracker.Dispose();
        }
    }
}
