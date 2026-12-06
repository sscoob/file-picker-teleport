using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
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
        private const int Count = 5;
        private static readonly TimeSpan Budget = TimeSpan.FromSeconds(2);

        private readonly Settings settings;
        private readonly ListBox list;
        private readonly TextBlock title, status, footer;
        private IntPtr target;
        private bool targetIsDialog, picking;
        private Key pressed;
        private Row mouseDownRow;
        private Point? lastMousePos;
        private volatile int showing;

        public Popup(Settings settings)
        {
            this.settings = settings;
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

            Deactivated += delegate { mouseDownRow = null; Hide(); };
            PreviewKeyDown += OnKey;
            PreviewKeyUp += OnKeyUp;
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
                if (down != null && up == down) Pick(up);
            };
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            // Alt+F4 hides; the window is reused. Shutdown closes it regardless.
            e.Cancel = true;
            Hide();
        }

        public async void Toggle()
        {
            if (picking) return;
            if (IsVisible) { GiveBackFocus(); return; }
            pressed = Key.None;
            mouseDownRow = null;
            lastMousePos = null;
            int mine = ++showing;
            target = Native.GetForegroundWindow();
            targetIsDialog = FileDialogFiller.IsFileDialog(target);
            title.Text = targetIsDialog ? "Teleport a file here" : "Copy a recent file";
            footer.Text = targetIsDialog ? "1–5 or Enter fills the file name     Esc closes" : "1–5 or Enter copies the file     Esc closes";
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
            List<RecentFile> files = await Task.Run(() => RecentFiles.Find(folders, Count, Budget));
            if (mine != showing || !IsVisible) return;
            List<Row> rows = files.Select((f, i) => new Row
            {
                Path = f.Path,
                Number = (i + 1).ToString(),
                Name = System.IO.Path.GetFileName(f.Path),
                Detail = FolderLabel(f.Path) + "  ·  " + Ago(DateTime.UtcNow - f.WhenUtc)
            }).ToList();
            status.Text = rows.Count > 0 ? "" : folders.Count > 0 ? "No files in your folders yet" : "Add a folder in Settings";
            list.ItemsSource = rows;
            list.SelectedIndex = 0;
            UpdateLayout();
            var first = list.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem;
            if (first != null) first.Focus();
            LoadThumbs(rows, mine);
        }

        private void LoadThumbs(List<Row> rows, int mine)
        {
            var thread = new Thread(() =>
            {
                foreach (Row row in rows)
                {
                    if (mine != showing) return;
                    Row r = row;
                    try
                    {
                        // Cloud-only files get an icon: a thumbnail would download them.
                        const int offline = 0x1000, recallOnOpen = 0x40000, recallOnRead = 0x400000;
                        bool cloud = ((int)File.GetAttributes(RecentFiles.ExtendedPath(r.Path)) & (offline | recallOnOpen | recallOnRead)) != 0;
                        ImageSource image = Native.Thumbnail(r.Path, cloud, 96);
                        if (mine != showing) return;
                        Dispatcher.BeginInvoke(new Action(() => r.Thumb = image));
                    }
                    catch (Exception) { } // Non-fatal: row displays cleanly without a thumbnail.
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
        }

        private void OnKey(object sender, KeyEventArgs e)
        {
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key != Key.Escape && key != Key.Enter && NumberOf(key) < 0) return;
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
            else if (key == Key.Enter) Pick(list.SelectedItem as Row);
            else if (number >= 0 && number < list.Items.Count) Pick((Row)list.Items[number]);
        }

        private static int NumberOf(Key key)
        {
            return key >= Key.D1 && key <= Key.D9 ? key - Key.D1 : key >= Key.NumPad1 && key <= Key.NumPad9 ? key - Key.NumPad1 : -1;
        }

        private void GiveBackFocus()
        {
            Native.SetForegroundWindow(target);
            Hide();
        }

        private async void Pick(Row row)
        {
            if (row == null || picking) return;
            IntPtr into = target;
            bool fill = targetIsDialog;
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

        private static string Ago(TimeSpan t)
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
