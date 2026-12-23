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
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace FilePickerTeleport
{
    // Highlights filter tokens inside filenames without extra allocations when not filtering.
    public static class TextHighlight
    {
        private static readonly Brush AccentBrush;

        static TextHighlight()
        {
            var b = new SolidColorBrush(Color.FromRgb(0xFF, 0x5C, 0x1A));
            b.Freeze();
            AccentBrush = b;
        }

        public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached(
            "Text", typeof(string), typeof(TextHighlight), new PropertyMetadata("", OnChanged));

        public static readonly DependencyProperty QueryProperty = DependencyProperty.RegisterAttached(
            "Query", typeof(string), typeof(TextHighlight), new PropertyMetadata("", OnChanged));

        public static string GetText(DependencyObject obj) { return (string)obj.GetValue(TextProperty); }
        public static void SetText(DependencyObject obj, string value) { obj.SetValue(TextProperty, value); }
        public static string GetQuery(DependencyObject obj) { return (string)obj.GetValue(QueryProperty); }
        public static void SetQuery(DependencyObject obj, string value) { obj.SetValue(QueryProperty, value); }

        private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var tb = d as TextBlock;
            if (tb == null) return;
            string text = GetText(tb) ?? "";
            string query = GetQuery(tb) ?? "";
            if (string.IsNullOrWhiteSpace(query) || text.Length == 0)
            {
                tb.Inlines.Clear();
                tb.Text = text;
                return;
            }
            string[] tokens = query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0)
            {
                tb.Inlines.Clear();
                tb.Text = text;
                return;
            }
            var mask = new bool[text.Length];
            bool any = false;
            for (int t = 0; t < tokens.Length; t++)
            {
                string tok = tokens[t];
                int pos = 0;
                while (pos < text.Length)
                {
                    int hit = text.IndexOf(tok, pos, StringComparison.OrdinalIgnoreCase);
                    if (hit < 0) break;
                    any = true;
                    for (int k = hit; k < hit + tok.Length && k < mask.Length; k++) mask[k] = true;
                    pos = hit + tok.Length;
                }
            }
            tb.Inlines.Clear();
            if (!any)
            {
                tb.Text = text;
                return;
            }
            int i = 0;
            while (i < text.Length)
            {
                bool on = mask[i];
                int start = i;
                while (i < text.Length && mask[i] == on) i++;
                var run = new Run(text.Substring(start, i - start));
                if (on)
                {
                    run.Foreground = AccentBrush;
                    run.FontWeight = FontWeights.SemiBold;
                }
                tb.Inlines.Add(run);
            }
        }
    }

    internal sealed class Row : INotifyPropertyChanged
    {
        private ImageSource thumb;
        public event PropertyChangedEventHandler PropertyChanged;

        public string Path { get; set; }
        public long WhenTicks { get; set; }
        public string Number { get; set; }
        public string Name { get; set; }
        public string Query { get; set; }
        public string Detail { get; set; }
        public string Age { get; set; }
        public string Spoken { get { return Number + ", " + Name + ", " + Detail + (string.IsNullOrEmpty(Age) ? "" : ", " + Age); } }
        public ImageSource Thumb
        {
            get { return thumb; }
            set { thumb = value; if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs("Thumb")); }
        }
    }

    internal sealed class Popup : Window
    {
        private const int PageSize = 5, ScanCount = 80, MaxQueryLength = 40, MaxCachedThumbs = 24;
        private static readonly TimeSpan Budget = TimeSpan.FromSeconds(2);

        private sealed class ThumbEntry
        {
            public long WhenTicks;
            public ImageSource Image;
        }

        private readonly Settings settings;
        private readonly Action onHidden;
        private readonly ListBox list;
        private readonly TextBlock title, status, filterText, pageText, modeText, footerAction, footerEsc;
        private readonly Border filterBadge, modeBadge;
        private readonly FrameworkElement pager, footerCopyHint;
        private readonly Button prevPage, nextPage;
        private readonly DispatcherTimer statusTimer, thumbDebounce;
        private readonly Dictionary<string, ThumbEntry> thumbCache = new Dictionary<string, ThumbEntry>(StringComparer.OrdinalIgnoreCase);
        private IntPtr target;
        private DialogKind targetKind;
        private bool picking;
        private Key pressed;
        private Row mouseDownRow;
        private Point? lastMousePos;
        private List<RecentFile> allFiles;
        private List<Row> pendingThumbRows;
        private int folderCount, page;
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
            Width = 532;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.Manual;

            var root = (FrameworkElement)XamlReader.Parse(Theme.Popup);
            Content = root;
            list = (ListBox)root.FindName("List");
            title = (TextBlock)root.FindName("Title");
            status = (TextBlock)root.FindName("Status");
            filterBadge = (Border)root.FindName("FilterBadge");
            filterText = (TextBlock)root.FindName("FilterText");
            modeBadge = (Border)root.FindName("ModeBadge");
            modeText = (TextBlock)root.FindName("ModeText");
            pager = (FrameworkElement)root.FindName("Pager");
            pageText = (TextBlock)root.FindName("PageText");
            prevPage = (Button)root.FindName("PrevPage");
            nextPage = (Button)root.FindName("NextPage");
            footerAction = (TextBlock)root.FindName("FooterAction");
            footerEsc = (TextBlock)root.FindName("FooterEsc");
            footerCopyHint = (FrameworkElement)root.FindName("FooterCopyHint");

            ((Button)root.FindName("ClearFilter")).Click += delegate { if (query.Length > 0) { query = ""; page = 0; ApplyFilter(false); } };
            prevPage.Click += delegate { ChangePage(-1); };
            nextPage.Click += delegate { ChangePage(1); };

            statusTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
            statusTimer.Tick += delegate
            {
                statusTimer.Stop();
                if (IsVisible && allFiles == null) status.Text = "Looking\u2026";
            };

            thumbDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(45) };
            thumbDebounce.Tick += delegate
            {
                thumbDebounce.Stop();
                List<Row> rows = pendingThumbRows;
                pendingThumbRows = null;
                if (IsVisible && rows != null && rows.Count > 0) StartThumbLoad(rows, ++thumbGen);
            };

            Deactivated += delegate { HidePopup(); };
            PreviewKeyDown += OnKey;
            PreviewKeyUp += OnKeyUp;
            PreviewTextInput += OnTextInput;
            PreviewMouseWheel += OnWheel;
            list.AddHandler(Button.ClickEvent, new RoutedEventHandler(OnRowActionClick));
            list.MouseMove += delegate(object o, MouseEventArgs e)
            {
                Point pos = e.GetPosition(list);
                if (lastMousePos.HasValue && pos == lastMousePos.Value) return;
                bool hadPos = lastMousePos.HasValue;
                lastMousePos = pos;
                if (!hadPos) return;
                Row row = RowUnder(e, true);
                if (row != null && list.SelectedItem != row) list.SelectedItem = row;
            };
            list.PreviewMouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e)
            {
                mouseDownRow = RowUnder(e, false);
            };
            list.PreviewMouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e)
            {
                Row down = mouseDownRow;
                mouseDownRow = null;
                Row up = RowUnder(e, false);
                if (down != null && up == down) Pick(up, false, false);
            };
        }

        private void OnRowActionClick(object sender, RoutedEventArgs e)
        {
            var btn = e.OriginalSource as Button;
            if (btn == null) return;
            var row = btn.DataContext as Row;
            if (row == null) return;
            string tag = btn.Tag as string;
            if (tag == "Copy") { e.Handled = true; Pick(row, true, false); }
            else if (tag == "Reveal") { e.Handled = true; Reveal(row); }
        }

        private void OnWheel(object sender, MouseWheelEventArgs e)
        {
            if (allFiles == null) return;
            ChangePage(e.Delta < 0 ? 1 : -1);
            e.Handled = true;
        }

        private void ChangePage(int delta)
        {
            if (allFiles == null) return;
            int total = CountMatches();
            int maxPage = total <= 0 ? 0 : (total - 1) / PageSize;
            int next = Math.Max(0, Math.Min(maxPage, page + delta));
            if (next == page) return;
            page = next;
            ApplyFilter(false);
        }

        private int CountMatches()
        {
            if (allFiles == null) return 0;
            if (query.Length == 0) return allFiles.Count;
            int n = 0;
            for (int i = 0; i < allFiles.Count; i++)
                if (RecentFiles.MatchesQuery(allFiles[i].Path, allFiles[i].Root, query)) n++;
            return n;
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            // Alt+F4 hides; the window is reused. Shutdown closes it regardless.
            e.Cancel = true;
            HidePopup();
        }

        internal void ClearIdleCache()
        {
            thumbCache.Clear();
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
            statusTimer.Stop();
            thumbDebounce.Stop();
            pendingThumbRows = null;
            showing++;
            thumbGen++;
            mouseDownRow = null;
            allFiles = null;
            query = "";
            page = 0;
            filterBadge.Visibility = Visibility.Collapsed;
            pager.Visibility = Visibility.Collapsed;
            list.ItemsSource = null;
            BeginAnimation(OpacityProperty, null);
            if (IsVisible) Hide();
            if (onHidden != null) onHidden();
        }

        public async void Toggle()
        {
            if (picking) return;
            if (IsVisible) { GiveBackFocus(); return; }
            CancelScan();
            statusTimer.Stop();
            thumbDebounce.Stop();
            pendingThumbRows = null;
            pressed = Key.None;
            mouseDownRow = null;
            lastMousePos = null;
            allFiles = null;
            query = "";
            page = 0;
            filterBadge.Visibility = Visibility.Collapsed;
            pager.Visibility = Visibility.Collapsed;
            int mine = ++showing;
            var cts = new CancellationTokenSource();
            scanCts = cts;

            target = Native.GetForegroundWindow();
            // Opened from the tray menu: there is no window to fill or give focus back to.
            if (Native.IsOwnWindow(target)) target = IntPtr.Zero;
            targetKind = FileDialogFiller.Detect(target);
            bool isDialog = targetKind != DialogKind.None;
            title.Text = targetKind == DialogKind.Folder ? "Teleport a folder here"
                : targetKind == DialogKind.File ? "Teleport a file here"
                : "Copy a recent file";
            modeText.Text = targetKind == DialogKind.Folder ? "Folder picker"
                : targetKind == DialogKind.File ? "File dialog"
                : "Clipboard";
            modeBadge.Visibility = Visibility.Visible;
            footerAction.Text = targetKind == DialogKind.Folder ? "fill folder"
                : targetKind == DialogKind.File ? "fill"
                : "copy";
            footerCopyHint.Visibility = isDialog ? Visibility.Visible : Visibility.Collapsed;
            footerEsc.Text = "close";
            list.ItemsSource = null;
            status.Text = "";
            statusTimer.Start();

            BeginAnimation(OpacityProperty, null);
            Opacity = 0;
            Show();
            IntPtr self = new WindowInteropHelper(this).Handle;
            UpdateLayout();
            Native.Place(self, target, isDialog ? Placement.OverWindow : Placement.MiddleOfScreen);
            var fade = new DoubleAnimation(0, 1, new Duration(TimeSpan.FromMilliseconds(85)))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            BeginAnimation(OpacityProperty, fade);
            Native.SetForegroundWindow(self);
            Activate();
            list.Focus();

            List<string> folders = settings.Folders.ToList();
            folderCount = folders.Count;
            List<RecentFile> files = await Task.Run(() => RecentFiles.Find(folders, ScanCount, Budget, cts.Token));
            if (mine != showing || !IsVisible) return;
            statusTimer.Stop();
            allFiles = files;
            ApplyFilter(false);
        }

        private void ApplyFilter(bool debounceThumbs)
        {
            if (query.Length > 0)
            {
                filterText.Text = query;
                filterBadge.Visibility = Visibility.Visible;
                modeBadge.Visibility = Visibility.Collapsed;
                footerEsc.Text = "clear";
            }
            else
            {
                filterBadge.Visibility = Visibility.Collapsed;
                modeBadge.Visibility = Visibility.Visible;
                footerEsc.Text = "close";
            }

            if (allFiles == null) return;
            var matches = new List<RecentFile>(allFiles.Count);
            for (int i = 0; i < allFiles.Count; i++)
            {
                RecentFile f = allFiles[i];
                if (query.Length == 0 || RecentFiles.MatchesQuery(f.Path, f.Root, query)) matches.Add(f);
            }

            int total = matches.Count;
            int maxPage = total <= 0 ? 0 : (total - 1) / PageSize;
            if (page > maxPage) page = maxPage;
            int start = page * PageSize;
            int take = Math.Min(PageSize, Math.Max(0, total - start));

            if (total > PageSize)
            {
                pageText.Text = (start + 1) + "\u2013" + (start + take) + " of " + total;
                prevPage.IsEnabled = page > 0;
                nextPage.IsEnabled = page < maxPage;
                pager.Visibility = Visibility.Visible;
            }
            else pager.Visibility = Visibility.Collapsed;

            DateTime now = DateTime.UtcNow;
            var rows = new List<Row>(take);
            for (int i = 0; i < take; i++)
            {
                RecentFile f = matches[start + i];
                ImageSource cached = null;
                ThumbEntry entry;
                if (thumbCache.TryGetValue(f.Path, out entry) && entry.WhenTicks == f.WhenTicks)
                    cached = entry.Image;
                rows.Add(new Row
                {
                    Path = f.Path,
                    WhenTicks = f.WhenTicks,
                    Number = (i + 1).ToString(),
                    Name = System.IO.Path.GetFileName(f.Path),
                    Query = query,
                    Detail = RecentFiles.RelativeFolder(f.Path, f.Root) + "  \u00B7  " + RecentFiles.FormatSize(f.Size),
                    Age = f.WhenTicks > 0 ? Ago(now - f.WhenUtc) : "",
                    Thumb = cached
                });
            }
            status.Text = rows.Count > 0 ? ""
                : query.Length > 0 ? "No matching files"
                : folderCount > 0 ? "No files in your folders yet"
                : "Add a folder in Settings";
            list.ItemsSource = rows;
            thumbDebounce.Stop();
            pendingThumbRows = null;
            if (rows.Count > 0)
            {
                list.SelectedIndex = 0;
                UpdateLayout();
                var first = list.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem;
                if (first != null) first.Focus();
                if (debounceThumbs)
                {
                    thumbGen++;
                    pendingThumbRows = rows;
                    thumbDebounce.Start();
                }
                else StartThumbLoad(rows, ++thumbGen);
            }
            else thumbGen++;
        }

        private void StartThumbLoad(List<Row> rows, int gen)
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
                            if (image != null)
                            {
                                if (thumbCache.Count >= MaxCachedThumbs) thumbCache.Clear();
                                thumbCache[r.Path] = new ThumbEntry { WhenTicks = r.WhenTicks, Image = image };
                            }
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
            bool changed = false;
            for (int i = 0; i < e.Text.Length; i++)
            {
                char c = e.Text[i];
                if (char.IsControl(c) || (c >= '1' && c <= '5') || (c == ' ' && query.Length == 0)) continue;
                if (query.Length >= MaxQueryLength) break;
                query += c;
                changed = true;
            }
            if (!changed) return;
            page = 0;
            ApplyFilter(true);
            e.Handled = true;
        }

        private void OnKey(object sender, KeyEventArgs e)
        {
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            ModifierKeys mods = Keyboard.Modifiers;
            if ((mods & ModifierKeys.Control) != 0 && !e.IsRepeat && !picking)
            {
                if (key == Key.C)
                {
                    bool pathOnly = (mods & ModifierKeys.Shift) != 0;
                    Pick(list.SelectedItem as Row, true, pathOnly);
                    e.Handled = true;
                    return;
                }
                if (key == Key.E) { Reveal(list.SelectedItem as Row); e.Handled = true; return; }
                if (key == Key.Back && query.Length > 0) { query = ""; page = 0; ApplyFilter(true); e.Handled = true; return; }
            }
            if (key == Key.Back && query.Length > 0)
            {
                query = query.Substring(0, query.Length - 1);
                page = 0;
                ApplyFilter(true);
                e.Handled = true;
                return;
            }
            if (key == Key.Escape && query.Length > 0)
            {
                if (!e.IsRepeat) { query = ""; page = 0; ApplyFilter(false); }
                e.Handled = true;
                return;
            }
            if ((mods & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) == 0)
            {
                if (key == Key.Right || key == Key.PageDown || (key == Key.Tab && (mods & ModifierKeys.Shift) == 0))
                {
                    ChangePage(1);
                    e.Handled = true;
                    return;
                }
                if (key == Key.Left || key == Key.PageUp || (key == Key.Tab && (mods & ModifierKeys.Shift) != 0))
                {
                    ChangePage(-1);
                    e.Handled = true;
                    return;
                }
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
            else if (key == Key.Enter) Pick(list.SelectedItem as Row, false, false);
            else if (number >= 0 && number < list.Items.Count) Pick((Row)list.Items[number], false, false);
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

        private async void Pick(Row row, bool forceCopy, bool pathOnly)
        {
            if (row == null || picking) return;
            IntPtr into = target;
            bool fill = targetKind != DialogKind.None && !forceCopy;
            picking = true;
            try
            {
                // The dialog gets the keyboard back only after its text changed, so a quick Enter cannot open the old file.
                bool exists = await Task.Run(() => File.Exists(RecentFiles.ExtendedPath(row.Path)));
                bool filled = exists && fill && await Task.Run(() => FileDialogFiller.Fill(into, row.Path));
                if (IsVisible) GiveBackFocus();
                if (filled) { await Task.Run(() => FileDialogFiller.Focus(into)); return; }
                if (!exists) { Toast.Show("That file was moved or deleted.", into); return; }
                bool copied = Copy(row.Path, pathOnly);
                Toast.Show(!copied ? "The clipboard is busy. Try again."
                    : pathOnly ? "Copied path. Press Ctrl+V to paste."
                    : fill ? "Could not fill this window. Path copied: press Ctrl+V."
                    : "Copied. Press Ctrl+V to paste.", into);
            }
            finally { picking = false; }
        }

        // Both forms by default, so chat apps paste the file itself and text boxes paste its path.
        // Retries briefly: Windows Clipboard History and clipboard watchers can lock the clipboard for a few ms.
        private static bool Copy(string path, bool pathOnly)
        {
            var data = new DataObject();
            if (!pathOnly) data.SetFileDropList(new StringCollection { path });
            data.SetText(path);
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try { Clipboard.SetDataObject(data, true); return true; }
                catch (COMException) { if (attempt < 4) Thread.Sleep(25); }
            }
            return false;
        }

        private static bool InsideButton(DependencyObject source)
        {
            while (source != null)
            {
                if (source is Button) return true;
                if (source is ListBoxItem) return false;
                if (source is Visual || source is System.Windows.Media.Media3D.Visual3D)
                    source = VisualTreeHelper.GetParent(source);
                else
                    source = LogicalTreeHelper.GetParent(source);
            }
            return false;
        }

        private static Row RowUnder(MouseEventArgs e, bool allowButtons)
        {
            var dep = e.OriginalSource as DependencyObject;
            if (dep == null) return null;
            if (!allowButtons && InsideButton(dep)) return null;
            var element = dep as FrameworkElement;
            if (element == null)
            {
                var content = dep as FrameworkContentElement;
                return content == null ? null : content.DataContext as Row;
            }
            return element.DataContext as Row;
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
                BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, new Duration(TimeSpan.FromMilliseconds(110))));
            };
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.85) };
            timer.Tick += delegate
            {
                timer.Stop();
                var fadeOut = new DoubleAnimation(1, 0, new Duration(TimeSpan.FromMilliseconds(150)));
                fadeOut.Completed += delegate
                {
                    if (current == this) current = null;
                    Close();
                };
                BeginAnimation(OpacityProperty, fadeOut);
            };
            timer.Start();
            Closed += delegate { timer.Stop(); };
        }
    }
}
