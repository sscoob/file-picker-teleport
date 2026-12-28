using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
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
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace FilePickerTeleport
{
    // Highlights literal and fuzzy filter matches inside filenames and folders.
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
            var mask = new bool[text.Length];
            bool any = RecentFiles.FillHighlightMask(text, query, mask);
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
        private bool isChecked;
        public event PropertyChangedEventHandler PropertyChanged;

        public string Path { get; set; }
        public long WhenTicks { get; set; }
        public DateTime WhenUtc { get; set; }
        public long Size { get; set; }
        public bool Pinned { get; set; }
        public bool IsFolderMode { get; set; }
        public string Number { get; set; }
        public string Ext { get; set; }
        public string Badge { get { return isChecked ? "\u2713" : Number; } }
        public bool HasThumb { get { return thumb != null; } }
        public bool Checked
        {
            get { return isChecked; }
            set
            {
                if (isChecked == value) return;
                isChecked = value;
                if (PropertyChanged != null)
                {
                    PropertyChanged(this, new PropertyChangedEventArgs("Checked"));
                    PropertyChanged(this, new PropertyChangedEventArgs("Badge"));
                    PropertyChanged(this, new PropertyChangedEventArgs("Spoken"));
                }
            }
        }
        public string Name { get; set; }
        public string Query { get; set; }
        public string FolderLabel { get; set; }
        public string SizeLabel { get; set; }
        public string Age { get; set; }
        public string Spoken { get { return Number + ", " + (isChecked ? "Selected, " : "") + (Pinned ? "Pinned, " : "") + (IsFolderMode ? "Folder, " : "") + Name + ", " + FolderLabel + SizeLabel + (string.IsNullOrEmpty(Age) ? "" : ", " + Age); } }
        public ImageSource Thumb
        {
            get { return thumb; }
            set
            {
                thumb = value;
                if (PropertyChanged != null)
                {
                    PropertyChanged(this, new PropertyChangedEventArgs("Thumb"));
                    PropertyChanged(this, new PropertyChangedEventArgs("HasThumb"));
                }
            }
        }
    }

    internal sealed class PreviewResult
    {
        public ImageSource Image;
        public string Snippet;
        public string SnippetTitle;
        public string SnippetExt;
        public string Dimensions;
        public bool CloudOnly;
    }

    // Single lazy STA worker for shell thumbnails and Quick Preview (crisp images, dimensions, text & ZIP snippets); exits after 6 s idle.
    internal sealed class ThumbWorker
    {
        private static readonly HashSet<string> DirectImageExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".png", ".jpg", ".jpeg", ".webp", ".bmp", ".gif", ".tif", ".tiff" };

        private sealed class Batch
        {
            public List<Row> Rows;
            public int Gen;
            public string PreviewPath;
            public int PreviewGen;
        }

        private readonly object gate = new object();
        private readonly AutoResetEvent wake = new AutoResetEvent(false);
        private readonly Func<int> currentRowGen;
        private readonly Func<int> currentPreviewGen;
        private readonly Action<Row, ImageSource, int> onRowThumb;
        private readonly Action<PreviewResult, int> onPreviewReady;
        private Batch pending;
        private bool running;

        public ThumbWorker(Func<int> currentRowGen, Func<int> currentPreviewGen,
            Action<Row, ImageSource, int> onRowThumb, Action<PreviewResult, int> onPreviewReady)
        {
            this.currentRowGen = currentRowGen;
            this.currentPreviewGen = currentPreviewGen;
            this.onRowThumb = onRowThumb;
            this.onPreviewReady = onPreviewReady;
        }

        public void RequestRows(List<Row> rows, int gen)
        {
            lock (gate)
            {
                if (pending == null) pending = new Batch();
                pending.Rows = rows;
                pending.Gen = gen;
                EnsureThread();
            }
            wake.Set();
        }

        public void RequestPreview(string path, int gen)
        {
            lock (gate)
            {
                if (pending == null) pending = new Batch();
                pending.PreviewPath = path;
                pending.PreviewGen = gen;
                EnsureThread();
            }
            wake.Set();
        }

        private void EnsureThread()
        {
            if (running) return;
            running = true;
            var t = new Thread(Loop);
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Start();
        }

        private static bool IsDirectLocalImage(string path)
        {
            string ext = Path.GetExtension(path) ?? "";
            return DirectImageExts.Contains(ext) && !RecentFiles.IsCloudOnly(path);
        }

        private static ImageSource LoadRowImage(string path, bool directImage)
        {
            if (directImage)
            {
                try
                {
                    using (var fs = new FileStream(RecentFiles.ExtendedPath(path), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        var bmp = new BitmapImage();
                        bmp.BeginInit();
                        bmp.CacheOption = BitmapCacheOption.OnLoad;
                        bmp.DecodePixelWidth = 96;
                        bmp.StreamSource = fs;
                        bmp.EndInit();
                        bmp.Freeze();
                        return bmp;
                    }
                }
                catch (Exception) { }
            }
            return Native.Thumbnail(path, RecentFiles.IsCloudOnly(path), 96);
        }

        private static PreviewResult LoadPreview(string path)
        {
            var res = new PreviewResult();
            bool cloud = RecentFiles.IsCloudOnly(path);
            res.CloudOnly = cloud;
            if (!cloud)
            {
                string snipTitle;
                string snippet = RecentFiles.ReadTextSnippet(path, out snipTitle);
                if (!string.IsNullOrEmpty(snippet))
                {
                    res.Snippet = snippet;
                    res.SnippetTitle = snipTitle;
                    res.SnippetExt = RecentFiles.ExtensionBadge(path);
                    return res;
                }
                string zipTitle;
                string zipSnip = RecentFiles.ReadZipSnippet(path, out zipTitle);
                if (!string.IsNullOrEmpty(zipSnip))
                {
                    res.Snippet = zipSnip;
                    res.SnippetTitle = zipTitle;
                    res.SnippetExt = "ZIP";
                    return res;
                }
            }
            string ext = Path.GetExtension(path) ?? "";
            if (!cloud && DirectImageExts.Contains(ext))
            {
                try
                {
                    string extPath = RecentFiles.ExtendedPath(path);
                    using (var fs = new FileStream(extPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        int pw = 0, ph = 0;
                        var decoder = BitmapDecoder.Create(fs, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                        if (decoder.Frames.Count > 0)
                        {
                            pw = decoder.Frames[0].PixelWidth;
                            ph = decoder.Frames[0].PixelHeight;
                            if (pw > 0 && ph > 0) res.Dimensions = pw + " \u00D7 " + ph;
                        }
                        fs.Position = 0;
                        var bmp = new BitmapImage();
                        bmp.BeginInit();
                        bmp.CacheOption = BitmapCacheOption.OnLoad;
                        if (ph > pw && ph > 0) bmp.DecodePixelHeight = 320;
                        else bmp.DecodePixelWidth = 320;
                        bmp.StreamSource = fs;
                        bmp.EndInit();
                        bmp.Freeze();
                        res.Image = bmp;
                        return res;
                    }
                }
                catch (Exception) { }
            }
            res.Image = Native.Thumbnail(path, cloud, 256);
            return res;
        }

        private void Loop()
        {
            while (true)
            {
                Batch job;
                lock (gate)
                {
                    job = pending;
                    pending = null;
                }
                if (job == null)
                {
                    if (!wake.WaitOne(6000))
                    {
                        lock (gate)
                        {
                            if (pending == null) { running = false; return; }
                        }
                    }
                    continue;
                }
                if (!string.IsNullOrEmpty(job.PreviewPath) && job.PreviewGen == currentPreviewGen())
                {
                    try
                    {
                        PreviewResult result = LoadPreview(job.PreviewPath);
                        if (job.PreviewGen == currentPreviewGen()) onPreviewReady(result, job.PreviewGen);
                    }
                    catch (Exception) { }
                }
                if (job.Rows != null && job.Gen == currentRowGen())
                {
                    // Pass 1: fast local images (~2 ms each) so they never wait behind slow Shell handlers.
                    var deferred = new List<Row>(job.Rows.Count);
                    for (int i = 0; i < job.Rows.Count; i++)
                    {
                        if (job.Gen != currentRowGen()) break;
                        Row r = job.Rows[i];
                        try
                        {
                            if (IsDirectLocalImage(r.Path))
                            {
                                ImageSource img = LoadRowImage(r.Path, true);
                                if (job.Gen != currentRowGen()) break;
                                onRowThumb(r, img, job.Gen);
                            }
                            else deferred.Add(r);
                        }
                        catch (Exception) { }
                    }
                    // Pass 2: Shell thumbnails / icons for PDFs, docs, videos, and cloud files.
                    for (int i = 0; i < deferred.Count; i++)
                    {
                        if (job.Gen != currentRowGen()) break;
                        Row r = deferred[i];
                        try
                        {
                            ImageSource img = LoadRowImage(r.Path, false);
                            if (job.Gen != currentRowGen()) break;
                            onRowThumb(r, img, job.Gen);
                        }
                        catch (Exception) { }
                    }
                }
            }
        }
    }

    internal sealed class Popup : Window
    {
        private const int PageSize = 5, ScanCount = 80, MaxQueryLength = 40, MaxCachedThumbs = 24, MaxPinned = 20;
        private static readonly TimeSpan Budget = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan RapidReopenWindow = TimeSpan.FromSeconds(15);
        private static readonly Brush DotAccentBrush, DotMutedBrush, ChipCountNormalBrush, ChipCountActiveBrush;

        static Popup()
        {
            DotAccentBrush = FrozenBrush(0xFF, 0x5C, 0x1A);
            DotMutedBrush = FrozenBrush(0x74, 0x74, 0x74);
            ChipCountNormalBrush = FrozenBrush(0x6C, 0x6C, 0x6C);
            ChipCountActiveBrush = FrozenBrush(0xFF, 0x9C, 0x70);
        }

        private static Brush FrozenBrush(byte r, byte g, byte b)
        {
            var br = new SolidColorBrush(Color.FromRgb(r, g, b));
            br.Freeze();
            return br;
        }

        private sealed class ThumbEntry
        {
            public long WhenTicks;
            public ImageSource Image;
        }

        private sealed class ScanOutput
        {
            public List<RecentFile> Files;
            public HashSet<string> DialogExts;
        }

        private readonly Settings settings;
        private readonly Action onHidden;
        private readonly ListBox list;
        private readonly ScaleTransform cardScale;
        private readonly TranslateTransform cardSlide;
        private readonly TextBlock title, status, filterText, pageText, modeText, footerActionKey, footerAction, footerEsc;
        private readonly TextBlock previewName, previewMeta, previewSnippet, previewSnippetExt, previewSnippetTitle;
        private readonly Image previewImage;
        private readonly Border filterBadge, modeBadge, modeDot, previewPane, helpPane, batchBadge, searchHint;
        private readonly FrameworkElement pager, footerCopyHint, footerMultiHint, previewSnippetPane;
        private readonly Button prevPage, nextPage, catAll, catImages, catVideos, catDocs, catDialog, batchGo, clipBanner, previewPathBtn, previewFolder;
        private readonly DispatcherTimer statusTimer, thumbDebounce, refreshBadgeTimer;
        private readonly Dictionary<string, ThumbEntry> thumbCache = new Dictionary<string, ThumbEntry>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> selectedPaths = new List<string>();
        private readonly ThumbWorker thumbWorker;
        private BitmapSource clipboardImage;
        private IntPtr target;
        private DialogKind targetKind;
        private FileCategory category = FileCategory.All;
        private HashSet<string> dialogExts;
        private bool picking, previewOpen, helpOpen, dragging, pressedShift;
        private Key pressed;
        private Row mouseDownRow;
        private Point? lastMousePos, mouseDownPos;
        private List<RecentFile> allFiles, lastFiles;
        private string lastFoldersKey, lastPinnedKey, baseModeText = "";
        private DateTime lastScanUtc;
        private List<Row> pendingThumbRows;
        private string previewBaseMeta = "";
        private int folderCount, page, matchCount;
        private string query = "";
        private CancellationTokenSource scanCts;
        private volatile int showing, thumbGen, previewGen;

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
            Width = 564;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.Manual;

            var root = (FrameworkElement)XamlReader.Parse(Theme.Popup);
            Content = root;
            cardScale = (ScaleTransform)root.FindName("CardScale");
            cardSlide = (TranslateTransform)root.FindName("CardSlide");
            list = (ListBox)root.FindName("List");
            title = (TextBlock)root.FindName("Title");
            status = (TextBlock)root.FindName("Status");
            filterBadge = (Border)root.FindName("FilterBadge");
            filterText = (TextBlock)root.FindName("FilterText");
            searchHint = (Border)root.FindName("SearchHint");
            modeBadge = (Border)root.FindName("ModeBadge");
            modeDot = (Border)root.FindName("ModeDot");
            modeText = (TextBlock)root.FindName("ModeText");
            pager = (FrameworkElement)root.FindName("Pager");
            pageText = (TextBlock)root.FindName("PageText");
            prevPage = (Button)root.FindName("PrevPage");
            nextPage = (Button)root.FindName("NextPage");
            footerActionKey = (TextBlock)root.FindName("FooterActionKey");
            footerAction = (TextBlock)root.FindName("FooterAction");
            footerEsc = (TextBlock)root.FindName("FooterEsc");
            footerCopyHint = (FrameworkElement)root.FindName("FooterCopyHint");
            footerMultiHint = (FrameworkElement)root.FindName("FooterMultiHint");
            catAll = (Button)root.FindName("CatAll");
            catImages = (Button)root.FindName("CatImages");
            catVideos = (Button)root.FindName("CatVideos");
            catDocs = (Button)root.FindName("CatDocs");
            catDialog = (Button)root.FindName("CatDialog");
            clipBanner = (Button)root.FindName("ClipBanner");
            batchBadge = (Border)root.FindName("BatchBadge");
            batchGo = (Button)root.FindName("BatchGo");
            helpPane = (Border)root.FindName("HelpPane");
            previewPane = (Border)root.FindName("PreviewPane");
            previewImage = (Image)root.FindName("PreviewImage");
            previewSnippetPane = (FrameworkElement)root.FindName("PreviewSnippetPane");
            previewSnippet = (TextBlock)root.FindName("PreviewSnippet");
            previewSnippetExt = (TextBlock)root.FindName("PreviewSnippetExt");
            previewSnippetTitle = (TextBlock)root.FindName("PreviewSnippetTitle");
            previewName = (TextBlock)root.FindName("PreviewName");
            previewMeta = (TextBlock)root.FindName("PreviewMeta");
            previewPathBtn = (Button)root.FindName("PreviewPathBtn");
            previewFolder = (Button)root.FindName("PreviewFolder");

            thumbWorker = new ThumbWorker(
                () => thumbGen,
                () => previewGen,
                (r, img, gen) => Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (gen != thumbGen) return;
                    if (img != null)
                    {
                        if (thumbCache.Count >= MaxCachedThumbs) thumbCache.Clear();
                        thumbCache[r.Path] = new ThumbEntry { WhenTicks = r.WhenTicks, Image = img };
                    }
                    r.Thumb = img;
                })),
                (res, gen) => Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (gen != previewGen || !previewOpen || res == null) return;
                    string meta = previewBaseMeta;
                    if (!string.IsNullOrEmpty(res.Dimensions))
                        meta = res.Dimensions + "  \u00B7  " + meta;
                    if (res.CloudOnly)
                        meta = meta + "  \u00B7  Cloud only";
                    previewMeta.Text = meta;
                    if (!string.IsNullOrEmpty(res.Snippet))
                    {
                        previewImage.Source = null;
                        previewImage.Visibility = Visibility.Collapsed;
                        previewSnippetTitle.Text = string.IsNullOrEmpty(res.SnippetTitle) ? "Snippet" : res.SnippetTitle;
                        previewSnippetExt.Text = res.SnippetExt ?? "TXT";
                        previewSnippet.Text = res.Snippet;
                        previewSnippetPane.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        previewSnippet.Text = "";
                        previewSnippetPane.Visibility = Visibility.Collapsed;
                        previewImage.Source = res.Image;
                        previewImage.Visibility = Visibility.Visible;
                    }
                })));

            ((Button)root.FindName("ClearFilter")).Click += delegate { if (query.Length > 0) { query = ""; page = 0; ApplyFilter(false); } };
            ((Button)root.FindName("ClearBatch")).Click += delegate { ClearSelection(); };
            ((Button)root.FindName("PreviewOpen")).Click += delegate { OpenDefault(list.SelectedItem as Row); };
            ((Button)root.FindName("PreviewCopyPath")).Click += delegate
            {
                var r = list.SelectedItem as Row;
                if (targetKind == DialogKind.Folder) PickFolder(r, true);
                else Pick(r, true, true);
            };
            previewFolder.Click += delegate { PickFolder(list.SelectedItem as Row, false); };
            previewPathBtn.Click += delegate
            {
                var r = list.SelectedItem as Row;
                if (targetKind == DialogKind.Folder) PickFolder(r, true);
                else Pick(r, true, true);
            };
            clipBanner.Click += delegate { SaveAndPickClipboardImage(); };
            batchGo.Click += delegate { if (selectedPaths.Count > 0) PickBatch(false, false); };
            prevPage.Click += delegate { ChangePage(-1); };
            nextPage.Click += delegate { ChangePage(1); };
            catAll.Click += delegate { SetCategory(FileCategory.All); };
            catImages.Click += delegate { SetCategory(FileCategory.Images); };
            catVideos.Click += delegate { SetCategory(FileCategory.Videos); };
            catDocs.Click += delegate { SetCategory(FileCategory.Docs); };
            catDialog.Click += delegate { SetCategory(FileCategory.Dialog); };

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
                if (IsVisible && rows != null && rows.Count > 0) RequestRowThumbs(rows, ++thumbGen);
            };

            refreshBadgeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(950) };
            refreshBadgeTimer.Tick += delegate
            {
                refreshBadgeTimer.Stop();
                if (IsVisible) modeText.Text = baseModeText;
            };

            Deactivated += delegate { if (!dragging) HidePopup(); };
            PreviewKeyDown += OnKey;
            PreviewKeyUp += OnKeyUp;
            PreviewTextInput += OnTextInput;
            PreviewMouseWheel += OnWheel;
            list.SelectionChanged += delegate { if (previewOpen) UpdatePreview(list.SelectedItem as Row); };
            list.AddHandler(Button.ClickEvent, new RoutedEventHandler(OnRowActionClick));
            list.MouseMove += delegate(object o, MouseEventArgs e)
            {
                Point pos = e.GetPosition(list);
                if (e.LeftButton == MouseButtonState.Pressed && mouseDownRow != null && mouseDownPos.HasValue && !picking && !dragging)
                {
                    if (Math.Abs(pos.X - mouseDownPos.Value.X) >= 8 || Math.Abs(pos.Y - mouseDownPos.Value.Y) >= 8)
                    {
                        Row dragRow = mouseDownRow;
                        mouseDownRow = null;
                        mouseDownPos = null;
                        StartDrag(dragRow);
                        return;
                    }
                }
                if (lastMousePos.HasValue && pos == lastMousePos.Value) return;
                bool hadPos = lastMousePos.HasValue;
                lastMousePos = pos;
                if (!hadPos) return;
                Row row = RowUnder(e, true);
                if (row != null && list.SelectedItem != row)
                {
                    int idx = list.Items.IndexOf(row);
                    if (idx >= 0) SelectAndFocus(idx);
                }
            };
            list.PreviewMouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e)
            {
                mouseDownRow = RowUnder(e, false);
                mouseDownPos = mouseDownRow != null ? (Point?)e.GetPosition(list) : null;
            };
            list.PreviewMouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e)
            {
                Row down = mouseDownRow;
                mouseDownRow = null;
                mouseDownPos = null;
                Row up = RowUnder(e, false);
                if (down == null || up != down) return;
                if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
                {
                    ToggleSelect(up);
                    e.Handled = true;
                }
                else Pick(up, false, false);
            };
        }

        private void StartDrag(Row row)
        {
            if (row == null || picking || dragging) return;
            var paths = new List<string>();
            if (selectedPaths.Count > 0)
            {
                for (int i = 0; i < selectedPaths.Count; i++)
                    if (File.Exists(RecentFiles.ExtendedPath(selectedPaths[i]))) paths.Add(selectedPaths[i]);
            }
            else if (File.Exists(RecentFiles.ExtendedPath(row.Path)))
            {
                paths.Add(row.Path);
            }
            if (paths.Count == 0) return;

            var drop = new StringCollection();
            for (int i = 0; i < paths.Count; i++) drop.Add(paths[i]);
            var data = new DataObject();
            data.SetFileDropList(drop);
            data.SetText(string.Join(Environment.NewLine, paths));

            dragging = true;
            BeginAnimation(OpacityProperty, null);
            Opacity = 0.32;
            try { DragDrop.DoDragDrop(list, data, DragDropEffects.Copy); }
            catch (Exception) { }
            finally
            {
                dragging = false;
                Opacity = 1;
                HidePopup();
            }
        }

        private void SetCategory(FileCategory next)
        {
            if (next == FileCategory.Dialog && (dialogExts == null || dialogExts.Count == 0)) return;
            if (category == next) return;
            category = next;
            page = 0;
            UpdateCategoryChips();
            ApplyFilter(false);
        }

        private static void SetChipVisual(Button btn, string label, int count, bool active, bool showCount)
        {
            btn.Tag = active ? "Active" : null;
            btn.Opacity = (!active && showCount && count == 0) ? 0.58 : 1.0;
            if (!showCount || count <= 0)
            {
                btn.Content = label;
                return;
            }
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(new TextBlock
            {
                Text = count.ToString(CultureInfo.InvariantCulture),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = active ? ChipCountActiveBrush : ChipCountNormalBrush,
                Margin = new Thickness(5, 0.5, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            btn.Content = sp;
        }

        private void UpdateCategoryChips()
        {
            bool hasFiles = allFiles != null;
            int cAll = 0, cImg = 0, cVid = 0, cDoc = 0, cDlg = 0;
            if (hasFiles)
            {
                cAll = allFiles.Count;
                for (int i = 0; i < allFiles.Count; i++)
                {
                    string p = allFiles[i].Path;
                    if (RecentFiles.MatchesCategory(p, FileCategory.Images)) cImg++;
                    if (RecentFiles.MatchesCategory(p, FileCategory.Videos)) cVid++;
                    if (RecentFiles.MatchesCategory(p, FileCategory.Docs)) cDoc++;
                    if (dialogExts != null && RecentFiles.MatchesCategory(p, FileCategory.Dialog, dialogExts)) cDlg++;
                }
            }
            SetChipVisual(catAll, "All", cAll, category == FileCategory.All, hasFiles);
            SetChipVisual(catImages, "Images", cImg, category == FileCategory.Images, hasFiles);
            SetChipVisual(catVideos, "Videos", cVid, category == FileCategory.Videos, hasFiles);
            SetChipVisual(catDocs, "Docs", cDoc, category == FileCategory.Docs, hasFiles);
            if (dialogExts != null && dialogExts.Count > 0 && cDlg > 0)
            {
                catDialog.Visibility = Visibility.Visible;
                string extList = string.Join(", ", dialogExts.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).Take(6));
                if (dialogExts.Count > 6) extList += ", \u2026";
                catDialog.ToolTip = "Matches this dialog: " + extList + " (Ctrl+5)";
                SetChipVisual(catDialog, "Match", cDlg, category == FileCategory.Dialog, true);
            }
            else
            {
                catDialog.Visibility = Visibility.Collapsed;
                if (category == FileCategory.Dialog) category = FileCategory.All;
            }
        }

        private void UpdateSearchBarVisibility()
        {
            filterBadge.Visibility = query.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            searchHint.Visibility = (query.Length == 0 && selectedPaths.Count == 0) ? Visibility.Visible : Visibility.Collapsed;
        }

        private void SelectAndFocus(int index)
        {
            if (index < 0 || index >= list.Items.Count) return;
            list.SelectedIndex = index;
            if (!IsVisible) return;
            UpdateLayout();
            var item = list.ItemContainerGenerator.ContainerFromIndex(index) as ListBoxItem;
            if (item != null) item.Focus();
            else list.Focus();
        }

        private void ToggleHelp()
        {
            helpOpen = !helpOpen;
            if (helpOpen)
            {
                if (previewOpen) TogglePreview();
                helpPane.Visibility = Visibility.Visible;
                UpdateLayout();
                Native.KeepOnScreen(new WindowInteropHelper(this).Handle);
            }
            else
            {
                helpPane.Visibility = Visibility.Collapsed;
            }
            UpdateFooterEsc();
        }

        private void TogglePreview()
        {
            var row = list.SelectedItem as Row;
            if (!previewOpen && row == null) return;
            previewOpen = !previewOpen;
            if (previewOpen)
            {
                if (helpOpen)
                {
                    helpOpen = false;
                    helpPane.Visibility = Visibility.Collapsed;
                }
                previewPane.Visibility = Visibility.Visible;
                UpdatePreview(row);
                UpdateLayout();
                Native.KeepOnScreen(new WindowInteropHelper(this).Handle);
            }
            else
            {
                previewGen++;
                previewImage.Source = null;
                previewSnippet.Text = "";
                previewSnippetPane.Visibility = Visibility.Collapsed;
                previewPane.Visibility = Visibility.Collapsed;
            }
            UpdateFooterEsc();
        }

        private void UpdatePreview(Row row)
        {
            if (!previewOpen) return;
            if (row == null)
            {
                previewGen++;
                previewImage.Source = null;
                previewSnippet.Text = "";
                previewSnippetPane.Visibility = Visibility.Collapsed;
                previewPane.Visibility = Visibility.Collapsed;
                previewOpen = false;
                UpdateFooterEsc();
                return;
            }
            previewName.Text = targetKind == DialogKind.Folder ? System.IO.Path.GetFileName(row.Path) : row.Name;
            string stamp = row.WhenUtc > DateTime.MinValue
                ? row.WhenUtc.ToLocalTime().ToString("MMM d, yyyy  h:mm tt", CultureInfo.InvariantCulture)
                : "";
            previewBaseMeta = RecentFiles.FormatSize(row.Size) + (stamp.Length > 0 ? "  \u00B7  " + stamp : "");
            previewMeta.Text = previewBaseMeta;
            previewPathBtn.Content = targetKind == DialogKind.Folder ? (System.IO.Path.GetDirectoryName(row.Path) ?? row.Path) : row.Path;
            previewFolder.Visibility = targetKind == DialogKind.Folder ? Visibility.Collapsed : Visibility.Visible;
            previewFolder.ToolTip = targetKind == DialogKind.File
                ? "Teleport parent folder into dialog (Shift+Enter)"
                : "Copy parent folder path (Shift+Enter)";
            previewSnippet.Text = "";
            previewSnippetPane.Visibility = Visibility.Collapsed;
            previewImage.Visibility = Visibility.Visible;
            previewImage.Source = row.Thumb;
            thumbWorker.RequestPreview(row.Path, ++previewGen);
        }

        private void ToggleSelect(Row row)
        {
            if (row == null || picking) return;
            int idx = selectedPaths.FindIndex(p => string.Equals(p, row.Path, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
            {
                selectedPaths.RemoveAt(idx);
                row.Checked = false;
            }
            else
            {
                selectedPaths.Add(row.Path);
                row.Checked = true;
            }
            UpdateBatchUi();
        }

        private void ClearSelection()
        {
            if (selectedPaths.Count == 0) return;
            selectedPaths.Clear();
            var rows = list.ItemsSource as IEnumerable<Row>;
            if (rows != null)
            {
                foreach (Row r in rows) r.Checked = false;
            }
            UpdateBatchUi();
        }

        private void UpdateBatchUi()
        {
            int n = selectedPaths.Count;
            if (n > 0)
            {
                string verb = targetKind == DialogKind.File ? "Fill " : "Copy ";
                batchGo.Content = verb + n + (n == 1 ? " file" : " files");
                batchBadge.Visibility = Visibility.Visible;
                footerActionKey.Text = "Enter";
                footerAction.Text = targetKind == DialogKind.File ? "fill " + n : "copy " + n;
            }
            else
            {
                batchBadge.Visibility = Visibility.Collapsed;
                footerActionKey.Text = "1\u20135";
                footerAction.Text = targetKind == DialogKind.Folder ? "fill folder"
                    : targetKind == DialogKind.File ? "fill"
                    : "copy";
            }
            UpdateFooterEsc();
            UpdateSearchBarVisibility();
        }

        private void UpdateFooterEsc()
        {
            footerEsc.Text = helpOpen ? "close help"
                : previewOpen ? "close preview"
                : selectedPaths.Count > 0 ? "clear batch"
                : query.Length > 0 ? "clear"
                : category != FileCategory.All ? "all files"
                : "close";
        }

        private void TogglePin(Row row)
        {
            if (row == null || allFiles == null) return;
            if (settings.Pinned == null) settings.Pinned = new List<string>();
            int existing = settings.Pinned.FindIndex(p => string.Equals(p, row.Path, StringComparison.OrdinalIgnoreCase));
            bool nowPinned;
            if (existing >= 0)
            {
                settings.Pinned.RemoveAt(existing);
                nowPinned = false;
            }
            else
            {
                if (settings.Pinned.Count >= MaxPinned) settings.Pinned.RemoveAt(settings.Pinned.Count - 1);
                settings.Pinned.Insert(0, row.Path);
                nowPinned = true;
            }
            settings.Save();
            for (int i = 0; i < allFiles.Count; i++)
            {
                if (string.Equals(allFiles[i].Path, row.Path, StringComparison.OrdinalIgnoreCase))
                {
                    allFiles[i].Pinned = nowPinned;
                    break;
                }
            }
            SortAllFiles();
            if (nowPinned) page = 0;
            lastFiles = allFiles;
            lastPinnedKey = JoinKey(settings.Pinned);
            ApplyFilter(false);
        }

        private void SortAllFiles()
        {
            if (allFiles == null) return;
            var pinOrder = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (settings.Pinned != null)
            {
                for (int i = 0; i < settings.Pinned.Count; i++)
                    if (!pinOrder.ContainsKey(settings.Pinned[i])) pinOrder[settings.Pinned[i]] = i;
            }
            allFiles.Sort((a, b) =>
            {
                int pa, pb;
                bool aPin = pinOrder.TryGetValue(a.Path, out pa);
                bool bPin = pinOrder.TryGetValue(b.Path, out pb);
                if (aPin != bPin) return aPin ? -1 : 1;
                if (aPin) return pa.CompareTo(pb);
                int t = b.WhenTicks.CompareTo(a.WhenTicks);
                return t != 0 ? t : StringComparer.OrdinalIgnoreCase.Compare(a.Path, b.Path);
            });
        }

        private void OnRowActionClick(object sender, RoutedEventArgs e)
        {
            var btn = e.OriginalSource as Button;
            if (btn == null) return;
            var row = btn.DataContext as Row;
            if (row == null) return;
            string tag = btn.Tag as string;
            if (tag == "Pin") { e.Handled = true; TogglePin(row); }
            else if (tag == "Copy")
            {
                e.Handled = true;
                if (targetKind == DialogKind.Folder) PickFolder(row, true);
                else Pick(row, true, false);
            }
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
            int maxPage = matchCount <= 0 ? 0 : (matchCount - 1) / PageSize;
            int next = Math.Max(0, Math.Min(maxPage, page + delta));
            if (next == page) return;
            page = next;
            ApplyFilter(false);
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

        private static string JoinKey(IList<string> items)
        {
            return items == null || items.Count == 0 ? "" : string.Join("\n", items);
        }

        private static bool SameFileList(List<RecentFile> a, List<RecentFile> b)
        {
            if (a == null || b == null || a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                RecentFile x = a[i], y = b[i];
                if (x.WhenTicks != y.WhenTicks || x.Size != y.Size || x.Pinned != y.Pinned ||
                    !string.Equals(x.Path, y.Path, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
            return true;
        }

        private void HidePopup()
        {
            CancelScan();
            statusTimer.Stop();
            thumbDebounce.Stop();
            refreshBadgeTimer.Stop();
            pendingThumbRows = null;
            showing++;
            thumbGen++;
            previewGen++;
            mouseDownRow = null;
            mouseDownPos = null;
            allFiles = null;
            dialogExts = null;
            selectedPaths.Clear();
            query = "";
            category = FileCategory.All;
            previewOpen = false;
            helpOpen = false;
            pressedShift = false;
            page = 0;
            matchCount = 0;
            filterBadge.Visibility = Visibility.Collapsed;
            batchBadge.Visibility = Visibility.Collapsed;
            searchHint.Visibility = Visibility.Visible;
            pager.Visibility = Visibility.Collapsed;
            helpPane.Visibility = Visibility.Collapsed;
            previewPane.Visibility = Visibility.Collapsed;
            previewImage.Source = null;
            previewSnippet.Text = "";
            previewSnippetPane.Visibility = Visibility.Collapsed;
            ClearClipboardBanner();
            UpdateCategoryChips();
            list.ItemsSource = null;
            BeginAnimation(OpacityProperty, null);
            cardSlide.BeginAnimation(TranslateTransform.YProperty, null);
            cardScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            cardScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            if (IsVisible) Hide();
            if (onHidden != null) onHidden();
        }

        private static ScanOutput ScanWithPins(List<string> folders, List<string> pinnedPaths,
            IntPtr scanTarget, DialogKind scanKind, CancellationToken token)
        {
            HashSet<string> exts = scanKind == DialogKind.File ? FileDialogFiller.GetDialogExtensions(scanTarget) : null;
            List<RecentFile> scanned = RecentFiles.Find(folders, ScanCount, Budget, token);
            if (token.IsCancellationRequested || pinnedPaths.Count == 0)
                return new ScanOutput { Files = scanned, DialogExts = exts };
            var byPath = new Dictionary<string, RecentFile>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < scanned.Count; i++) byPath[scanned[i].Path] = scanned[i];
            var merged = new List<RecentFile>(scanned.Count + pinnedPaths.Count);
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < pinnedPaths.Count; i++)
            {
                string p = pinnedPaths[i];
                if (string.IsNullOrWhiteSpace(p) || !used.Add(p)) continue;
                RecentFile existing;
                if (byPath.TryGetValue(p, out existing))
                {
                    existing.Pinned = true;
                    merged.Add(existing);
                }
                else
                {
                    RecentFile inspected = RecentFiles.InspectFile(p, true);
                    if (inspected != null) merged.Add(inspected);
                }
            }
            for (int i = 0; i < scanned.Count; i++)
            {
                if (used.Add(scanned[i].Path)) merged.Add(scanned[i]);
            }
            return new ScanOutput { Files = merged, DialogExts = exts };
        }

        public async void Toggle()
        {
            if (picking || dragging) return;
            if (IsVisible) { GiveBackFocus(); return; }
            CancelScan();
            statusTimer.Stop();
            thumbDebounce.Stop();
            refreshBadgeTimer.Stop();
            pendingThumbRows = null;
            pressed = Key.None;
            pressedShift = false;
            mouseDownRow = null;
            mouseDownPos = null;
            lastMousePos = null;
            allFiles = null;
            dialogExts = null;
            selectedPaths.Clear();
            query = "";
            category = FileCategory.All;
            previewOpen = false;
            helpOpen = false;
            page = 0;
            matchCount = 0;
            filterBadge.Visibility = Visibility.Collapsed;
            batchBadge.Visibility = Visibility.Collapsed;
            searchHint.Visibility = Visibility.Visible;
            pager.Visibility = Visibility.Collapsed;
            helpPane.Visibility = Visibility.Collapsed;
            previewPane.Visibility = Visibility.Collapsed;
            previewImage.Source = null;
            previewSnippet.Text = "";
            previewSnippetPane.Visibility = Visibility.Collapsed;
            ClearClipboardBanner();
            int mine = ++showing;
            var cts = new CancellationTokenSource();
            scanCts = cts;

            target = Native.GetForegroundWindow();
            // Opened from the tray menu: there is no window to fill or give focus back to.
            if (Native.IsOwnWindow(target)) target = IntPtr.Zero;
            targetKind = FileDialogFiller.Detect(target);
            bool isDialog = targetKind != DialogKind.None;

            // Start scanning immediately so it overlaps with WPF window layout, placement, and entrance animation.
            List<string> folders = settings.Folders.ToList();
            List<string> pinnedPaths = settings.Pinned != null ? settings.Pinned.ToList() : new List<string>();
            folderCount = folders.Count;
            string foldersKey = JoinKey(folders), pinnedKey = JoinKey(pinnedPaths);
            IntPtr scanTarget = target;
            DialogKind scanKind = targetKind;
            Task<ScanOutput> scanTask = Task.Run(() => ScanWithPins(folders, pinnedPaths, scanTarget, scanKind, cts.Token));

            title.Text = targetKind == DialogKind.Folder ? "Teleport a folder here"
                : targetKind == DialogKind.File ? "Teleport a file here"
                : "Copy a recent file";
            baseModeText = targetKind == DialogKind.Folder ? "Folder picker"
                : targetKind == DialogKind.File ? "File dialog"
                : "Clipboard";
            modeText.Text = baseModeText;
            modeDot.Background = isDialog ? DotAccentBrush : DotMutedBrush;
            modeBadge.Visibility = Visibility.Visible;
            footerActionKey.Text = "1\u20135";
            footerAction.Text = targetKind == DialogKind.Folder ? "fill folder"
                : targetKind == DialogKind.File ? "fill"
                : "copy";
            footerCopyHint.Visibility = isDialog ? Visibility.Visible : Visibility.Collapsed;
            footerMultiHint.Visibility = targetKind == DialogKind.Folder ? Visibility.Collapsed : Visibility.Visible;
            UpdateFooterEsc();
            DetectClipboardImage();

            // Rapid reopen within 15 s: paint cached rows on frame 1 (0 ms) while background scan revalidates.
            bool usedCache = lastFiles != null && (DateTime.UtcNow - lastScanUtc) < RapidReopenWindow
                && string.Equals(foldersKey, lastFoldersKey, StringComparison.OrdinalIgnoreCase)
                && string.Equals(pinnedKey, lastPinnedKey, StringComparison.OrdinalIgnoreCase);
            if (usedCache)
            {
                allFiles = lastFiles;
                UpdateCategoryChips();
                ApplyFilter(false);
            }
            else
            {
                UpdateCategoryChips();
                list.ItemsSource = null;
                status.Text = "";
                statusTimer.Start();
            }

            BeginAnimation(OpacityProperty, null);
            cardSlide.BeginAnimation(TranslateTransform.YProperty, null);
            cardScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            cardScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            Opacity = 0;
            cardSlide.Y = 6;
            cardScale.ScaleX = 0.985;
            cardScale.ScaleY = 0.985;
            Show();
            IntPtr self = new WindowInteropHelper(this).Handle;
            UpdateLayout();
            Native.Place(self, target, isDialog ? Placement.OverWindow : Placement.MiddleOfScreen);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, new Duration(TimeSpan.FromMilliseconds(115))) { EasingFunction = ease });
            cardSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(6, 0, new Duration(TimeSpan.FromMilliseconds(130))) { EasingFunction = ease });
            cardScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.985, 1, new Duration(TimeSpan.FromMilliseconds(130))) { EasingFunction = ease });
            cardScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.985, 1, new Duration(TimeSpan.FromMilliseconds(130))) { EasingFunction = ease });
            Native.SetForegroundWindow(self);
            Activate();
            if (usedCache && list.Items.Count > 0) SelectAndFocus(0);
            else list.Focus();

            ScanOutput output = await scanTask;
            if (mine != showing || !IsVisible) return;
            statusTimer.Stop();
            lastFiles = output.Files;
            lastFoldersKey = foldersKey;
            lastPinnedKey = pinnedKey;
            lastScanUtc = DateTime.UtcNow;
            bool hadDialogChip = catDialog.Visibility == Visibility.Visible;
            dialogExts = output.DialogExts;
            if (usedCache && SameFileList(allFiles, output.Files))
            {
                UpdateCategoryChips();
                if (hadDialogChip == (catDialog.Visibility == Visibility.Visible)) return;
            }
            allFiles = output.Files;
            UpdateCategoryChips();
            ApplyFilter(false);
        }

        private void ApplyFilter(bool debounceThumbs)
        {
            if (query.Length > 0) filterText.Text = query;
            UpdateSearchBarVisibility();
            UpdateFooterEsc();

            if (allFiles == null) return;
            List<RecentFile> matches;
            if (query.Length == 0)
            {
                matches = new List<RecentFile>(allFiles.Count);
                for (int i = 0; i < allFiles.Count; i++)
                {
                    RecentFile f = allFiles[i];
                    if (RecentFiles.MatchesCategory(f.Path, category, dialogExts)) matches.Add(f);
                }
            }
            else
            {
                var scored = new List<KeyValuePair<RecentFile, int>>(allFiles.Count);
                for (int i = 0; i < allFiles.Count; i++)
                {
                    RecentFile f = allFiles[i];
                    if (!RecentFiles.MatchesCategory(f.Path, category, dialogExts)) continue;
                    int score = RecentFiles.MatchScore(f.Path, f.Root, query);
                    if (score > 0) scored.Add(new KeyValuePair<RecentFile, int>(f, score));
                }
                scored.Sort((a, b) =>
                {
                    if (a.Key.Pinned != b.Key.Pinned) return a.Key.Pinned ? -1 : 1;
                    int s = b.Value.CompareTo(a.Value);
                    if (s != 0) return s;
                    int t = b.Key.WhenTicks.CompareTo(a.Key.WhenTicks);
                    return t != 0 ? t : StringComparer.OrdinalIgnoreCase.Compare(a.Key.Path, b.Key.Path);
                });
                matches = new List<RecentFile>(scored.Count);
                for (int i = 0; i < scored.Count; i++) matches.Add(scored[i].Key);
            }

            bool folderMode = targetKind == DialogKind.Folder;
            if (folderMode) matches = RecentFiles.DedupeByFolder(matches);

            int total = matches.Count;
            matchCount = total;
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
                if (!folderMode && thumbCache.TryGetValue(f.Path, out entry) && entry.WhenTicks == f.WhenTicks)
                    cached = entry.Image;
                string fileName = System.IO.Path.GetFileName(f.Path);
                rows.Add(new Row
                {
                    Path = f.Path,
                    WhenTicks = f.WhenTicks,
                    WhenUtc = f.WhenUtc,
                    Size = f.Size,
                    Pinned = f.Pinned,
                    IsFolderMode = folderMode,
                    Checked = selectedPaths.Any(p => string.Equals(p, f.Path, StringComparison.OrdinalIgnoreCase)),
                    Number = (i + 1).ToString(),
                    Ext = folderMode ? "DIR" : RecentFiles.ExtensionBadge(f.Path),
                    Name = folderMode ? RecentFiles.FolderName(f.Path) : fileName,
                    Query = query,
                    FolderLabel = RecentFiles.RelativeFolder(f.Path, f.Root),
                    SizeLabel = folderMode ? "  \u00B7  " + fileName : "  \u00B7  " + RecentFiles.FormatSize(f.Size),
                    Age = f.WhenTicks > 0 ? Ago(now - f.WhenUtc) : "",
                    Thumb = cached
                });
            }
            status.Text = rows.Count > 0 ? ""
                : (query.Length > 0 || category != FileCategory.All) ? "No matching files"
                : folderCount > 0 ? "No files in your folders yet"
                : "Add a folder in Settings";
            list.ItemsSource = rows;
            thumbDebounce.Stop();
            pendingThumbRows = null;
            if (rows.Count > 0)
            {
                SelectAndFocus(0);
                if (previewOpen) UpdatePreview(rows[0]);
                if (folderMode) thumbGen++;
                else if (debounceThumbs)
                {
                    thumbGen++;
                    pendingThumbRows = rows;
                    thumbDebounce.Start();
                }
                else RequestRowThumbs(rows, ++thumbGen);
            }
            else
            {
                thumbGen++;
                if (previewOpen) UpdatePreview(null);
            }
        }

        private void RequestRowThumbs(List<Row> rows, int gen)
        {
            List<Row> missing = rows.Where(r => r.Thumb == null).ToList();
            if (missing.Count == 0) return;
            thumbWorker.RequestRows(missing, gen);
        }

        private void OnTextInput(object sender, TextCompositionEventArgs e)
        {
            if (picking || string.IsNullOrEmpty(e.Text)) return;
            // AltGr arrives as Ctrl+Alt and types real characters (@, €, \ on many layouts).
            ModifierKeys mods = Keyboard.Modifiers;
            bool altGr = (mods & (ModifierKeys.Control | ModifierKeys.Alt)) == (ModifierKeys.Control | ModifierKeys.Alt);
            if ((mods & ModifierKeys.Windows) != 0 || (!altGr && (mods & (ModifierKeys.Control | ModifierKeys.Alt)) != 0)) return;
            if (e.Text == "?" && query.Length == 0)
            {
                ToggleHelp();
                e.Handled = true;
                return;
            }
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
                    if (selectedPaths.Count > 0) PickBatch(true, pathOnly);
                    else if (targetKind == DialogKind.Folder) PickFolder(list.SelectedItem as Row, true);
                    else Pick(list.SelectedItem as Row, true, pathOnly);
                    e.Handled = true;
                    return;
                }
                if (key == Key.E) { Reveal(list.SelectedItem as Row); e.Handled = true; return; }
                if (key == Key.O) { OpenDefault(list.SelectedItem as Row); e.Handled = true; return; }
                if (key == Key.P) { TogglePin(list.SelectedItem as Row); e.Handled = true; return; }
                if (key == Key.R) { RefreshNow(); e.Handled = true; return; }
                if (key == Key.V && clipboardImage != null) { SaveAndPickClipboardImage(); e.Handled = true; return; }
                if (key == Key.Space) { ToggleSelect(list.SelectedItem as Row); e.Handled = true; return; }
                if (key == Key.End)
                {
                    if (matchCount > 0)
                    {
                        page = (matchCount - 1) / PageSize;
                        ApplyFilter(false);
                        if (list.Items.Count > 0) SelectAndFocus(list.Items.Count - 1);
                    }
                    e.Handled = true;
                    return;
                }
                if (key == Key.Back && query.Length > 0) { query = ""; page = 0; ApplyFilter(true); e.Handled = true; return; }
                if ((mods & (ModifierKeys.Alt | ModifierKeys.Shift | ModifierKeys.Windows)) == 0)
                {
                    int catNum = NumberOf(key);
                    if (catNum >= 0 && catNum <= 4)
                    {
                        SetCategory((FileCategory)catNum);
                        e.Handled = true;
                        return;
                    }
                }
            }
            if (key == Key.Space && query.Length == 0 && mods == ModifierKeys.None && !e.IsRepeat && !picking)
            {
                TogglePreview();
                e.Handled = true;
                return;
            }
            if (key == Key.Back && query.Length > 0)
            {
                query = query.Substring(0, query.Length - 1);
                page = 0;
                ApplyFilter(true);
                e.Handled = true;
                return;
            }
            if (key == Key.Escape)
            {
                if (helpOpen)
                {
                    if (!e.IsRepeat) ToggleHelp();
                    e.Handled = true;
                    return;
                }
                if (previewOpen)
                {
                    if (!e.IsRepeat) TogglePreview();
                    e.Handled = true;
                    return;
                }
                if (selectedPaths.Count > 0)
                {
                    if (!e.IsRepeat) ClearSelection();
                    e.Handled = true;
                    return;
                }
                if (query.Length > 0)
                {
                    if (!e.IsRepeat) { query = ""; page = 0; ApplyFilter(false); }
                    e.Handled = true;
                    return;
                }
                if (category != FileCategory.All)
                {
                    if (!e.IsRepeat) SetCategory(FileCategory.All);
                    e.Handled = true;
                    return;
                }
            }
            if ((mods & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) == 0)
            {
                if (key == Key.F1 && !e.IsRepeat && !picking)
                {
                    ToggleHelp();
                    e.Handled = true;
                    return;
                }
                if (key == Key.F5 && !e.IsRepeat && !picking)
                {
                    RefreshNow();
                    e.Handled = true;
                    return;
                }
                if (key == Key.Home && list.Items.Count > 0)
                {
                    if (page != 0) { page = 0; ApplyFilter(false); }
                    else SelectAndFocus(0);
                    e.Handled = true;
                    return;
                }
                if (key == Key.End && list.Items.Count > 0)
                {
                    SelectAndFocus(list.Items.Count - 1);
                    e.Handled = true;
                    return;
                }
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
            if (!e.IsRepeat)
            {
                pressed = key;
                pressedShift = key == Key.Enter && (mods & ModifierKeys.Shift) != 0;
            }
            e.Handled = true;
        }

        // Acts on release, so a held key cannot also type into or submit the dialog.
        private void OnKeyUp(object sender, KeyEventArgs e)
        {
            // Releasing the hotkey's Alt here must not open a window menu.
            if (e.Key == Key.System) e.Handled = true;
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key != pressed || picking) return;
            bool shift = pressedShift;
            pressed = Key.None;
            pressedShift = false;
            int number = NumberOf(key);
            if (key == Key.Escape) GiveBackFocus();
            else if (key == Key.Enter)
            {
                if (selectedPaths.Count > 0) PickBatch(false, false);
                else if (shift) PickFolder(list.SelectedItem as Row, false);
                else Pick(list.SelectedItem as Row, false, false);
            }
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

        private void ClearClipboardBanner()
        {
            clipboardImage = null;
            clipBanner.Visibility = Visibility.Collapsed;
            clipBanner.ApplyTemplate();
            var thumb = clipBanner.Template != null ? clipBanner.Template.FindName("ClipThumb", clipBanner) as Image : null;
            if (thumb != null) thumb.Source = null;
        }

        private void DetectClipboardImage()
        {
            ClearClipboardBanner();
            try
            {
                if (!Clipboard.ContainsImage() || Clipboard.ContainsFileDropList()) return;
                BitmapSource img = Clipboard.GetImage();
                if (img == null || img.PixelWidth <= 0 || img.PixelHeight <= 0) return;
                if (img.CanFreeze) img.Freeze();
                clipboardImage = img;
                clipBanner.Visibility = Visibility.Visible;
                clipBanner.ApplyTemplate();
                var thumb = clipBanner.Template.FindName("ClipThumb", clipBanner) as Image;
                var dims = clipBanner.Template.FindName("ClipDims", clipBanner) as TextBlock;
                var dest = clipBanner.Template.FindName("ClipDest", clipBanner) as TextBlock;
                var act = clipBanner.Template.FindName("ClipAction", clipBanner) as TextBlock;
                if (thumb != null) thumb.Source = img;
                if (dims != null) dims.Text = img.PixelWidth + " \u00D7 " + img.PixelHeight;
                if (dest != null)
                {
                    string folder = RecentFiles.PickWritableFolder(settings.Folders);
                    string leaf = System.IO.Path.GetFileName(folder);
                    if (string.IsNullOrEmpty(leaf)) leaf = folder;
                    dest.Text = "\u2192 " + leaf;
                }
                if (act != null)
                    act.Text = targetKind == DialogKind.Folder ? "save & fill folder"
                        : targetKind == DialogKind.File ? "save & fill"
                        : "save PNG";
            }
            catch (Exception) { ClearClipboardBanner(); }
        }

        private async void SaveAndPickClipboardImage()
        {
            BitmapSource img = clipboardImage;
            if (img == null || picking) return;
            IntPtr into = target;
            bool fill = targetKind != DialogKind.None;
            List<string> folders = settings.Folders.ToList();
            picking = true;
            try
            {
                string savedPath = await Task.Run(() =>
                {
                    try
                    {
                        string dir = RecentFiles.PickWritableFolder(folders);
                        string stem = "Clipboard " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture);
                        string path = RecentFiles.UniqueFilePath(dir, stem, ".png");
                        var encoder = new PngBitmapEncoder();
                        encoder.Frames.Add(BitmapFrame.Create(img));
                        using (var fs = new FileStream(RecentFiles.ExtendedPath(path), FileMode.CreateNew, FileAccess.Write, FileShare.None))
                            encoder.Save(fs);
                        return path;
                    }
                    catch (Exception) { return null; }
                });
                lastFiles = null;
                if (string.IsNullOrEmpty(savedPath))
                {
                    if (IsVisible) GiveBackFocus();
                    Toast.Show("Could not save clipboard image.", into);
                    return;
                }
                bool filled = fill && await Task.Run(() => FileDialogFiller.Fill(into, savedPath));
                if (IsVisible) GiveBackFocus();
                if (filled) { await Task.Run(() => FileDialogFiller.Focus(into)); return; }
                bool copied = Copy(savedPath, false);
                string fileName = System.IO.Path.GetFileName(savedPath);
                Toast.Show(!copied ? "Saved " + fileName + " (clipboard busy)."
                    : fill ? "Saved & copied " + fileName + ": press Ctrl+V."
                    : "Saved & copied " + fileName + ". Press Ctrl+V to paste.", into);
            }
            finally { picking = false; }
        }

        private async void RefreshNow()
        {
            if (picking || !IsVisible) return;
            CancelScan();
            lastFiles = null;
            thumbCache.Clear();
            int mine = showing;
            var cts = new CancellationTokenSource();
            scanCts = cts;
            DetectClipboardImage();
            UpdateLayout();
            Native.KeepOnScreen(new WindowInteropHelper(this).Handle);
            List<string> folders = settings.Folders.ToList();
            List<string> pinnedPaths = settings.Pinned != null ? settings.Pinned.ToList() : new List<string>();
            folderCount = folders.Count;
            string foldersKey = JoinKey(folders), pinnedKey = JoinKey(pinnedPaths);
            IntPtr scanTarget = target;
            DialogKind scanKind = targetKind;
            ScanOutput output = await Task.Run(() => ScanWithPins(folders, pinnedPaths, scanTarget, scanKind, cts.Token));
            if (mine != showing || !IsVisible) return;
            lastFiles = output.Files;
            lastFoldersKey = foldersKey;
            lastPinnedKey = pinnedKey;
            lastScanUtc = DateTime.UtcNow;
            dialogExts = output.DialogExts;
            allFiles = output.Files;
            UpdateCategoryChips();
            ApplyFilter(false);
            modeText.Text = "Refreshed";
            refreshBadgeTimer.Stop();
            refreshBadgeTimer.Start();
        }

        private async void OpenDefault(Row row)
        {
            if (row == null || picking) return;
            string path = row.Path;
            IntPtr into = target;
            picking = true;
            try
            {
                bool exists = await Task.Run(() => File.Exists(RecentFiles.ExtendedPath(path)));
                if (!exists)
                {
                    if (IsVisible) GiveBackFocus();
                    Toast.Show("That file was moved or deleted.", into);
                    return;
                }
                const int anyProcess = -1;
                Native.AllowSetForegroundWindow(anyProcess);
                try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
                catch (Exception) { Toast.Show("Could not open that file.", into); }
                HidePopup();
            }
            finally { picking = false; }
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

        private async void PickFolder(Row row, bool forceCopy)
        {
            if (row == null || picking) return;
            string dir = System.IO.Path.GetDirectoryName(row.Path);
            if (string.IsNullOrEmpty(dir)) return;
            IntPtr into = target;
            bool fill = targetKind != DialogKind.None && !forceCopy;
            picking = true;
            try
            {
                bool exists = await Task.Run(() => Directory.Exists(RecentFiles.ExtendedPath(dir)));
                bool filled = exists && fill && await Task.Run(() => FileDialogFiller.FillFolder(into, row.Path));
                if (IsVisible) GiveBackFocus();
                if (filled) { await Task.Run(() => FileDialogFiller.Focus(into)); return; }
                if (!exists) { Toast.Show("That folder was moved or deleted.", into); return; }
                bool copied = Copy(dir, true);
                Toast.Show(!copied ? "The clipboard is busy. Try again."
                    : fill ? "Could not fill this window. Folder path copied: press Ctrl+V."
                    : "Copied folder path. Press Ctrl+V to paste.", into);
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

        private async void PickBatch(bool forceCopy, bool pathOnly)
        {
            if (selectedPaths.Count == 0 || picking) return;
            List<string> batch = selectedPaths.ToList();
            IntPtr into = target;
            bool fill = targetKind == DialogKind.File && !forceCopy;
            picking = true;
            try
            {
                List<string> existing = await Task.Run(() => batch.Where(p => File.Exists(RecentFiles.ExtendedPath(p))).ToList());
                if (existing.Count == 0)
                {
                    if (IsVisible) GiveBackFocus();
                    Toast.Show("Those files were moved or deleted.", into);
                    return;
                }
                bool filled = fill && await Task.Run(() => FileDialogFiller.FillMultiple(into, existing));
                if (IsVisible) GiveBackFocus();
                if (filled) { await Task.Run(() => FileDialogFiller.Focus(into)); return; }
                bool copied = CopyMultiple(existing, pathOnly);
                string label = existing.Count == 1 ? "file" : existing.Count + " files";
                Toast.Show(!copied ? "The clipboard is busy. Try again."
                    : pathOnly ? "Copied " + existing.Count + (existing.Count == 1 ? " path" : " paths") + ". Press Ctrl+V to paste."
                    : fill ? "Could not fill this window. Copied " + label + ": press Ctrl+V."
                    : "Copied " + label + ". Press Ctrl+V to paste.", into);
            }
            finally { picking = false; }
        }

        // Both forms by default, so chat apps paste the file itself and text boxes paste its path.
        // Retries briefly: Windows Clipboard History and clipboard watchers can lock the clipboard for a few ms.
        private static bool Copy(string path, bool pathOnly)
        {
            return CopyMultiple(new[] { path }, pathOnly);
        }

        private static bool CopyMultiple(IList<string> paths, bool pathOnly)
        {
            var data = new DataObject();
            if (!pathOnly)
            {
                var drop = new StringCollection();
                for (int i = 0; i < paths.Count; i++) drop.Add(paths[i]);
                data.SetFileDropList(drop);
            }
            data.SetText(string.Join(Environment.NewLine, paths));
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
            var slide = (TranslateTransform)root.FindName("ToastSlide");
            var barScale = (ScaleTransform)root.FindName("ToastBarScale");
            Content = root;
            Loaded += delegate
            {
                Native.Place(new WindowInteropHelper(this).Handle, near, Placement.BottomOfScreen);
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, new Duration(TimeSpan.FromMilliseconds(120))) { EasingFunction = ease });
                if (slide != null) slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, new Duration(TimeSpan.FromMilliseconds(150))) { EasingFunction = ease });
                if (barScale != null) barScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, 0, new Duration(TimeSpan.FromSeconds(2.8))));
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
