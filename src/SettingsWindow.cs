using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    internal sealed class FolderRow
    {
        public string FullPath { get; set; }
        public string Name { get; set; }
        public bool Missing { get; set; }
    }

    internal sealed class SettingsWindow : Window
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "FilePickerTeleport";
        private const string Taken = "Another app already uses this shortcut. Click it to choose a new one.";

        private readonly App app;
        private readonly Button hotkey, remove;
        private readonly TextBlock error, folderCount, pinCount;
        private readonly Border dropZone, pinsCard;
        private readonly ListBox folders;
        private readonly Brush normalDropBorder = new SolidColorBrush(Color.FromRgb(0x26, 0x26, 0x26));
        private readonly Brush activeDropBorder = new SolidColorBrush(Color.FromRgb(0xFF, 0x5C, 0x1A));
        private bool recording, swallowAltUp;

        private sealed class Win32Owner : Forms.IWin32Window
        {
            private readonly IntPtr handle;
            public Win32Owner(IntPtr handle) { this.handle = handle; }
            public IntPtr Handle { get { return handle; } }
        }

        public SettingsWindow(App app)
        {
            this.app = app;
            Title = "File Picker Teleport";
            Width = 520;
            SizeToContent = SizeToContent.Height;
            MaxHeight = SystemParameters.WorkArea.Height;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0B, 0x0B));

            var root = (FrameworkElement)XamlReader.Parse(Theme.Settings);
            Resources = root.Resources;
            Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
            hotkey = (Button)root.FindName("Hotkey");
            remove = (Button)root.FindName("Remove");
            error = (TextBlock)root.FindName("Error");
            folderCount = (TextBlock)root.FindName("FolderCount");
            pinsCard = (Border)root.FindName("PinsCard");
            pinCount = (TextBlock)root.FindName("PinCount");
            dropZone = (Border)root.FindName("FolderDropZone");
            folders = (ListBox)root.FindName("Folders");
            var startup = (CheckBox)root.FindName("Startup");
            Version ver = Assembly.GetExecutingAssembly().GetName().Version;
            ((TextBlock)root.FindName("Version")).Text = "v" + ver.Major + "." + ver.Minor + "." + ver.Build;

            ((Button)root.FindName("TryPopup")).Click += delegate { app.TogglePopup(); };
            ((Button)root.FindName("ClearPins")).Click += delegate { ClearPins(); };
            hotkey.Click += delegate { StartRecording(); };
            hotkey.LostKeyboardFocus += delegate { StopRecording(); };
            SourceInitialized += delegate { Native.DarkTitleBar(new WindowInteropHelper(this).Handle); };
            Activated += delegate { ShowPins(); };
            Closed += delegate { StopRecording(); };
            PreviewKeyDown += OnKey;
            PreviewKeyUp += OnKeyUp;
            ((Button)root.FindName("Add")).Click += delegate { AddFolder(); };
            ((Button)root.FindName("ResetFolders")).Click += delegate { ResetFolders(); };
            remove.Click += delegate { RemoveFolder(); };
            folders.SelectionChanged += delegate { remove.IsEnabled = folders.SelectedItem != null; };
            folders.MouseDoubleClick += delegate
            {
                var row = folders.SelectedItem as FolderRow;
                if (row != null && !row.Missing)
                {
                    try { Process.Start("explorer.exe", "\"" + row.FullPath + "\""); }
                    catch (Exception) { }
                }
            };
            folders.PreviewKeyDown += delegate(object o, KeyEventArgs e)
            {
                if (e.Key == Key.Delete && folders.SelectedItem != null) { RemoveFolder(); e.Handled = true; }
                else if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0 && folders.SelectedIndex >= 0)
                {
                    Key k = e.Key == Key.System ? e.SystemKey : e.Key;
                    if (k == Key.Up) { MoveFolder(-1); e.Handled = true; }
                    else if (k == Key.Down) { MoveFolder(1); e.Handled = true; }
                }
            };
            dropZone.DragEnter += OnFolderDragOver;
            dropZone.DragOver += OnFolderDragOver;
            dropZone.DragLeave += delegate { dropZone.BorderBrush = normalDropBorder; };
            dropZone.Drop += OnFolderDrop;

            ShowStartup(startup);
            startup.Click += delegate
            {
                try { SetStartup(startup.IsChecked == true); }
                catch (UnauthorizedAccessException ex) { SetError(ex.Message); }
                catch (IOException ex) { SetError(ex.Message); }
                catch (SecurityException ex) { SetError(ex.Message); }
                ShowStartup(startup);
            };

            ShowHotkey();
            ShowFolders();
            ShowPins();
            if (!app.HotkeyWorks) SetError(Taken);
            else if (app.StartupError != null) SetError("Could not save: " + app.StartupError);
        }

        private void ShowPins()
        {
            int n = app.Settings.Pinned == null ? 0 : app.Settings.Pinned.Count;
            pinsCard.Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed;
            pinCount.Text = n == 1 ? "1 pinned file" : n + " pinned files";
        }

        private void ClearPins()
        {
            if (app.Settings.Pinned == null || app.Settings.Pinned.Count == 0) return;
            app.Settings.Pinned.Clear();
            SaveSettings();
            ShowPins();
        }

        private void SetError(string message)
        {
            error.Text = message ?? "";
            error.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
        }

        private void ShowHotkey()
        {
            hotkey.Content = App.Describe(app.Settings.Modifiers, app.Settings.Key);
        }

        private void ShowFolders()
        {
            var items = new List<FolderRow>(app.Settings.Folders.Count);
            for (int i = 0; i < app.Settings.Folders.Count; i++)
            {
                string p = app.Settings.Folders[i];
                string leaf = "";
                bool exists = false;
                try
                {
                    string norm = NormalizeFolder(p);
                    leaf = Path.GetFileName(norm);
                    if (string.IsNullOrEmpty(leaf)) leaf = norm;
                    exists = Directory.Exists(RecentFiles.ExtendedPath(norm));
                }
                catch (Exception) { leaf = p; }
                items.Add(new FolderRow { FullPath = p, Name = leaf, Missing = !exists });
            }
            folders.ItemsSource = items;
            folderCount.Text = items.Count == 0 ? "No folders" : items.Count == 1 ? "1 folder" : items.Count + " folders";
            remove.IsEnabled = false;
        }

        private void SaveSettings()
        {
            string problem = app.Settings.Save();
            SetError(problem == null ? "" : "Could not save: " + problem);
        }

        private void StartRecording()
        {
            recording = true;
            app.ReleaseHotkey(); // so the current shortcut can be pressed here
            hotkey.Tag = "Recording";
            hotkey.Content = "Press shortcut\u2026";
            SetError("Use Ctrl, Alt or Win with another key. Esc cancels.");
        }

        private void StopRecording()
        {
            if (!recording) return;
            recording = false;
            hotkey.Tag = null;
            SetError(app.ApplyHotkey() ? "" : Taken);
            ShowHotkey();
        }

        private void OnKey(object sender, KeyEventArgs e)
        {
            if (!recording) return;
            e.Handled = true;
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.Escape) { StopRecording(); return; }
            ModifierKeys mods = Keyboard.Modifiers;
            if (Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin)) mods |= ModifierKeys.Windows;
            if (!Settings.IsValidHotkey(mods, key)) return;
            if ((mods & ModifierKeys.Alt) != 0) swallowAltUp = true;

            ModifierKeys oldMods = app.Settings.Modifiers;
            Key oldKey = app.Settings.Key;
            app.Settings.Modifiers = mods;
            app.Settings.Key = key;
            recording = false;
            hotkey.Tag = null;
            if (app.ApplyHotkey()) SaveSettings();
            else
            {
                app.Settings.Modifiers = oldMods;
                app.Settings.Key = oldKey;
                app.ApplyHotkey();
                SetError(App.Describe(mods, key) + " is already used by another app. Try a different one.");
            }
            ShowHotkey();
        }

        private void OnKeyUp(object sender, KeyEventArgs e)
        {
            if (swallowAltUp && e.Key == Key.System)
            {
                swallowAltUp = false;
                e.Handled = true;
            }
        }

        private static string NormalizeFolder(string path)
        {
            try
            {
                string full = Path.GetFullPath(path);
                string root = Path.GetPathRoot(full);
                return full.Length > root.Length ? full.TrimEnd('\\') : full;
            }
            catch (Exception) { return path == null ? "" : path.Trim(); }
        }

        private bool TryAddFolderPath(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string chosen = NormalizeFolder(raw);
            if (chosen.Length == 0) return false;
            if (app.Settings.Folders.Any(f => string.Equals(NormalizeFolder(f), chosen, StringComparison.OrdinalIgnoreCase)))
                return false;
            app.Settings.Folders.Add(chosen);
            return true;
        }

        private void AddFolder()
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            string chosen;
            if (!Native.TryPickFolder(hwnd, "Choose a folder to look in", out chosen))
            {
                using (var dialog = new Forms.FolderBrowserDialog { Description = "Choose a folder to look in" })
                {
                    if (dialog.ShowDialog(new Win32Owner(hwnd)) != Forms.DialogResult.OK) return;
                    chosen = dialog.SelectedPath;
                }
            }
            if (string.IsNullOrEmpty(chosen) || !TryAddFolderPath(chosen)) return;
            SaveSettings();
            ShowFolders();
        }

        private void OnFolderDragOver(object sender, DragEventArgs e)
        {
            bool hasDir = false;
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (paths != null) hasDir = paths.Any(p => Directory.Exists(RecentFiles.ExtendedPath(p)));
            }
            e.Effects = hasDir ? DragDropEffects.Copy : DragDropEffects.None;
            dropZone.BorderBrush = hasDir ? activeDropBorder : normalDropBorder;
            e.Handled = true;
        }

        private void OnFolderDrop(object sender, DragEventArgs e)
        {
            dropZone.BorderBrush = normalDropBorder;
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null) return;
            bool added = false;
            for (int i = 0; i < paths.Length; i++)
            {
                if (Directory.Exists(RecentFiles.ExtendedPath(paths[i])) && TryAddFolderPath(paths[i]))
                    added = true;
            }
            if (!added) return;
            SaveSettings();
            ShowFolders();
        }

        private void MoveFolder(int delta)
        {
            int idx = folders.SelectedIndex;
            int next = idx + delta;
            if (idx < 0 || next < 0 || next >= app.Settings.Folders.Count) return;
            string item = app.Settings.Folders[idx];
            app.Settings.Folders.RemoveAt(idx);
            app.Settings.Folders.Insert(next, item);
            SaveSettings();
            ShowFolders();
            folders.SelectedIndex = next;
            folders.ScrollIntoView(folders.SelectedItem);
        }

        private void RemoveFolder()
        {
            var selected = folders.SelectedItem as FolderRow;
            if (selected == null) return;
            app.Settings.Folders.Remove(selected.FullPath);
            SaveSettings();
            ShowFolders();
        }

        private void ResetFolders()
        {
            app.Settings.Folders = Settings.DefaultFolders();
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
                if (key == null) throw new IOException("Could not open the Windows startup registry key.");
                if (on) key.SetValue(RunName, RunCommand);
                else key.DeleteValue(RunName, false);
            }
        }
    }
}
