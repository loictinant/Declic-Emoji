using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading.Tasks;
using Microsoft.Win32;
using Windows.ApplicationModel;

namespace DeclicEmoji
{
    internal enum LoginState { Off, On, WindowsDisabled, PolicyOn, PolicyOff, Unavailable }

    internal sealed class StartupSetting
    {
        private readonly string folder, executable;
        private readonly bool packaged;
        private readonly Preferences preferences;
        private const string Shortcut = "Déclic Emoji.lnk";
        internal const string TaskId = "DeclicEmojiStartup";
        internal string ErrorMessage { get; private set; }
        internal bool OfficialPackage { get; private set; }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetCurrentPackageFullName(ref uint length, IntPtr name);
        internal StartupSetting(Preferences preferences, string folder, string executable, bool packaged)
        {
            this.preferences = preferences;
            this.folder = folder;
            this.executable = executable;
            this.packaged = packaged;
            if (packaged) OfficialPackage = Package.Current.Id.Name == ProductLinks.StorePackage;
        }
        internal static StartupSetting Current(Preferences preferences)
        {
            uint length = 0;
            bool hasIdentity = GetCurrentPackageFullName(ref length, IntPtr.Zero) == 122;
            return new StartupSetting(preferences, Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                Assembly.GetExecutingAssembly().Location, hasIdentity);
        }
        private string LinkPath { get { return Path.Combine(folder, Shortcut); } }
        private static bool ExpectedFailure(Exception error)
        {
            return error is IOException || error is UnauthorizedAccessException || error is COMException ||
                   error is SecurityException || error is InvalidOperationException || error is NotSupportedException ||
                   error is ArgumentException || error is Microsoft.CSharp.RuntimeBinder.RuntimeBinderException;
        }
        private void UpdateLink(bool checkExisting)
        {
            if (string.IsNullOrWhiteSpace(folder)) throw new IOException();
            Directory.CreateDirectory(folder);
            dynamic shell = null, link = null;
            string temp = Path.Combine(folder, ".declic-" + Guid.NewGuid().ToString("N") + ".lnk");
            try
            {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
                if (checkExisting && File.Exists(LinkPath))
                {
                    link = shell.CreateShortcut(LinkPath);
                    bool correct = string.Equals((string)link.TargetPath, executable, StringComparison.OrdinalIgnoreCase)
                        && (string)link.Arguments == "--startup";
                    Marshal.FinalReleaseComObject(link); link = null;
                    if (correct) return;
                }
                link = shell.CreateShortcut(temp);
                link.TargetPath = executable;
                link.WorkingDirectory = Path.GetDirectoryName(executable);
                link.Arguments = "--startup";
                link.Description = "Ouvrir Déclic Emoji près de l’horloge à la connexion";
                link.IconLocation = executable + ",0";
                link.Save();
                if (File.Exists(LinkPath)) File.Replace(temp, LinkPath, null);
                else File.Move(temp, LinkPath);
            }
            finally
            {
                if (link != null) Marshal.FinalReleaseComObject(link);
                if (shell != null) Marshal.FinalReleaseComObject(shell);
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
        internal void Initialize()
        {
            if (packaged) return; // The MSIX manifest owns the packaged startup task.
            try
            {
                if (!preferences.StartupInitialized || File.Exists(LinkPath)) UpdateLink(true);
                if (!preferences.StartupInitialized)
                {
                    preferences.StartupInitialized = true;
                    preferences.Save();
                }
            }
            catch (Exception error) when (ExpectedFailure(error))
            { ErrorMessage = "Windows n’a pas pu enregistrer le démarrage automatique."; }
        }
        private LoginState PortableState()
        {
            if (!File.Exists(LinkPath)) return LoginState.Off;
            // Windows can disable a startup-folder shortcut without removing it. Only read the OS decision.
            using (var approved = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder"))
            {
                var value = approved == null ? null : approved.GetValue(Shortcut) as byte[];
                if (value != null && value.Length >= 1 && (value[0] == 3 || value[0] == 7)) return LoginState.WindowsDisabled;
            }
            return LoginState.On;
        }
        private static LoginState FromWindows(StartupTaskState value)
        {
            switch (value)
            {
                case StartupTaskState.Enabled: return LoginState.On;
                case StartupTaskState.EnabledByPolicy: return LoginState.PolicyOn;
                case StartupTaskState.DisabledByPolicy: return LoginState.PolicyOff;
                case StartupTaskState.DisabledByUser: return LoginState.WindowsDisabled;
                default: return LoginState.Off;
            }
        }
        internal async Task<LoginState> ReadAsync()
        {
            try
            {
                if (!packaged) return PortableState();
                var task = await StartupTask.GetAsync(TaskId);
                return FromWindows(task.State);
            }
            catch (Exception error) when (ExpectedFailure(error))
            { ErrorMessage = "Le réglage de démarrage Windows est indisponible."; return LoginState.Unavailable; }
        }
        internal async Task<LoginState> SetAsync(bool enabled)
        {
            ErrorMessage = null;
            try
            {
                if (packaged)
                {
                    var task = await StartupTask.GetAsync(TaskId);
                    if (task.State == StartupTaskState.DisabledByUser || task.State == StartupTaskState.DisabledByPolicy ||
                        task.State == StartupTaskState.EnabledByPolicy) return FromWindows(task.State);
                    if (enabled) return FromWindows(await task.RequestEnableAsync());
                    task.Disable();
                    return FromWindows(task.State);
                }
                if (enabled) UpdateLink(true);
                else if (File.Exists(LinkPath)) File.Delete(LinkPath);
                preferences.StartupInitialized = true;
                preferences.Save();
                return PortableState();
            }
            catch (Exception error) when (ExpectedFailure(error))
            { ErrorMessage = "Windows n’a pas pu modifier le démarrage automatique."; return await ReadAsync(); }
        }
    }
}
