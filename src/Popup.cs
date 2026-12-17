using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace FilePickerTeleport
{
    internal sealed class Row : INotifyPropertyChanged
    {
        private ImageSource thumb;
        public event PropertyChangedEventHandler PropertyChanged;

        public string Path { get; set; }
        public string Number { get; set; }
        public string Name { get; set; }
        public string Detail { get; set; }
        public string Spoken { get { return Number + ", " + Name + ", " + Detail; } }
        public ImageSource Thumb
        {
            get { return thumb; }
            set { thumb = value; if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs("Thumb")); }
        }
    }

    internal sealed class Popup : Window
    {
        private const int Count = 5, ScanCount = 50, MaxQueryLength = 40;
        private static readonly TimeSpan Budget = TimeSpan.FromSeconds(2);

        private readonly Settings settings;
        private readonly Action onHidden;
        private readonly ListBox list;
        private readonly TextBlock title, status, footer, filterText;
        private readonly Border filterBadge;
        private readonly Dictionary<string, ImageSource> sessionThumbs = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        private IntPtr target;
        private bool targetIsDialog, picking;
        private Key pressed;
        private Row mouseDownRow;
        private Point? lastMousePos;
        private List<RecentFile> allFiles;
        private int folderCount;
        private string query = "";
        private CancellationTokenSource scanCts;
        private volatile int showing, thumbGen;

        public Popup(Settings settings, Action onHidden)
        {
            this.settings = settings;
            this.onHidden = onHidden;
            Title = "File Picker Teleport";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            Topmost = true;
            Width = 480;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.Manual;

            var root = (FrameworkElement)XamlReader.Parse(Theme.Popup);
            Content = root;
            list = (ListBox)root.FindName("List");
            title = (TextBlock)root.FindName("Title");
            status = (TextBlock)root.FindName("Status");
            footer = (TextBlock)root.FindName("Footer");
            filterBadge = (Border)root.FindName("FilterBadge");
            filterText = (TextBlock)root.FindName("FilterText");

            Deactivated += delegate { HidePopup(); };
            PreviewKeyDown += OnKey;
            PreviewKeyUp += OnKeyUp;
            PreviewTextInput += OnTextInput;
            list.MouseMove += delegate(object o, MouseEventArgs e)
            {
                Point pos = e.GetPosition(list);
                if (lastMousePos.HasValue && pos == lastMousePos.Value) return;
                bool hadPos = lastMousePos.HasValue;
                lastMousePos = pos;
                if (!hadPos) return;
                Row row = RowUnder(e);
                if (row != null) list.SelectedItem = row;
            };
            list.PreviewMouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { mouseDownRow = RowUnder(e); };
            list.PreviewMouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e)
            {
                Row down = mouseDownRow;
                mouseDownRow = null;
                Row up = RowUnder(e);
                if (down != null && up == down) Pick(up, false);
            };
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            // Alt+F4 hides; the window is reused. Shutdown closes it regardless.
            e.Cancel = true;
            HidePopup();
        }

        private void CancelScan()
        {
            if (scanCts == null) return;
            try { scanCts.Cancel(); }
            catch (ObjectDisposedException) { }
            scanCts.Dispose();
            scanCts = null;
        }

        private void HidePopup()
        {
            CancelScan();
            showing++;
            thumbGen++;
            mouseDownRow = null;
            allFiles = null;
            query = "";
            filterBadge.Visibility = Visibility.Collapsed;
            sessionThumbs.Clear();
            list.ItemsSource = null;
            if (IsVisible) Hide();
            if (onHidden != null) onHidden();
        }

        public async void Toggle()
        {
            if (picking) return;
            if (IsVisible) { GiveBackFocus(); return; }
            CancelScan();
            pressed = Key.None;
            mouseDownRow = null;
            lastMousePos = null;
            allFiles = null;
            query = "";
            filterBadge.Visibility = Visibility.Collapsed;
            sessionThumbs.Clear();
            int mine = ++showing;
            var cts = new CancellationTokenSource();
            scanCts = cts;

            target = Native.GetForegroundWindow();
            // Opened from the tray menu: there is no window to fill or give focus back to.
            if (Native.IsOwnWindow(target)) target = IntPtr.Zero;
            targetIsDialog = FileDialogFiller.IsFileDialog(target);
            title.Text = targetIsDialog ? "Teleport a file here" : "Copy a recent file";
            footer.Text = targetIsDialog
                ? "1–5 or Enter fills  ·  Type to filter  ·  Esc closes"
                : "1–5 or Enter copies  ·  Type to filter  ·  Esc closes";
            list.ItemsSource = null;
            status.Text = "Looking…";
            Opacity = 0;
            Show();
            IntPtr self = new WindowInteropHelper(this).Handle;
            UpdateLayout();
            Native.Place(self, target, targetIsDialog ? Placement.OverWindow : Placement.MiddleOfScreen);
            Opacity = 1;
            Native.SetForegroundWindow(self);
            Activate();
            list.Focus();

            List<string> folders = settings.Folders.ToList();
            folderCount = folders.Count;
            List<RecentFile> files = await Task.Run(() => RecentFiles.Find(folders, ScanCount, Budget, cts.Token));
            if (mine != showing || !IsVisible) return;
            allFiles = files;
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            if (query.Length > 0)
            {
                filterText.Text = query;
                filterBadge.Visibility = Visibility.Visible;
            }
            else filterBadge.Visibility = Visibility.Collapsed;

            if (allFiles == null) return;
            DateTime now = DateTime.UtcNow;
            var rows = new List<Row>(Count);
            for (int i = 0; i < allFiles.Count && rows.Count < Count; i++)
            {
                RecentFile f = allFiles[i];
                if (query.Length > 0 && !RecentFiles.MatchesQuery(f.Path, query)) continue;
                ImageSource cached;
                sessionThumbs.TryGetValue(f.Path, out cached);
                rows.Add(new Row
                {
                    Path = f.Path,
                    Number = (rows.Count + 1).ToString(),
                    Name = System.IO.Path.GetFileName(f.Path),
                    Detail = FolderLabel(f.Path) + "  ·  " + RecentFiles.FormatSize(f.Size) + (f.WhenTicks > 0 ? "  ·  " + Ago(now - f.WhenUtc) : ""),
                    Thumb = cached
                });
            }
            status.Text = rows.Count > 0 ? ""
                : query.Length > 0 ? "No matching files"
                : folderCount > 0 ? "No files in your folders yet"
                : "Add a folder in Settings";
            list.ItemsSource = rows;
            if (rows.Count > 0)
            {
                list.SelectedIndex = 0;
                UpdateLayout();
                var first = list.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem;
                if (first != null) first.Focus();
                LoadThumbs(rows, ++thumbGen);
            }
            else thumbGen++;
        }

        private void LoadThumbs(List<Row> rows, int gen)
        {
            List<Row> missing = rows.Where(r => r.Thumb == null).ToList();
            if (missing.Count == 0) return;
            var thread = new Thread(() =>
            {
                foreach (Row row in missing)
                {
                    if (gen != thumbGen) return;
                    Row r = row;
                    try
                    {
                        // Cloud-only files get an icon: a thumbnail would download them.
                        const int offline = 0x1000, recallOnOpen = 0x40000, recallOnRead = 0x400000;
                        bool cloud = ((int)File.GetAttributes(RecentFiles.ExtendedPath(r.Path)) & (offline | recallOnOpen | recallOnRead)) != 0;
                        ImageSource image = Native.Thumbnail(r.Path, cloud, 96);
                        if (gen != thumbGen) return;
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            if (gen != thumbGen) return;
                            if (image != null) sessionThumbs[r.Path] = image;
                            r.Thumb = image;
                        }));
                    }
                    catch (Exception) { } // Non-fatal: row displays cleanly without a thumbnail.
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
        }

        private void OnTextInput(object sender, TextCompositionEventArgs e)
        {
            if (picking || string.IsNullOrEmpty(e.Text)) return;
            // AltGr arrives as Ctrl+Alt and types real characters (@, €, \ on many layouts).
            ModifierKeys mods = Keyboard.Modifiers;
            bool altGr = (mods & (ModifierKeys.Control | ModifierKeys.Alt)) == (ModifierKeys.Control | ModifierKeys.Alt);
            if ((mods & ModifierKeys.Windows) != 0 || (!altGr && (mods & (ModifierKeys.Control | ModifierKeys.Alt)) != 0)) return;
            char c = e.Text[0];
            if (char.IsControl(c) || (c >= '1' && c <= '5') || (c == ' ' && query.Length == 0)) return;
            if (query.Length >= MaxQueryLength) return;
            query += c;
            ApplyFilter();
            e.Handled = true;
        }

        private void OnKey(object sender, KeyEventArgs e)
        {
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            ModifierKeys mods = Keyboard.Modifiers;
            if ((mods & ModifierKeys.Control) != 0 && !e.IsRepeat && !picking)
            {
                if (key == Key.C) { Pick(list.SelectedItem as Row, true); e.Handled = true; return; }
                if (key == Key.E) { Reveal(list.SelectedItem as Row); e.Handled = true; return; }
                if (key == Key.Back && query.Length > 0) { query = ""; ApplyFilter(); e.Handled = true; return; }
            }
            if (key == Key.Back && query.Length > 0)
            {
                query = query.Substring(0, query.Length - 1);
                ApplyFilter();
                e.Handled = true;
                return;
            }
            if (key == Key.Escape && query.Length > 0)
            {
                if (!e.IsRepeat) { query = ""; ApplyFilter(); }
                e.Handled = true;
                return;
            }
            if (key != Key.Escape && key != Key.Enter && NumberOf(key) < 0) return;
            if ((mods & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) != 0) return;
            // Shift+1 types "!" into the filter; it must not pick file 1.
            if ((mods & ModifierKeys.Shift) != 0 && NumberOf(key) >= 0) return;
            if (!e.IsRepeat) pressed = key;
            e.Handled = true;
        }

        // Acts on release, so a held key cannot also type into or submit the dialog.
        private void OnKeyUp(object sender, KeyEventArgs e)
        {
            // Releasing the hotkey's Alt here must not open a window menu.
            if (e.Key == Key.System) e.Handled = true;
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key != pressed || picking) return;
            pressed = Key.None;
            int number = NumberOf(key);
            if (key == Key.Escape) GiveBackFocus();
            else if (key == Key.Enter) Pick(list.SelectedItem as Row, false);
            else if (number >= 0 && number < list.Items.Count) Pick((Row)list.Items[number], false);
        }

        private static int NumberOf(Key key)
        {
            return key >= Key.D1 && key <= Key.D5 ? key - Key.D1 : key >= Key.NumPad1 && key <= Key.NumPad5 ? key - Key.NumPad1 : -1;
        }

        private void GiveBackFocus()
        {
            Native.SetForegroundWindow(target);
            HidePopup();
        }

        private async void Reveal(Row row)
        {
            if (row == null || picking) return;
            string path = row.Path;
            IntPtr into = target;
            picking = true;
            try
            {
                // Off the UI thread: a dead network folder must not freeze the popup.
                bool exists = await Task.Run(() => File.Exists(RecentFiles.ExtendedPath(path)));
                if (!exists)
                {
                    if (IsVisible) GiveBackFocus();
                    Toast.Show("That file was moved or deleted.", into);
                    return;
                }
                // Still the foreground app here, so Explorer (often an existing process) may come to the front.
                const int anyProcess = -1;
                Native.AllowSetForegroundWindow(anyProcess);
                try { Process.Start("explorer.exe", "/select,\"" + path + "\""); }
                catch (Exception) { Toast.Show("Could not open Explorer.", into); }
                HidePopup();
            }
            finally { picking = false; }
        }

        private async void Pick(Row row, bool forceCopy)
        {
            if (row == null || picking) return;
            IntPtr into = target;
            bool fill = targetIsDialog && !forceCopy;
            picking = true;
            try
            {
                // The dialog gets the keyboard back only after its text changed, so a quick Enter cannot open the old file.
                bool exists = await Task.Run(() => File.Exists(RecentFiles.ExtendedPath(row.Path)));
                bool filled = exists && fill && await Task.Run(() => FileDialogFiller.Fill(into, row.Path));
                if (IsVisible) GiveBackFocus();
                if (filled) { await Task.Run(() => FileDialogFiller.Focus(into)); return; }
                if (!exists) { Toast.Show("That file was moved or deleted.", into); return; }
                bool copied = Copy(row.Path);
                Toast.Show(!copied ? "The clipboard is busy. Try again."
                    : fill ? "Could not fill this window. Path copied: press Ctrl+V."
                    : "Copied. Press Ctrl+V to paste.", into);
            }
            finally { picking = false; }
        }

        // Both forms, so chat apps paste the file itself and text boxes paste its path.
        private static bool Copy(string path)
        {
            var data = new DataObject();
            data.SetFileDropList(new StringCollection { path });
            data.SetText(path);
            try { Clipboard.SetDataObject(data, true); return true; }
            catch (COMException) { return false; }
        }

        private static Row RowUnder(MouseEventArgs e)
        {
            var element = e.OriginalSource as FrameworkElement;
            return element == null ? null : element.DataContext as Row;
        }

        internal static string FolderLabel(string path)
        {
            string dir = System.IO.Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(dir)) return "";
            string leaf = System.IO.Path.GetFileName(dir);
            return string.IsNullOrEmpty(leaf) ? dir : leaf;
        }

        internal static string Ago(TimeSpan t)
        {
            if (t.TotalMinutes < 1) return "just now";
            if (t.TotalHours < 1) return (int)t.TotalMinutes + " min ago";
            if (t.TotalDays < 1) return (int)t.TotalHours + " h ago";
            return (int)t.TotalDays + (t.TotalDays < 2 ? " day ago" : " days ago");
        }
    }

    // A small message that never takes focus.
    internal sealed class Toast : Window
    {
        private static Toast current;

        public static void Show(string message, IntPtr near)
        {
            if (current != null) current.Close();
            current = new Toast(message, near);
            current.Show();
        }

        private Toast(string message, IntPtr near)
        {
            Title = message;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            IsHitTestVisible = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            Opacity = 0;
            var root = (FrameworkElement)XamlReader.Parse(Theme.Toast);
            ((TextBlock)root.FindName("Message")).Text = message;
            Content = root;
            Loaded += delegate
            {
                Native.Place(new WindowInteropHelper(this).Handle, near, Placement.BottomOfScreen);
                Opacity = 1;
            };
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            timer.Tick += delegate { timer.Stop(); if (current == this) current = null; Close(); };
            timer.Start();
            Closed += delegate { timer.Stop(); };
        }
    }
}
