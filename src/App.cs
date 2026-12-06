using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using Forms = System.Windows.Forms;

namespace FilePickerTeleport
{
    internal sealed class App : Application
    {
        private const int HotkeyId = 1, WmHotkey = 0x0312;
        private const uint NoRepeat = 0x4000;

        public Settings Settings { get; private set; }
        public bool HotkeyWorks { get; private set; }
        public string StartupError { get; private set; }

        private readonly EventWaitHandle openSignal;
        private RegisteredWaitHandle openWait;
        private HwndSource messages;
        private Popup popup;
        private SettingsWindow settingsWindow;

        private App(EventWaitHandle openSignal)
        {
            this.openSignal = openSignal;
        }

        [STAThread]
        private static void Main()
        {
            bool first;
            using (var open = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\FilePickerTeleport.Open", out first))
            {
                // A second launch just shows the running app's settings.
                if (!first) { open.Set(); return; }
                var app = new App(open) { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.Run();
            }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            bool firstRun;
            Settings = Settings.Load(out firstRun);
            messages = new HwndSource(new HwndSourceParameters("FilePickerTeleport") { WindowStyle = 0 });
            messages.AddHook(OnMessage);
            popup = new Popup(Settings);
            AddTrayIcon();
            ApplyHotkey();
            if (firstRun) StartupError = Settings.Save();
            openWait = ThreadPool.RegisterWaitForSingleObject(openSignal,
                delegate { Dispatcher.BeginInvoke(new Action(ShowSettings)); }, null, -1, false);
            if (firstRun || !HotkeyWorks || StartupError != null) ShowSettings();
        }

        private void AddTrayIcon()
        {
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Settings", null, delegate { ShowSettings(); });
            menu.Items.Add("Quit", null, delegate { Shutdown(); });
            Icon icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            var tray = new Forms.NotifyIcon
            {
                Icon = icon,
                Text = "File Picker Teleport",
                ContextMenuStrip = menu,
                Visible = true
            };
            tray.MouseClick += delegate(object o, Forms.MouseEventArgs a) { if (a.Button == Forms.MouseButtons.Left) ShowSettings(); };
            Exit += delegate
            {
                if (openWait != null) { openWait.Unregister(null); openWait = null; }
                ReleaseHotkey();
                if (messages != null) { messages.RemoveHook(OnMessage); messages.Dispose(); messages = null; }
                tray.Visible = false;
                tray.Dispose();
                if (icon != null) icon.Dispose();
                menu.Dispose();
            };
        }

        private void ShowSettings()
        {
            if (settingsWindow == null)
            {
                settingsWindow = new SettingsWindow(this);
                settingsWindow.Closed += delegate { settingsWindow = null; };
                settingsWindow.Show();
            }
            if (settingsWindow.WindowState == WindowState.Minimized) settingsWindow.WindowState = WindowState.Normal;
            settingsWindow.Activate();
        }

        public bool ApplyHotkey()
        {
            ReleaseHotkey();
            HotkeyWorks = Native.RegisterHotKey(messages.Handle, HotkeyId, (uint)Settings.Modifiers | NoRepeat, (uint)KeyInterop.VirtualKeyFromKey(Settings.Key));
            return HotkeyWorks;
        }

        public void ReleaseHotkey()
        {
            Native.UnregisterHotKey(messages.Handle, HotkeyId);
        }

        private IntPtr OnMessage(IntPtr window, int message, IntPtr w, IntPtr l, ref bool handled)
        {
            if (message == WmHotkey) { popup.Toggle(); handled = true; }
            return IntPtr.Zero;
        }

        public static string Describe(ModifierKeys mods, Key key)
        {
            var parts = new List<string>();
            if ((mods & ModifierKeys.Windows) != 0) parts.Add("Win");
            if ((mods & ModifierKeys.Control) != 0) parts.Add("Ctrl");
            if ((mods & ModifierKeys.Alt) != 0) parts.Add("Alt");
            if ((mods & ModifierKeys.Shift) != 0) parts.Add("Shift");
            parts.Add(key >= Key.D0 && key <= Key.D9 ? (key - Key.D0).ToString() : key.ToString());
            return string.Join(" + ", parts);
        }
    }
}
