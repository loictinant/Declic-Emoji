using System;
using System.Drawing;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace DeclicEmoji
{
    internal sealed class SmileyAnimation : IDisposable
    {
        private readonly Forms.NotifyIcon tray;
        private readonly Icon[] frames = new Icon[3];
        private readonly int[] sequence = { 0, 1, 2, 1 };
        private readonly int[] delays = { 2700, 95, 290, 95 };
        private readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Background);
        private int phase;
        internal SmileyAnimation(Forms.NotifyIcon tray)
        {
            this.tray = tray;
            for (int i = 0; i < frames.Length; i++)
                using (var source = Assembly.GetExecutingAssembly().GetManifestResourceStream("Tray.Smile" + i + ".ico"))
                using (var icon = new Icon(source, Forms.SystemInformation.SmallIconSize))
                    frames[i] = (Icon)icon.Clone();
            timer.Tick += Tick;
            SystemParameters.StaticPropertyChanged += MotionChanged;
            Reset();
        }
        private void Reset()
        {
            timer.Stop();
            phase = 0;
            tray.Icon = frames[0];
            timer.Interval = TimeSpan.FromMilliseconds(delays[0]);
            if (SystemParameters.ClientAreaAnimation) timer.Start();
        }
        private void Tick(object sender, EventArgs e)
        {
            phase = (phase + 1) % sequence.Length;
            tray.Icon = frames[sequence[phase]];
            timer.Interval = TimeSpan.FromMilliseconds(delays[phase]);
        }
        private void MotionChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "ClientAreaAnimation") Reset();
        }
        public void Dispose()
        {
            SystemParameters.StaticPropertyChanged -= MotionChanged;
            timer.Stop();
            timer.Tick -= Tick;
            tray.Icon = null;
            foreach (var image in frames) image.Dispose();
        }
    }
}
