using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Input;

namespace FilePickerTeleport
{
    internal static class Tests
    {
        [DllImport("user32")] private static extern bool EnumWindows(FileDialogFiller.WindowCallback cb, IntPtr param);
        [DllImport("user32")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);
        [DllImport("user32")] private static extern bool IsWindowEnabled(IntPtr hwnd);
        [DllImport("user32", EntryPoint = "SendMessageTimeoutW")]
        private static extern IntPtr Selection(IntPtr hwnd, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
        [DllImport("user32")] private static extern bool IsWindowVisible(IntPtr hwnd);
        [StructLayout(LayoutKind.Sequential)]
        private struct GuiInfo
        {
            public int Size, Flags;
            public IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret;
            public int Left, Top, Right, Bottom;
        }
        [DllImport("user32")] private static extern bool GetGUIThreadInfo(uint thread, ref GuiInfo info);
        [DllImport("user32")] private static extern bool PostThreadMessage(uint thread, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32")] private static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32")] private static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32")] private static extern IntPtr GetDlgItem(IntPtr hwnd, int id);
        [DllImport("user32", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")]
        private static extern IntPtr Read(IntPtr hwnd, uint msg, IntPtr w, StringBuilder text, uint flags, uint timeout, out IntPtr result);
        [DllImport("shell32", PreserveSig = false)]
        private static extern void SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, [MarshalAs(UnmanagedType.LPWStr)] out string path);

        private static void Check(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException(name);
        }

        private static string Make(string root, string relative)
        {
            string path = Path.Combine(root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "fixture");
            return path;
        }

        private static void Scanner(string root)
        {
            string[] included = { "new.txt", @"sub\written.txt", @"sub\other.txt", @"a\b\c\d\e\depth.txt" };
            DateTime baseline = DateTime.UtcNow.AddDays(-10);
            for (int i = 0; i < included.Length; i++)
            {
                string path = Make(root, included[i]);
                File.SetCreationTimeUtc(path, baseline.AddHours(-i));
                File.SetLastWriteTimeUtc(path, i == 0 ? baseline.AddDays(30) : baseline.AddHours(-i - 1));
                if (i == 1) File.SetLastWriteTimeUtc(path, baseline.AddHours(1));
            }
            foreach (string name in new[] { "sub/empty.tmp", "test.PART", "t.crdownload", "t.partial", "t.download", "t.opdownload",
                "t.url", "t.lnk", "~$lock", "Thumbs.db", "desktop.ini", ".dot/a", "__pycache__/a", "node_modules/a", "$RECYCLE.BIN/a",
                "repo/.git", "repo/a", "repo2/.git/config", "repo2/a", "a/b/c/d/e/f/too-deep" })
                Make(root, name);
            Directory.CreateDirectory(Path.Combine(root, ".git"));
            File.WriteAllText(Path.Combine(root, "empty"), "");
            File.SetAttributes(Make(root, "hidden"), FileAttributes.Hidden);
            File.SetAttributes(Make(root, "system"), FileAttributes.System);
            Make(root, "hidden-dir/item");
            File.SetAttributes(Path.Combine(root,"hidden-dir"), FileAttributes.Hidden);
            string[] roots = { null, "\0", Path.Combine(root, "missing"), root, root + "\\", Path.Combine(root, "sub") };
            // This junction points back into the fixture. Remove only the link before recursive cleanup.
            string link = Path.Combine(root, "loop");
            var mklink = new ProcessStartInfo("cmd.exe", "/d /c mklink /J \"" + link + "\" \"" + root + "\"")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            List<RecentFile> all;
            using (Process proc = Process.Start(mklink))
            {
                if (!proc.WaitForExit(3000)) { proc.Kill(); throw new TimeoutException("fixture junction"); }
                Check(proc.ExitCode == 0, "fixture junction");
            }
            try { all = RecentFiles.Find(roots, 99, TimeSpan.FromSeconds(2)); }
            finally { Directory.Delete(link); }
            Check(all.Select(f => f.Path).SequenceEqual(new[] { included[1], included[0], included[2], included[3] }
                .Select(p => Path.Combine(root, p))), "scanner filtering, ordering, deduplication");
            Check(all[1].WhenUtc == baseline, "future timestamp fallback");
            Check(RecentFiles.Find(roots, 2, TimeSpan.FromSeconds(2)).Count == 2, "top two");
            Check(RecentFiles.Find(roots, 5, TimeSpan.Zero).Count == 0, "zero budget");

            // A file past 260 characters: the scan reaches it through \\?\ and the app must
            // check it through ExtendedPath, because a plain File.Exists would throw.
            string deep = root;
            for (int i = 0; i < 5; i++) deep = Path.Combine(deep, "d" + new string('x', 44));
            string longPath = Path.Combine(deep, "long.txt");
            Directory.CreateDirectory(RecentFiles.ExtendedPath(deep));
            File.WriteAllText(RecentFiles.ExtendedPath(longPath), "fixture");
            File.SetCreationTimeUtc(RecentFiles.ExtendedPath(longPath), baseline.AddDays(-1));
            Check(RecentFiles.Find(roots, 99, TimeSpan.FromSeconds(2)).Any(f => f.Path == longPath), "long path scanned");
            Check(File.Exists(RecentFiles.ExtendedPath(longPath)), "long path exists via ExtendedPath");
            Check(RecentFiles.ExtendedPath(@"C:\a\b") == @"\\?\C:\a\b", "extended local path");
            Check(RecentFiles.ExtendedPath(@"\\?\C:\a\b") == @"\\?\C:\a\b", "extended local path idempotent");
            Check(RecentFiles.ExtendedPath(@"\\server\share\a") == @"\\?\UNC\server\share\a", "extended UNC path");
            Check(RecentFiles.ExtendedPath(@"\\?\UNC\server\share\a") == @"\\?\UNC\server\share\a", "extended UNC path idempotent");

            // File size captured from directory scan, formatting, query matching, and cancellation.
            Check(all[0].Size == 7, "scanner captures file size");
            Check(RecentFiles.FormatSize(512) == "512 B", "format bytes");
            Check(RecentFiles.FormatSize(1536) == "2 KB", "format kilobytes");
            Check(RecentFiles.FormatSize(2621440) == "2.5 MB", "format megabytes");
            Check(RecentFiles.FormatSize(1610612736L) == "1.5 GB", "format gigabytes");
            Check(RecentFiles.MatchesQuery(@"C:\Users\Demo\Exports\final-cut.png", ""), "query empty matches");
            Check(RecentFiles.MatchesQuery(@"C:\Users\Demo\Exports\final-cut.png", "png"), "query extension matches");
            Check(RecentFiles.MatchesQuery(@"C:\Users\Demo\Exports\final-cut.png", "exports FINAL"), "query folder and name tokens match");
            Check(!RecentFiles.MatchesQuery(@"C:\Users\Demo\Exports\final-cut.png", "exports pdf"), "query missing token rejected");
            Check(RecentFiles.MatchesQuery(@"C:\Users\Demo\Downloads\ClientA\Exports\logo.png", @"C:\Users\Demo\Downloads", "clienta logo"), "query matches nested relative folder");
            Check(!RecentFiles.MatchesQuery(@"C:\Users\Demo\Downloads\ClientA\Exports\logo.png", @"C:\Users\Demo\Downloads", "users"), "query ignores user profile prefix outside root");
            Check(RecentFiles.RelativeFolder(@"C:\Users\Demo\Downloads\logo.png", @"C:\Users\Demo\Downloads") == "Downloads", "relative folder at root");
            Check(RecentFiles.RelativeFolder(@"C:\Users\Demo\Downloads\Exports\logo.png", @"C:\Users\Demo\Downloads") == "Downloads \u203A Exports", "relative folder one level deep");
            Check(RecentFiles.RelativeFolder(@"C:\Users\Demo\Downloads\ClientA\Exports\logo.png", @"C:\Users\Demo\Downloads") == "ClientA \u203A Exports", "relative folder nested parent and leaf");
            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel();
                Check(RecentFiles.Find(roots, 5, TimeSpan.FromSeconds(2), cts.Token).Count == 0, "cancelled scan returns empty");
            }

            // Parallel multi-root scan: merges, orders, and deduplicates across sibling roots.
            string rootA = Path.Combine(root, "multiA");
            string rootB = Path.Combine(root, "multiB");
            string a1 = Make(rootA, "a1.txt");
            string b1 = Make(rootB, "b1.txt");
            string a2 = Make(rootA, @"sub\a2.txt");
            File.SetCreationTimeUtc(a1, baseline.AddHours(-3)); File.SetLastWriteTimeUtc(a1, baseline.AddHours(-3));
            File.SetCreationTimeUtc(b1, baseline.AddHours(-1)); File.SetLastWriteTimeUtc(b1, baseline.AddHours(-1));
            File.SetCreationTimeUtc(a2, baseline.AddHours(-2)); File.SetLastWriteTimeUtc(a2, baseline.AddHours(-2));
            List<RecentFile> multi = RecentFiles.Find(new[] { rootA, rootB }, 2, TimeSpan.FromSeconds(2));
            Check(multi.Count == 2 && multi[0].Path == b1 && multi[1].Path == a2, "parallel multi-root top-2 order");
            Check(multi[0].Root == rootB && multi[1].Root == rootA, "parallel multi-root records root");

            // Category classification and single-file inspection (used for pinned files).
            Check(RecentFiles.MatchesCategory("photo.PNG", FileCategory.Images), "category images matches png");
            Check(!RecentFiles.MatchesCategory("photo.PNG", FileCategory.Videos), "category videos rejects png");
            Check(RecentFiles.MatchesCategory("clip.mp4", FileCategory.Videos), "category videos matches mp4");
            Check(RecentFiles.MatchesCategory("report.pdf", FileCategory.Docs), "category docs matches pdf");
            Check(RecentFiles.MatchesCategory("archive.zip", FileCategory.All), "category all matches anything");
            RecentFile inspected = RecentFiles.InspectFile(a1, true);
            Check(inspected != null && inspected.Pinned && inspected.Path == a1 && inspected.Size == 7, "inspect existing pinned file");
            Check(RecentFiles.InspectFile(Path.Combine(root, "does-not-exist.txt"), true) == null, "inspect missing file returns null");
            Check(RecentFiles.InspectFile(rootA, true) == null, "inspect directory returns null");
            RecentFile longInspected = RecentFiles.InspectFile(longPath, true);
            Check(longInspected != null && longInspected.Path == longPath, "inspect long path works");

            // Text snippet preview, ZIP archive preview, fuzzy matching, folder dedupe, dialog filter parsing, and multi-select formatting.
            Check(RecentFiles.IsTextPreviewable("notes.md") && RecentFiles.IsTextPreviewable("script.luau") && RecentFiles.IsTextPreviewable("App.tsx") && !RecentFiles.IsTextPreviewable("photo.png"), "text preview extension check");
            string snippetFile = Path.Combine(root, "snippet.txt");
            File.WriteAllText(snippetFile, "line1\nline2\nline3\nline4\nline5\nline6\nline7\nline8\nline9\nline10");
            string snipHeader;
            string snip = RecentFiles.ReadTextSnippet(snippetFile, out snipHeader);
            Check(snip != null && snip.StartsWith("line1\n") && snip.Contains("line8") && !snip.Contains("line9") && snipHeader == "8+ lines", "text snippet capped at 8 lines with header");
            string shortSnipFile = Path.Combine(root, "short.txt");
            File.WriteAllText(shortSnipFile, "one\ntwo\nthree");
            string shortHeader;
            string shortSnip = RecentFiles.ReadTextSnippet(shortSnipFile, out shortHeader);
            Check(shortSnip == "one\ntwo\nthree" && shortHeader == "3 lines", "short text snippet exact line count header");
            string utf16File = Path.Combine(root, "utf16.txt");
            File.WriteAllText(utf16File, "hello utf16\nsecond line", System.Text.Encoding.Unicode);
            string utf16Snip = RecentFiles.ReadTextSnippet(utf16File);
            Check(utf16Snip != null && utf16Snip.Contains("hello utf16"), "utf16 BOM text snippet supported");
            string utf8EdgeFile = Path.Combine(root, "utf8edge.txt");
            File.WriteAllText(utf8EdgeFile, new string('a', 1023) + "\u00E9tail", new System.Text.UTF8Encoding(false));
            string utf8EdgeSnip = RecentFiles.ReadTextSnippet(utf8EdgeFile);
            Check(utf8EdgeSnip != null && utf8EdgeSnip.IndexOf('\uFFFD') < 0, "utf8 boundary does not produce replacement char");
            string binFile = Path.Combine(root, "bin.txt");
            File.WriteAllBytes(binFile, new byte[] { 65, 0, 66, 67 });
            Check(RecentFiles.ReadTextSnippet(binFile) == null, "binary file rejected from text snippet");

            // ZIP archive preview (real archive + corrupt fallback).
            string zipFile = Path.Combine(root, "bundle.zip");
            using (var zfs = new FileStream(zipFile, FileMode.Create, FileAccess.Write))
            using (var zip = new ZipArchive(zfs, ZipArchiveMode.Create, false))
            {
                zip.CreateEntry("folder/");
                for (int zi = 1; zi <= 10; zi++)
                {
                    var ze = zip.CreateEntry("folder/file" + zi + ".txt");
                    using (var sw = new StreamWriter(ze.Open())) sw.Write("hi");
                }
            }
            string zipHeader;
            string zipSnip = RecentFiles.ReadZipSnippet(zipFile, out zipHeader);
            Check(zipHeader == "10 files" && zipSnip != null && zipSnip.Contains("folder/file1.txt") && zipSnip.Contains("+4 more"), "zip snippet lists entries and count");
            string badZip = Path.Combine(root, "corrupt.zip");
            File.WriteAllText(badZip, "not a real zip");
            string badHeader;
            Check(RecentFiles.ReadZipSnippet(badZip, out badHeader) == null, "corrupt zip returns null safely");

            // Smart Folder Picker deduplication.
            var dupes = new List<RecentFile>
            {
                new RecentFile { Path = Path.Combine(rootA, "newest.png") },
                new RecentFile { Path = Path.Combine(rootA, "older.png") },
                new RecentFile { Path = Path.Combine(rootB, "clip.mp4") },
                new RecentFile { Path = Path.Combine(rootA.ToUpperInvariant(), "case.txt") }
            };
            List<RecentFile> deduped = RecentFiles.DedupeByFolder(dupes);
            Check(deduped.Count == 2 && deduped[0].Path == dupes[0].Path && deduped[1].Path == dupes[2].Path, "dedupe by folder keeps newest per distinct dir");
            Check(RecentFiles.FolderName(@"C:\Users\Demo\Exports\logo.png") == "Exports", "folder name extracts leaf");
            Check(RecentFiles.FolderName(@"C:\logo.png") == @"C:\", "folder name handles drive root");

            Check(RecentFiles.ExtensionBadge("photo.png") == "PNG", "extension badge png");
            Check(RecentFiles.ExtensionBadge("notes.markdown") == "MARK", "extension badge capped at 4");
            Check(RecentFiles.ExtensionBadge("Makefile") == "", "extension badge empty without ext");

            // Writable folder selection and collision-safe unique paths (used for clipboard PNG saves).
            Check(RecentFiles.PickWritableFolder(new[] { Path.Combine(root, "nope"), rootA }) == rootA, "pick writable skips missing folder");
            Check(Directory.Exists(RecentFiles.PickWritableFolder(new[] { Path.Combine(root, "nope") })), "pick writable falls back to temp");
            string u1 = RecentFiles.UniqueFilePath(rootA, "clip", ".png");
            Check(u1 == Path.Combine(rootA, "clip.png"), "unique path first candidate");
            File.WriteAllText(u1, "1");
            string u2 = RecentFiles.UniqueFilePath(rootA, "clip", ".png");
            Check(u2 == Path.Combine(rootA, "clip (2).png"), "unique path increments on collision");
            File.WriteAllText(u2, "2");
            string u3 = RecentFiles.UniqueFilePath(rootA, "clip", ".png");
            Check(u3 == Path.Combine(rootA, "clip (3).png"), "unique path increments again");

            // Ranked fuzzy search, diacritic folding, exact extension boost, and highlight mask.
            int sPrefix = RecentFiles.MatchScore(@"C:\Downloads\final_cut.png", @"C:\Downloads", "fin");
            int sWord = RecentFiles.MatchScore(@"C:\Downloads\hello final cut.png", @"C:\Downloads", "fin");
            int sSub = RecentFiles.MatchScore(@"C:\Downloads\myfinal.png", @"C:\Downloads", "fin");
            int sFolder = RecentFiles.MatchScore(@"C:\Downloads\Final\clip.png", @"C:\Downloads", "fin");
            int sFuzzy = RecentFiles.MatchScore(@"C:\Downloads\poster draft.png", @"C:\Downloads", "pd");
            Check(sPrefix > sWord && sWord > sSub && sSub > sFolder && sFolder > sFuzzy && sFuzzy > 0, "ranked match score ordering");
            Check(RecentFiles.MatchScore(@"C:\Downloads\hello final cut.png", @"C:\Downloads", "hfc") > 0, "fuzzy initials match");
            Check(RecentFiles.MatchScore(@"C:\Downloads\a_very_long_unrelated_filename_z.txt", @"C:\Downloads", "az") == 0, "fuzzy rejects wildly sparse match");
            Check(RecentFiles.MatchScore(@"C:\Downloads\h" + "\u00E9" + "llo final cut.png", @"C:\Downloads", "hello") == 100, "diacritic-insensitive prefix match");
            Check(RecentFiles.MatchScore(@"C:\Downloads\r" + "\u00E9" + "sum" + "\u00E9" + ".pdf", @"C:\Downloads", "resume") == 100, "diacritic-insensitive resume match");
            int sExactExt = RecentFiles.MatchScore(@"C:\Downloads\photo.png", @"C:\Downloads", "png");
            int sMidPng = RecentFiles.MatchScore(@"C:\Downloads\my_png_backup.zip", @"C:\Downloads", "png");
            Check(sExactExt > sMidPng, "exact extension ranks above mid-word match");
            var hlMask = new bool["poster draft.png".Length];
            Check(RecentFiles.FillHighlightMask("poster draft.png", "pd", hlMask) && hlMask[0] && hlMask[7] && !hlMask[1], "fuzzy highlight mask marks initials");
            string accented = "h\u00E9llo final cut.png";
            var accentMask = new bool[accented.Length];
            Check(RecentFiles.FillHighlightMask(accented, "hello", accentMask) && accentMask[0] && accentMask[1] && accentMask[4] && !accentMask[5], "diacritic highlight mask marks accented chars");

            // Dialog extension filter parsing.
            var imgFilter = FileDialogFiller.ParseFilterExtensions("Images (*.png; *.jpg; *.webp)");
            Check(imgFilter != null && imgFilter.Count == 3 && imgFilter.Contains(".PNG") && imgFilter.Contains(".webp"), "parse image dialog filter");
            Check(FileDialogFiller.ParseFilterExtensions("All Files (*.*)") == null, "parse all-files filter returns null");
            Check(FileDialogFiller.ParseFilterExtensions("No extensions here") == null, "parse plain label returns null");
            Check(RecentFiles.MatchesCategory("photo.webp", FileCategory.Dialog, imgFilter), "dialog category matches parsed ext");
            Check(!RecentFiles.MatchesCategory("report.pdf", FileCategory.Dialog, imgFilter), "dialog category rejects non-matching ext");

            Check(FileDialogFiller.FormatMultiple(new[] { @"C:\a.txt" }) == @"C:\a.txt", "format single path");
            Check(FileDialogFiller.FormatMultiple(new[] { @"C:\a.txt", @"C:\b c.txt" }) == "\"C:\\a.txt\" \"C:\\b c.txt\"", "format multiple paths");
            Check(FileDialogFiller.FormatMultiple(new[] { @"C:\bad""quote.txt", @"C:\b.txt" }) == null, "format rejects quotes");

            // Clock skew: a stamp a few minutes ahead clamps to now; a far-future or empty one is dropped.
            long now = DateTime.UtcNow.ToFileTimeUtc();
            Check(RecentFiles.StampTicks(Stamp(now - 600000000L), now) == now - 600000000L, "past stamp kept");
            Check(RecentFiles.StampTicks(Stamp(now + 3000000000L), now) == now, "slightly future stamp clamps to now");
            Check(RecentFiles.StampTicks(Stamp(now + TimeSpan.FromDays(2).Ticks), now) == 0, "far future stamp dropped");
            Check(RecentFiles.StampTicks(Stamp(0), now) == 0, "empty stamp dropped");
            string skewed = Make(root, @"skew\ahead.txt");
            File.SetCreationTimeUtc(skewed, DateTime.UtcNow.AddMinutes(5));
            File.SetLastWriteTimeUtc(skewed, DateTime.UtcNow.AddMinutes(5));
            List<RecentFile> top = RecentFiles.Find(new[] { root }, 1, TimeSpan.FromSeconds(2));
            Check(top.Count == 1 && top[0].Path == skewed, "file saved slightly in the future ranks newest");
        }

        private static System.Runtime.InteropServices.ComTypes.FILETIME Stamp(long ticks)
        {
            return new System.Runtime.InteropServices.ComTypes.FILETIME { dwHighDateTime = (int)(ticks >> 32), dwLowDateTime = (int)(ticks & 0xffffffffL) };
        }

        private static void SettingsTests(string root)
        {
            string file = Path.Combine(root, "settings-sub", "settings.json");
            bool first;
            Settings s = Settings.Load(file, out first);
            Check(first, "settings firstRun true when missing");
            Check(s.Modifiers == (ModifierKeys.Control | ModifierKeys.Alt) && s.Key == Key.F, "settings default hotkey");
            Check(s.Folders != null && s.Folders.Count > 0, "settings default folders");

            s.Modifiers = ModifierKeys.Control | ModifierKeys.Shift;
            s.Key = Key.G;
            s.Folders = new List<string> { root };
            s.Pinned = new List<string> { Path.Combine(root, "pin.pdf") };
            Check(s.Save(file) == null, "settings first save");
            Check(File.Exists(file) && !File.Exists(file + ".new"), "settings file written cleanly");

            Settings again = Settings.Load(file, out first);
            Check(!first, "settings firstRun false on second load");
            Check(again.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && again.Key == Key.G, "settings round-trip hotkey");
            Check(again.Folders.SequenceEqual(new[] { root }), "settings round-trip folders");
            Check(again.Pinned != null && again.Pinned.SequenceEqual(new[] { Path.Combine(root, "pin.pdf") }), "settings round-trip pinned");

            // Corrupt JSON must fall back to defaults without crashing.
            File.WriteAllText(file, "{ not valid json");
            Settings corrupt = Settings.Load(file, out first);
            Check(!first && corrupt.Modifiers == (ModifierKeys.Control | ModifierKeys.Alt) && corrupt.Key == Key.F, "settings corrupt fallback");

            // Modifier-only keys, Escape, and shift-only must be rejected.
            Check(!Settings.IsValidHotkey(ModifierKeys.Control | ModifierKeys.Alt, Key.LWin), "reject LWin key");
            Check(!Settings.IsValidHotkey(ModifierKeys.Control | ModifierKeys.Alt, Key.LeftCtrl), "reject LeftCtrl key");
            Check(!Settings.IsValidHotkey(ModifierKeys.Control | ModifierKeys.Alt, Key.Escape), "reject Escape key");
            Check(!Settings.IsValidHotkey(ModifierKeys.Shift, Key.F), "reject shift-only");
            Check(Settings.IsValidHotkey(ModifierKeys.Windows, Key.F), "allow Win+F");

            File.WriteAllText(file, "{\"ModifierBits\":3,\"KeyNumber\":70,\"Folders\":[null,\"\",\"   \",\"" + root.Replace("\\", "\\\\") + "\"]}");
            Settings sanitized = Settings.Load(file, out first);
            Check(sanitized.Modifiers == (ModifierKeys.Control | ModifierKeys.Alt) && sanitized.Key == Key.F, "settings invalid key fallback");
            Check(sanitized.Folders.SequenceEqual(new[] { root }), "settings blank folders filtered");

            // Explicitly empty folder list must stay empty.
            File.WriteAllText(file, "{\"ModifierBits\":3,\"KeyNumber\":49,\"Folders\":[]}");
            Settings empty = Settings.Load(file, out first);
            Check(empty.Folders.Count == 0, "settings empty folders preserved");

            // Saving to an existing directory path must report an error and leave no .new file.
            string dirAsFile = Path.Combine(root, "blocked-dir");
            Directory.CreateDirectory(dirAsFile);
            Check(s.Save(dirAsFile) != null, "settings save error reported");
            Check(!File.Exists(dirAsFile + ".new"), "settings temp file cleaned up on error");
        }

        private static void Dialog(string kind, string path)
        {
            var info = new ProcessStartInfo(Application.ExecutablePath, "--dialog " + kind + " \"" + path + "\"")
                { UseShellExecute = false, CreateNoWindow = true };
            using (Process child = Process.Start(info))
            {
                try
                {
                    IntPtr window = IntPtr.Zero;
                    var timer = Stopwatch.StartNew();
                    while (window == IntPtr.Zero && timer.ElapsedMilliseconds < 15000 && !child.HasExited)
                    {
                        EnumWindows(delegate(IntPtr hwnd, IntPtr unused)
                        {
                            int pid;
                            GetWindowThreadProcessId(hwnd, out pid);
                            if (pid != child.Id || !IsWindowVisible(hwnd) || FileDialogFiller.ClassName(hwnd) != "#32770") return true;
                            window = hwnd;
                            return false;
                        }, IntPtr.Zero);
                        Thread.Sleep(40);
                    }
                    Check(window != IntPtr.Zero, kind + " dialog startup");
                    bool positive = kind != "message" && kind != "other";
                    if (positive)
                    {
                        var detectTimer = Stopwatch.StartNew();
                        while (!FileDialogFiller.IsFileDialog(window) && detectTimer.ElapsedMilliseconds < 6000) Thread.Sleep(50);
                        // Let Windows 11 IFileDialog finish its async DirectUI initial focus/selection setup.
                        Thread.Sleep(450);
                    }
                    Check(FileDialogFiller.IsFileDialog(window) == positive, kind + " detection");
                    DialogKind expectedKind = !positive ? DialogKind.None : kind == "folder" ? DialogKind.Folder : DialogKind.File;
                    Check(FileDialogFiller.Detect(window) == expectedKind, kind + " kind detection");
                    SetForegroundWindow(window);
                    if (positive) Thread.Sleep(80);
                    string[] multiPaths = kind == "multi" ? path.Split('|') : null;
                    bool didFill = kind == "multi" ? FileDialogFiller.FillMultiple(window, multiPaths) : FileDialogFiller.Fill(window, path);
                    Check(didFill == positive, kind + " fill");
                    if (positive)
                    {
                        string expected = kind == "folder" ? Path.GetDirectoryName(path)
                            : kind == "multi" ? FileDialogFiller.FormatMultiple(multiPaths)
                            : path;
                        int owner;
                        var gui = new GuiInfo { Size = Marshal.SizeOf(typeof(GuiInfo)) };
                        Check(GetGUIThreadInfo(GetWindowThreadProcessId(window, out owner), ref gui), kind + " focus query");
                        bool found = false;
                        FileDialogFiller.EnumChildWindows(window, delegate(IntPtr h, IntPtr unused)
                        {
                            if (FileDialogFiller.ClassName(h) != "Edit") return true;
                            var actual = new StringBuilder(1024);
                            IntPtr result;
                            Read(h, 13, new IntPtr(actual.Capacity), actual, 2, 250, out result);
                            if (actual.ToString() == expected && h == gui.Focus)
                            {
                                IntPtr range;
                                Check(Selection(h, 0xb0, IntPtr.Zero, IntPtr.Zero, 2, 250, out range) != IntPtr.Zero &&
                                    range.ToInt64() == (expected.Length | expected.Length << 16), kind + " caret at end");
                                found = true;
                            }
                            return true;
                        }, IntPtr.Zero);
                        Check(found, kind + " independent readback");
                        if (kind == "save")
                        {
                            // Also verify Shift+Enter parent-folder fill into a real Save dialog.
                            Check(FileDialogFiller.FillFolder(window, path), "save FillFolder");
                        }
                    }
                    if (kind == "other")
                    {
                        int owner;
                        PostThreadMessage(GetWindowThreadProcessId(window, out owner), 0x12, IntPtr.Zero, IntPtr.Zero);
                    }
                    else if (kind == "message") PostMessage(window, 0x10, IntPtr.Zero, IntPtr.Zero);
                    else
                    {
                        int id = (kind == "open" || kind == "multi") ? 1 : 2;
                        IntPtr button = GetDlgItem(window, id);
                        var ready = Stopwatch.StartNew();
                        while (!IsWindowEnabled(button) && ready.ElapsedMilliseconds < 2000) Thread.Sleep(40);
                        Check(IsWindowEnabled(button), kind + " button availability");
                        Check(PostMessage(button, 0xf5, IntPtr.Zero, IntPtr.Zero), kind + " click");
                    }
                    Check(child.WaitForExit(5000) && child.ExitCode == 0, kind + " dialog result");
                    Console.WriteLine(kind + " passed");
                }
                finally
                {
                    if (!child.HasExited) { child.Kill(); child.WaitForExit(3000); }
                }
            }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                if (args.Length == 3 && args[0] == "--dialog") return DialogHost.Run(args[1], args[2]);
                if (args.Contains("--benchmark"))
                {
                    Guid id = new Guid("374DE290-123F-4565-9164-39C4925E467B");
                    string downloads;
                    SHGetKnownFolderPath(ref id, 0, IntPtr.Zero, out downloads);
                    var roots = new List<string> { downloads };
                    foreach (Environment.SpecialFolder folder in new[] { Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.MyPictures,
                        Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.DesktopDirectory }) roots.Add(Environment.GetFolderPath(folder));
                    var timer = Stopwatch.StartNew();
                    RecentFiles.Find(roots, 5, TimeSpan.FromSeconds(2));
                    Console.WriteLine(timer.ElapsedMilliseconds + " ms");
                    return 0;
                }
                string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "Teleport-" + Guid.NewGuid().ToString("N"))).FullName;
                try
                {
                    Scanner(root);
                    Console.WriteLine("Scanner passed");
                    SettingsTests(root);
                    Console.WriteLine("Settings passed");
                    if (!args.Contains("--no-ui"))
                    {
                        string path = Make(root, "sample \u65e5 \u03bb.txt");
                        string secondPath = Make(root, "second sample.txt");
                        foreach (string kind in new[] { "open", "save", "folder", "legacy", "message", "other" }) Dialog(kind, path);
                        Dialog("multi", path + "|" + secondPath);
                    }
                }
                finally { Directory.Delete(RecentFiles.ExtendedPath(root), true); }
                return 0;
            }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        }
    }
}
