using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace FilePickerTeleport
{
    internal sealed class SettingsWindow : Window
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "FilePickerTeleport";
        private const string Taken = "Another app already uses this shortcut. Click it to choose a new one.";

        private readonly App app;
        private readonly Button hotkey, remove;
        private readonly TextBlock error;
        private readonly ListBox folders;
        private bool recording;

        public SettingsWindow(App app)
        {
            this.app = app;
            Title = "File Picker Teleport";
            Width = 480;
            SizeToContent = SizeToContent.Height;
            MaxHeight = SystemParameters.WorkArea.Height;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0B, 0x0B));

            var root = (FrameworkElement)XamlReader.Parse(Theme.Settings);
            Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
            hotkey = (Button)root.FindName("Hotkey");
            remove = (Button)root.FindName("Remove");
            error = (TextBlock)root.FindName("Error");
            folders = (ListBox)root.FindName("Folders");
            var startup = (CheckBox)root.FindName("Startup");

            hotkey.Click += delegate { StartRecording(); };
            hotkey.LostKeyboardFocus += delegate { StopRecording(); };
            SourceInitialized += delegate { Native.DarkTitleBar(new WindowInteropHelper(this).Handle); };
            Closed += delegate { StopRecording(); };
            PreviewKeyDown += OnKey;
            ((Button)root.FindName("Add")).Click += delegate { AddFolder(); };
            remove.Click += delegate { RemoveFolder(); };
            folders.SelectionChanged += delegate { remove.IsEnabled = folders.SelectedItem != null; };

            ShowStartup(startup);
            startup.Click += delegate
            {
                try { SetStartup(startup.IsChecked == true); }
                catch (UnauthorizedAccessException ex) { error.Text = ex.Message; }
                catch (IOException ex) { error.Text = ex.Message; }
                catch (SecurityException ex) { error.Text = ex.Message; }
                ShowStartup(startup);
            };

            ShowHotkey();
            ShowFolders();
            if (!app.HotkeyWorks) error.Text = Taken;
        }

        private void ShowHotkey()
        {
            hotkey.Content = App.Describe(app.Settings.Modifiers, app.Settings.Key);
        }

        private void ShowFolders()
        {
            folders.ItemsSource = app.Settings.Folders.ToList();
            remove.IsEnabled = false;
        }

        private void SaveSettings()
        {
            string problem = app.Settings.Save();
            error.Text = problem == null ? "" : "Could not save: " + problem;
        }

        private void StartRecording()
        {
            recording = true;
            app.ReleaseHotkey(); // so the current shortcut can be pressed here
            hotkey.Content = "Press the new shortcut…";
            error.Text = "Use Ctrl, Alt or Win with another key. Esc cancels.";
        }

        private void StopRecording()
        {
            if (!recording) return;
            recording = false;
            error.Text = app.ApplyHotkey() ? "" : Taken;
            ShowHotkey();
        }

        private void OnKey(object sender, KeyEventArgs e)
        {
            if (!recording) return;
            e.Handled = true;
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.Escape) { StopRecording(); return; }
            if (key == Key.LeftCtrl || key == Key.RightCtrl || key == Key.LeftAlt || key == Key.RightAlt || key == Key.LeftShift
                || key == Key.RightShift || key == Key.LWin || key == Key.RWin || KeyInterop.VirtualKeyFromKey(key) == 0) return;
            ModifierKeys mods = Keyboard.Modifiers;
            if (Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin)) mods |= ModifierKeys.Windows;
            if ((mods & ~ModifierKeys.Shift) == ModifierKeys.None) return;

            ModifierKeys oldMods = app.Settings.Modifiers;
            Key oldKey = app.Settings.Key;
            app.Settings.Modifiers = mods;
            app.Settings.Key = key;
            recording = false;
            if (app.ApplyHotkey()) SaveSettings();
            else
            {
                app.Settings.Modifiers = oldMods;
                app.Settings.Key = oldKey;
                app.ApplyHotkey();
                error.Text = App.Describe(mods, key) + " is already used by another app. Try a different one.";
            }
            ShowHotkey();
        }

        private void AddFolder()
        {
            using (var dialog = new Forms.FolderBrowserDialog { Description = "Choose a folder to look in" })
            {
                if (dialog.ShowDialog() != Forms.DialogResult.OK) return;
                if (app.Settings.Folders.Contains(dialog.SelectedPath, StringComparer.OrdinalIgnoreCase)) return;
                app.Settings.Folders.Add(dialog.SelectedPath);
            }
            SaveSettings();
            ShowFolders();
        }

        private void RemoveFolder()
        {
            app.Settings.Folders.Remove((string)folders.SelectedItem);
            SaveSettings();
            ShowFolders();
        }

        private static string RunCommand { get { return "\"" + Assembly.GetExecutingAssembly().Location + "\""; } }

        private static void ShowStartup(CheckBox box)
        {
            try { box.IsChecked = StartsWithWindows(); }
            catch (Exception ex)
            {
                if (!(ex is SecurityException || ex is UnauthorizedAccessException || ex is IOException)) throw;
                box.IsEnabled = false;
            }
        }

        private static bool StartsWithWindows()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
                return key != null && RunCommand.Equals(key.GetValue(RunName) as string, StringComparison.OrdinalIgnoreCase);
        }

        private static void SetStartup(bool on)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) key.SetValue(RunName, RunCommand);
                else key.DeleteValue(RunName, false);
            }
        }
    }
}
