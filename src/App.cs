using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace FilePickerTeleport
{
    internal sealed class DarkMenuTable : Forms.ProfessionalColorTable
    {
        private static readonly Color Bg = Color.FromArgb(0x14, 0x14, 0x14);
        private static readonly Color Hover = Color.FromArgb(0x24, 0x24, 0x24);
        private static readonly Color Edge = Color.FromArgb(0x2E, 0x2E, 0x2E);

        public override Color ToolStripDropDownBackground { get { return Bg; } }
        public override Color ImageMarginGradientBegin { get { return Bg; } }
        public override Color ImageMarginGradientMiddle { get { return Bg; } }
        public override Color ImageMarginGradientEnd { get { return Bg; } }
        public override Color MenuBorder { get { return Edge; } }
        public override Color MenuItemBorder { get { return Hover; } }
        public override Color MenuItemSelected { get { return Hover; } }
        public override Color MenuItemSelectedGradientBegin { get { return Hover; } }
        public override Color MenuItemSelectedGradientEnd { get { return Hover; } }
        public override Color SeparatorDark { get { return Edge; } }
        public override Color SeparatorLight { get { return Bg; } }
    }

    internal sealed class DarkMenuRenderer : Forms.ToolStripProfessionalRenderer
    {
        private static readonly Brush AccentBar = new SolidBrush(Color.FromArgb(0xFF, 0x5C, 0x1A));

        public DarkMenuRenderer() : base(new DarkMenuTable()) { RoundedEdges = false; }

        protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e)
        {
            base.OnRenderMenuItemBackground(e);
            if (e.Item.Selected)
                e.Graphics.FillRectangle(AccentBar, 2, 4, 3, Math.Max(4, e.Item.Height - 8));
        }

        protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Selected ? Color.White : Color.FromArgb(0xE8, 0xE8, 0xE8);
            base.OnRenderItemText(e);
        }
    }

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
        private Forms.NotifyIcon tray;
        private Forms.ToolStripMenuItem openMenuItem;
        private DispatcherTimer trimTimer;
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
            trimTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            trimTimer.Tick += delegate
            {
                trimTimer.Stop();
                if ((popup == null || !popup.IsVisible) && settingsWindow == null)
                {
                    if (popup != null) popup.ClearIdleCache();
                    Native.TrimWorkingSet();
                }
            };
            AddTrayIcon();
            ApplyHotkey();
            if (firstRun) StartupError = Settings.Save();
            openWait = ThreadPool.RegisterWaitForSingleObject(openSignal,
                delegate { Dispatcher.BeginInvoke(new Action(ShowSettings)); }, null, -1, false);
            if (firstRun || !HotkeyWorks || StartupError != null) ShowSettings();
            else
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => { EnsurePopup(); ScheduleTrim(); }));
            }
        }

        private Popup EnsurePopup()
        {
            if (popup == null) popup = new Popup(Settings, ScheduleTrim);
            return popup;
        }

        private void ScheduleTrim()
        {
            if (trimTimer == null) return;
            trimTimer.Stop();
            trimTimer.Start();
        }

        private void UpdateTrayLabels()
        {
            string shortcut = Describe(Settings.Modifiers, Settings.Key);
            if (openMenuItem != null) openMenuItem.ShortcutKeyDisplayString = shortcut;
            if (tray == null) return;
            string tip = "File Picker Teleport (" + shortcut + ")";
            tray.Text = tip.Length < 64 ? tip : "File Picker Teleport";
        }

        private void AddTrayIcon()
        {
            var menu = new Forms.ContextMenuStrip
            {
                ShowImageMargin = false,
                Renderer = new DarkMenuRenderer(),
                Font = new Font("Segoe UI", 9.5f)
            };
            openMenuItem = new Forms.ToolStripMenuItem("Show recent files", null, delegate { TogglePopup(); });
            menu.Items.Add(openMenuItem);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Settings", null, delegate { ShowSettings(); });
            menu.Items.Add("Quit", null, delegate { Shutdown(); });
            Icon icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            tray = new Forms.NotifyIcon
            {
                Icon = icon,
                Text = "File Picker Teleport",
                ContextMenuStrip = menu,
                Visible = true
            };
            tray.MouseClick += delegate(object o, Forms.MouseEventArgs a) { if (a.Button == Forms.MouseButtons.Left) ShowSettings(); };
            Exit += delegate
            {
                if (trimTimer != null) { trimTimer.Stop(); trimTimer = null; }
                if (openWait != null) { openWait.Unregister(null); openWait = null; }
                ReleaseHotkey();
                if (messages != null) { messages.RemoveHook(OnMessage); messages.Dispose(); messages = null; }
                tray.Visible = false;
                tray.Dispose();
                tray = null;
                if (icon != null) icon.Dispose();
                menu.Dispose();
            };
        }

        private void ShowSettings()
        {
            if (settingsWindow == null)
            {
                settingsWindow = new SettingsWindow(this);
                settingsWindow.Closed += delegate { settingsWindow = null; ScheduleTrim(); };
                settingsWindow.Show();
            }
            if (settingsWindow.WindowState == WindowState.Minimized) settingsWindow.WindowState = WindowState.Normal;
            settingsWindow.Activate();
        }

        public void TogglePopup()
        {
            EnsurePopup().Toggle();
        }

        public bool ApplyHotkey()
        {
            ReleaseHotkey();
            HotkeyWorks = Native.RegisterHotKey(messages.Handle, HotkeyId, (uint)Settings.Modifiers | NoRepeat, (uint)KeyInterop.VirtualKeyFromKey(Settings.Key));
            UpdateTrayLabels();
            return HotkeyWorks;
        }

        public void ReleaseHotkey()
        {
            Native.UnregisterHotKey(messages.Handle, HotkeyId);
        }

        private IntPtr OnMessage(IntPtr window, int message, IntPtr w, IntPtr l, ref bool handled)
        {
            if (message == WmHotkey) { TogglePopup(); handled = true; }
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
