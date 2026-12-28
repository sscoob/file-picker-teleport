using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace FilePickerTeleport
{
    internal enum FileCategory { All, Images, Videos, Docs, Dialog }

    internal sealed class RecentFile
    {
        public string Path;
        public string Root;
        public DateTime WhenUtc;
        public long Size;
        public bool Pinned;
        internal long WhenTicks;
    }

    internal static class RecentFiles
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Entry
        {
            public FileAttributes Attributes;
            public System.Runtime.InteropServices.ComTypes.FILETIME Created, Accessed, Written;
            public uint SizeHigh, SizeLow, Tag, Reserved;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string ShortName;
        }

        private const int FindExInfoBasic = 1;
        private const int FindExSearchNameMatch = 0;
        private const int FindFirstExLargeFetch = 2;
        private const int ErrorInvalidParameter = 87;

        [DllImport("kernel32", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindFirstFile(string path, out Entry data);
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr FindFirstFileEx(string path, int infoLevel, out Entry data, int searchOp, IntPtr filter, int flags);
        [DllImport("kernel32", CharSet = CharSet.Unicode)]
        private static extern bool FindNextFile(IntPtr handle, out Entry data);
        [DllImport("kernel32")]
        private static extern bool FindClose(IntPtr handle);
        [DllImport("kernel32", CharSet = CharSet.Unicode)]
        private static extern uint GetFileAttributes(string path);

        private static readonly HashSet<string> Noise = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".crdownload", ".part", ".partial", ".download", ".tmp", ".opdownload", ".lnk", ".url" };
        private static readonly HashSet<string> SkipDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "node_modules", "$RECYCLE.BIN", "__pycache__", "System Volume Information" };
        private static readonly HashSet<string> ImageExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".png", ".jpg", ".jpeg", ".webp", ".gif", ".bmp", ".svg", ".ico", ".tif", ".tiff", ".heic", ".heif", ".avif", ".psd", ".raw" };
        private static readonly HashSet<string> VideoExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".mp4", ".mov", ".mkv", ".webm", ".avi", ".wmv", ".m4v", ".flv", ".mpeg", ".mpg", ".3gp" };
        private static readonly HashSet<string> DocExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".md", ".csv", ".rtf", ".odt", ".ods", ".odp", ".json", ".xml" };
        private static readonly HashSet<string> TextPreviewExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".txt", ".md", ".json", ".csv", ".xml", ".log", ".ini", ".cfg", ".yml", ".yaml", ".toml", ".cs", ".js", ".jsx", ".ts", ".tsx", ".py", ".ps1", ".html", ".css", ".sql", ".sh", ".bat", ".lua", ".luau", ".rs", ".go", ".cpp", ".h", ".java", ".rb", ".php", ".env", ".gitignore" };

        internal static bool IsCloudOnly(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            try
            {
                const int offline = 0x1000, recallOnOpen = 0x40000, recallOnRead = 0x400000;
                return ((int)File.GetAttributes(ExtendedPath(path)) & (offline | recallOnOpen | recallOnRead)) != 0;
            }
            catch (Exception) { return false; }
        }

        internal static bool IsTextPreviewable(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string ext = Path.GetExtension(path);
            return !string.IsNullOrEmpty(ext) && TextPreviewExts.Contains(ext);
        }

        internal static bool IsZipPreviewable(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            return string.Equals(Path.GetExtension(path), ".zip", StringComparison.OrdinalIgnoreCase);
        }

        // Reads a short text snippet for Quick Preview; handles UTF-8 boundaries & UTF-16 BOM, skips cloud/binary files.
        internal static string ReadTextSnippet(string path)
        {
            string header;
            return ReadTextSnippet(path, out header);
        }

        internal static string ReadTextSnippet(string path, out string header)
        {
            header = "Snippet";
            if (!IsTextPreviewable(path)) return null;
            try
            {
                if (IsCloudOnly(path)) return null;
                string extPath = ExtendedPath(path);
                byte[] buf = new byte[1024];
                int read;
                using (var fs = new FileStream(extPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    read = fs.Read(buf, 0, buf.Length);
                if (read <= 0) return null;
                string text;
                if (read >= 2 && buf[0] == 0xFF && buf[1] == 0xFE)
                {
                    int len = (read - 2) & ~1;
                    text = Encoding.Unicode.GetString(buf, 2, len);
                }
                else if (read >= 2 && buf[0] == 0xFE && buf[1] == 0xFF)
                {
                    int len = (read - 2) & ~1;
                    text = Encoding.BigEndianUnicode.GetString(buf, 2, len);
                }
                else
                {
                    for (int i = 0; i < read; i++)
                        if (buf[i] == 0) return null; // binary
                    int valid = read;
                    if (read == buf.Length)
                    {
                        // Avoid splitting a multi-byte UTF-8 character at the buffer boundary.
                        int back = 0;
                        while (valid > 0 && back < 4 && (buf[valid - 1] & 0xC0) == 0x80) { valid--; back++; }
                        if (valid > 0 && (buf[valid - 1] & 0x80) != 0)
                        {
                            byte lead = buf[valid - 1];
                            int expected = (lead & 0xE0) == 0xC0 ? 2 : (lead & 0xF0) == 0xE0 ? 3 : (lead & 0xF8) == 0xF0 ? 4 : 1;
                            if (back + 1 < expected) valid--;
                            else valid = read;
                        }
                    }
                    text = Encoding.UTF8.GetString(buf, 0, valid);
                }
                text = text.TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n').Trim();
                if (text.Length == 0) return null;
                string[] lines = text.Split('\n');
                int take = Math.Min(lines.Length, 8);
                bool more = lines.Length > 8 || read == buf.Length;
                header = more ? "8+ lines" : (take == 1 ? "1 line" : take + " lines");
                return string.Join("\n", lines, 0, take);
            }
            catch (Exception) { return null; }
        }

        // Peeks at the entries inside a .zip archive without extracting; skips cloud-only or corrupt archives.
        internal static string ReadZipSnippet(string path, out string header)
        {
            header = null;
            if (!IsZipPreviewable(path)) return null;
            try
            {
                if (IsCloudOnly(path)) return null;
                string extPath = ExtendedPath(path);
                var names = new List<string>(8);
                int total = 0;
                using (var fs = new FileStream(extPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var zip = new ZipArchive(fs, ZipArchiveMode.Read, true))
                {
                    var entries = zip.Entries;
                    for (int i = 0; i < entries.Count; i++)
                    {
                        string full = entries[i].FullName;
                        if (string.IsNullOrEmpty(full) || full.EndsWith("/", StringComparison.Ordinal) || full.EndsWith("\\", StringComparison.Ordinal))
                            continue;
                        total++;
                        if (names.Count < 6) names.Add(full);
                    }
                }
                if (total == 0) return null;
                header = total == 1 ? "1 file" : total + " files";
                if (total > names.Count) names.Add("+" + (total - names.Count) + " more");
                return string.Join("\n", names);
            }
            catch (Exception) { return null; }
        }

        // Keeps the first (newest / highest-ranked) file per distinct parent directory for Folder Picker mode.
        internal static List<RecentFile> DedupeByFolder(IList<RecentFile> files)
        {
            var result = new List<RecentFile>();
            if (files == null || files.Count == 0) return result;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < files.Count; i++)
            {
                RecentFile f = files[i];
                string dir = null;
                try { dir = Path.GetDirectoryName(f.Path); }
                catch (Exception) { continue; }
                if (string.IsNullOrEmpty(dir)) continue;
                if (seen.Add(dir)) result.Add(f);
            }
            return result;
        }

        internal static string FolderName(string path)
        {
            string dir = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(dir)) return "";
            string leaf = Path.GetFileName(dir);
            return string.IsNullOrEmpty(leaf) ? dir : leaf;
        }

        internal static string ExtensionBadge(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            string ext = Path.GetExtension(path);
            if (string.IsNullOrEmpty(ext) || ext.Length < 2) return "";
            ext = ext.Substring(1).ToUpperInvariant();
            return ext.Length <= 4 ? ext : ext.Substring(0, 4);
        }

        internal static string PickWritableFolder(IList<string> folders)
        {
            if (folders != null)
            {
                for (int i = 0; i < folders.Count; i++)
                {
                    string f = folders[i];
                    if (string.IsNullOrWhiteSpace(f)) continue;
                    try
                    {
                        string full = Path.GetFullPath(f);
                        if (Directory.Exists(ExtendedPath(full))) return full;
                    }
                    catch (Exception) { }
                }
            }
            return Path.GetTempPath().TrimEnd('\\');
        }

        internal static string UniqueFilePath(string dir, string stem, string ext)
        {
            string candidate = Path.Combine(dir, stem + ext);
            if (!File.Exists(ExtendedPath(candidate))) return candidate;
            for (int n = 2; n < 1000; n++)
            {
                candidate = Path.Combine(dir, stem + " (" + n + ")" + ext);
                if (!File.Exists(ExtendedPath(candidate))) return candidate;
            }
            return Path.Combine(dir, stem + " " + Guid.NewGuid().ToString("N").Substring(0, 6) + ext);
        }

        internal static bool MatchesCategory(string path, FileCategory category)
        {
            return MatchesCategory(path, category, null);
        }

        internal static bool MatchesCategory(string path, FileCategory category, HashSet<string> dialogExts)
        {
            if (category == FileCategory.All) return true;
            if (string.IsNullOrEmpty(path)) return false;
            string ext = Path.GetExtension(path);
            if (string.IsNullOrEmpty(ext)) return false;
            if (category == FileCategory.Images) return ImageExts.Contains(ext);
            if (category == FileCategory.Videos) return VideoExts.Contains(ext);
            if (category == FileCategory.Docs) return DocExts.Contains(ext);
            if (category == FileCategory.Dialog) return dialogExts != null && dialogExts.Contains(ext);
            return true;
        }

        // Fast single-file metadata lookup (works for paths past 260 chars via ExtendedPath).
        internal static RecentFile InspectFile(string path, bool pinned)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            Entry e;
            IntPtr handle = FindFirstFile(ExtendedPath(path), out e);
            if (handle == new IntPtr(-1)) return null;
            FindClose(handle);
            if ((e.Attributes & FileAttributes.Directory) != 0) return null;
            long now = DateTime.UtcNow.ToFileTimeUtc();
            long created = StampTicks(e.Created, now), written = StampTicks(e.Written, now);
            long stamp = created > written ? created : written;
            return new RecentFile
            {
                Path = path,
                Pinned = pinned,
                WhenTicks = stamp,
                WhenUtc = stamp > 0 ? DateTime.FromFileTimeUtc(stamp) : DateTime.MinValue,
                Size = ((long)e.SizeHigh << 32) | e.SizeLow
            };
        }

        // The extended-length form. File.Exists and friends fail on plain paths past 260
        // characters; a \\?\ path works without longPathAware in the manifest.
        internal static string ExtendedPath(string path)
        {
            if (string.IsNullOrEmpty(path) || path.StartsWith(@"\\?\", StringComparison.Ordinal))
                return path;
            if (path.StartsWith(@"\\", StringComparison.Ordinal))
                return @"\\?\UNC\" + path.Substring(2);
            return @"\\?\" + path;
        }

        private static bool Allowed(Entry e)
        {
            if ((e.Attributes & (FileAttributes.System | FileAttributes.Hidden)) != 0) return false;
            // Allow Windows Cloud Files API placeholders (OneDrive, iCloud, Dropbox, Google Drive)
            // and legacy OneDrive tags. Never follow a junction or symbolic link directory.
            if ((e.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) !=
                (FileAttributes.Directory | FileAttributes.ReparsePoint)) return true;
            return (e.Tag & 0xffff0fffU) == 0x9000001aU || e.Tag == 0x80000021U;
        }

        // A file saved during the scan, or on a share whose clock runs a little ahead, is slightly
        // in the future: clamp it to now instead of dropping it. Far-future stamps are bogus.
        private static readonly long SkewTicks = TimeSpan.FromHours(1).Ticks;

        internal static long StampTicks(System.Runtime.InteropServices.ComTypes.FILETIME time, long now)
        {
            long ticks = ((long)time.dwHighDateTime << 32) | (uint)time.dwLowDateTime;
            if (ticks <= 0 || ticks > now + SkewTicks) return 0;
            return ticks < now ? ticks : now;
        }

        private static bool IsNoiseExtension(string name)
        {
            int dot = name.LastIndexOf('.');
            return dot >= 0 && Noise.Contains(name.Substring(dot));
        }

        private static int Compare(RecentFile a, RecentFile b)
        {
            int order = b.WhenTicks.CompareTo(a.WhenTicks);
            return order != 0 ? order : StringComparer.OrdinalIgnoreCase.Compare(a.Path, b.Path);
        }

        private static readonly IComparer<RecentFile> Order = Comparer<RecentFile>.Create(Compare);

        private static IntPtr OpenSearch(string pattern, out Entry e)
        {
            IntPtr handle = FindFirstFileEx(pattern, FindExInfoBasic, out e, FindExSearchNameMatch, IntPtr.Zero, FindFirstExLargeFetch);
            if (handle == new IntPtr(-1) && Marshal.GetLastWin32Error() == ErrorInvalidParameter)
                handle = FindFirstFile(pattern, out e);
            return handle;
        }

        internal static string RelativeFolder(string path, string root)
        {
            string dir = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(dir)) return "";
            string leaf = Path.GetFileName(dir);
            if (string.IsNullOrEmpty(leaf)) return dir;
            if (!string.IsNullOrEmpty(root))
            {
                string normRoot = root.Length > Path.GetPathRoot(root).Length ? root.TrimEnd('\\') : root;
                if (string.Equals(dir, normRoot, StringComparison.OrdinalIgnoreCase))
                    return leaf;
                string rootPrefix = normRoot.EndsWith("\\", StringComparison.Ordinal) ? normRoot : normRoot + "\\";
                if (dir.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    string rootLeaf = Path.GetFileName(normRoot);
                    string rel = dir.Substring(rootPrefix.Length);
                    if (rel.IndexOf('\\') < 0 && !string.IsNullOrEmpty(rootLeaf))
                        return rootLeaf + " \u203A " + leaf;
                    string parentDir = Path.GetDirectoryName(dir);
                    string parentLeaf = string.IsNullOrEmpty(parentDir) ? "" : Path.GetFileName(parentDir);
                    if (!string.IsNullOrEmpty(parentLeaf))
                        return parentLeaf + " \u203A " + leaf;
                }
            }
            return leaf;
        }

        private static bool HasNonAscii(string s)
        {
            for (int i = 0; i < s.Length; i++)
                if (s[i] >= 128) return true;
            return false;
        }

        // Strips diacritics (e.g. "héllo" -> "hello") with a fast ASCII bypass; maps folded indices back to source chars.
        private static string FoldText(string text, out int[] indexMap)
        {
            if (string.IsNullOrEmpty(text) || !HasNonAscii(text))
            {
                indexMap = null;
                return text ?? "";
            }
            var sb = new StringBuilder(text.Length);
            var map = new List<int>(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c < 128)
                {
                    sb.Append(c);
                    map.Add(i);
                    continue;
                }
                string decomposed = c.ToString().Normalize(NormalizationForm.FormD);
                bool added = false;
                for (int j = 0; j < decomposed.Length; j++)
                {
                    if (CharUnicodeInfo.GetUnicodeCategory(decomposed[j]) != UnicodeCategory.NonSpacingMark)
                    {
                        sb.Append(decomposed[j]);
                        map.Add(i);
                        added = true;
                    }
                }
                if (!added)
                {
                    sb.Append(c);
                    map.Add(i);
                }
            }
            indexMap = map.ToArray();
            return sb.ToString();
        }

        private static string FoldQuery(string text)
        {
            int[] unused;
            return FoldText(text, out unused);
        }

        private static bool IsBoundary(string text, int index)
        {
            if (index <= 0) return true;
            char prev = text[index - 1], cur = text[index];
            if (prev == ' ' || prev == '-' || prev == '_' || prev == '.' || prev == '\\' || prev == '/' || prev == '(' || prev == '[') return true;
            return char.IsLower(prev) && char.IsUpper(cur);
        }

        // Tight fuzzy subsequence match (diacritic-insensitive, prefers word/camelCase starts; rejects wildly sparse matches).
        internal static bool TryFuzzyMatch(string text, string token, bool[] mask)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(token)) return false;
            int[] map;
            string foldedText = FoldText(text, out map);
            string foldedTok = FoldQuery(token);
            if (foldedTok.Length < 2 || foldedTok.Length > foldedText.Length) return false;
            int[] picks = new int[foldedTok.Length];
            // Pass 1: prefer word-boundary or consecutive matches without huge jumps.
            int ti = 0;
            for (int i = 0; i < foldedText.Length && ti < foldedTok.Length; i++)
            {
                if (char.ToUpperInvariant(foldedText[i]) != char.ToUpperInvariant(foldedTok[ti])) continue;
                bool good = IsBoundary(foldedText, i) || (ti > 0 && i == picks[ti - 1] + 1);
                if (good && (ti == 0 || i - picks[ti - 1] <= 18)) picks[ti++] = i;
            }
            if (ti < foldedTok.Length)
            {
                // Pass 2: greedy tight subsequence.
                ti = 0;
                for (int i = 0; i < foldedText.Length && ti < foldedTok.Length; i++)
                {
                    if (char.ToUpperInvariant(foldedText[i]) == char.ToUpperInvariant(foldedTok[ti]))
                        picks[ti++] = i;
                }
                if (ti < foldedTok.Length) return false;
                int span = picks[foldedTok.Length - 1] - picks[0] + 1;
                if (span > foldedTok.Length * 3 + 6) return false;
            }
            if (mask != null)
            {
                for (int k = 0; k < picks.Length; k++)
                {
                    int orig = map == null ? picks[k] : map[picks[k]];
                    if (orig < mask.Length) mask[orig] = true;
                }
            }
            return true;
        }

        internal static bool FillHighlightMask(string text, string query, bool[] mask)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrWhiteSpace(query) || mask == null || mask.Length < text.Length) return false;
            int[] map;
            string foldedText = FoldText(text, out map);
            string[] tokens = query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            bool any = false;
            for (int t = 0; t < tokens.Length; t++)
            {
                string tok = FoldQuery(tokens[t]);
                if (tok.Length == 0) continue;
                int pos = 0;
                bool literalHit = false;
                while (pos < foldedText.Length)
                {
                    int hit = foldedText.IndexOf(tok, pos, StringComparison.OrdinalIgnoreCase);
                    if (hit < 0) break;
                    literalHit = true;
                    any = true;
                    for (int k = hit; k < hit + tok.Length; k++)
                    {
                        int orig = map == null ? k : map[k];
                        if (orig < mask.Length) mask[orig] = true;
                    }
                    pos = hit + tok.Length;
                }
                if (!literalHit && tok.Length >= 2 && TryFuzzyMatch(text, tok, mask))
                    any = true;
            }
            return any;
        }

        internal static bool MatchesQuery(string path, string query)
        {
            return MatchScore(path, null, query) > 0;
        }

        internal static bool MatchesQuery(string path, string root, string query)
        {
            return MatchScore(path, root, query) > 0;
        }

        // Higher score = stronger match (prefix/exact-ext > word-start > substring > folder > fuzzy initials). 0 = no match.
        internal static int MatchScore(string path, string root, string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return 1;
            string rawName = Path.GetFileName(path) ?? "";
            string name = FoldQuery(rawName);
            string ext = Path.GetExtension(name) ?? "";
            string dir = Path.GetDirectoryName(path) ?? "";
            string scope = "";
            if (!string.IsNullOrEmpty(root))
            {
                string normRoot = root.Length > Path.GetPathRoot(root).Length ? root.TrimEnd('\\') : root;
                string rootPrefix = normRoot.EndsWith("\\", StringComparison.Ordinal) ? normRoot : normRoot + "\\";
                string rootLeaf = Path.GetFileName(normRoot);
                if (string.Equals(dir, normRoot, StringComparison.OrdinalIgnoreCase))
                    scope = string.IsNullOrEmpty(rootLeaf) ? dir : rootLeaf;
                else if (dir.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
                    scope = (string.IsNullOrEmpty(rootLeaf) ? "" : rootLeaf + "\\") + dir.Substring(rootPrefix.Length);
            }
            if (scope.Length == 0 && dir.Length > 0)
            {
                string leaf = Path.GetFileName(dir);
                scope = string.IsNullOrEmpty(leaf) ? dir : leaf;
                string parent = Path.GetDirectoryName(dir);
                string parentLeaf = string.IsNullOrEmpty(parent) ? "" : Path.GetFileName(parent);
                if (!string.IsNullOrEmpty(parentLeaf) && !string.Equals(parentLeaf, "Users", StringComparison.OrdinalIgnoreCase))
                    scope = parentLeaf + "\\" + scope;
            }
            scope = FoldQuery(scope);
            string[] tokens = query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int total = 0;
            for (int i = 0; i < tokens.Length; i++)
            {
                string t = FoldQuery(tokens[i]);
                if (t.Length == 0) continue;
                bool exactExt = ext.Length > 1 && (string.Equals(ext, t, StringComparison.OrdinalIgnoreCase)
                    || (t[0] != '.' && string.Equals(ext.Substring(1), t, StringComparison.OrdinalIgnoreCase)));
                int nameHit = name.IndexOf(t, StringComparison.OrdinalIgnoreCase);
                if (nameHit == 0) total += 100;
                else if (exactExt) total += t[0] == '.' ? 100 : 90;
                else if (nameHit > 0 && IsBoundary(name, nameHit)) total += 80;
                else if (nameHit > 0) total += 60;
                else if (scope.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0) total += 40;
                else if (t.Length >= 2 && TryFuzzyMatch(name, t, null)) total += 20;
                else return 0;
            }
            return total;
        }

        internal static string FormatSize(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return Math.Max(1, (bytes + 512) / 1024) + " KB";
            if (bytes < 1024L * 1024 * 1024)
                return string.Format(CultureInfo.InvariantCulture, "{0:0.#} MB", bytes / (1024.0 * 1024.0));
            return string.Format(CultureInfo.InvariantCulture, "{0:0.##} GB", bytes / (1024.0 * 1024.0 * 1024.0));
        }

        private static void RaiseCutoff(ref long sharedCutoff, long candidate)
        {
            while (true)
            {
                long current = Interlocked.Read(ref sharedCutoff);
                if (candidate <= current) return;
                if (Interlocked.CompareExchange(ref sharedCutoff, candidate, current) == current) return;
            }
        }

        private static List<RecentFile> ScanRoot(string root, int count, long now, long deadline,
            CancellationToken cancel, ConcurrentDictionary<string, byte> seenDirs, ref long sharedCutoff)
        {
            var best = new List<RecentFile>(count > 0 && count < 128 ? count + 1 : 16);
            var queue = new Queue<KeyValuePair<string, int>>();
            queue.Enqueue(new KeyValuePair<string, int>(root, 0));
            long localCutoff = Interlocked.Read(ref sharedCutoff);
            while (queue.Count > 0 && !cancel.IsCancellationRequested && Stopwatch.GetTimestamp() < deadline)
            {
                long sharedNow = Interlocked.Read(ref sharedCutoff);
                if (sharedNow > localCutoff) localCutoff = sharedNow;
                var dir = queue.Dequeue();
                string prefix = dir.Key.EndsWith("\\", StringComparison.Ordinal) ? dir.Key : dir.Key + "\\";
                string native = ExtendedPath(prefix);
                Entry e;
                if (dir.Value == 0 && dir.Key.Length > Path.GetPathRoot(dir.Key).Length)
                {
                    IntPtr info = FindFirstFile(ExtendedPath(dir.Key), out e);
                    if (info == new IntPtr(-1)) continue;
                    FindClose(info);
                    if (!Allowed(e) || (e.Attributes & FileAttributes.Directory) == 0) continue;
                }
                if (dir.Value > 0 && GetFileAttributes(native + ".git") != UInt32.MaxValue) continue;
                IntPtr handle = OpenSearch(native + "*", out e);
                if (handle == new IntPtr(-1)) continue;
                int checks = 0;
                try
                {
                    do
                    {
                        if ((++checks & 63) == 0)
                        {
                            if (cancel.IsCancellationRequested || Stopwatch.GetTimestamp() >= deadline) break;
                            long shared = Interlocked.Read(ref sharedCutoff);
                            if (shared > localCutoff) localCutoff = shared;
                        }
                        if (!Allowed(e)) continue;
                        string name = e.Name;
                        if ((e.Attributes & FileAttributes.Directory) != 0)
                        {
                            if (dir.Value < 5 && !name.StartsWith(".", StringComparison.Ordinal) && !SkipDirs.Contains(name))
                            {
                                string sub = prefix + name;
                                if (seenDirs.TryAdd(sub, 0)) queue.Enqueue(new KeyValuePair<string, int>(sub, dir.Value + 1));
                            }
                            continue;
                        }
                        if ((e.SizeHigh | e.SizeLow) == 0) continue;
                        long created = StampTicks(e.Created, now), written = StampTicks(e.Written, now);
                        long stamp = created > written ? created : written;
                        if (localCutoff > 0 && stamp < localCutoff) continue;
                        if (name.StartsWith("~$", StringComparison.Ordinal) ||
                            String.Equals(name, "Thumbs.db", StringComparison.OrdinalIgnoreCase) ||
                            String.Equals(name, "desktop.ini", StringComparison.OrdinalIgnoreCase) ||
                            IsNoiseExtension(name)) continue;
                        var file = new RecentFile
                        {
                            Path = prefix + name,
                            Root = root,
                            WhenTicks = stamp,
                            WhenUtc = stamp > 0 ? DateTime.FromFileTimeUtc(stamp) : DateTime.MinValue,
                            Size = ((long)e.SizeHigh << 32) | e.SizeLow
                        };
                        int index = best.BinarySearch(file, Order);
                        if (index >= 0 || ~index >= count) continue;
                        best.Insert(~index, file);
                        if (best.Count > count) best.RemoveAt(count);
                        if (best.Count == count)
                        {
                            long floor = best[count - 1].WhenTicks;
                            if (floor > localCutoff)
                            {
                                localCutoff = floor;
                                RaiseCutoff(ref sharedCutoff, floor);
                            }
                        }
                    } while (FindNextFile(handle, out e));
                }
                finally { FindClose(handle); }
            }
            return best;
        }

        public static List<RecentFile> Find(IEnumerable<string> roots, int count, TimeSpan budget)
        {
            return Find(roots, count, budget, CancellationToken.None);
        }

        public static List<RecentFile> Find(IEnumerable<string> roots, int count, TimeSpan budget, CancellationToken cancel)
        {
            if (roots == null || count <= 0 || budget <= TimeSpan.Zero || cancel.IsCancellationRequested)
                return new List<RecentFile>();
            long deadline = budget.TotalSeconds >= 86400
                ? long.MaxValue
                : Stopwatch.GetTimestamp() + (long)(budget.TotalSeconds * Stopwatch.Frequency);
            var seenDirs = new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
            var validRoots = new List<string>();
            long now = DateTime.UtcNow.ToFileTimeUtc();
            foreach (string raw in roots)
            {
                if (cancel.IsCancellationRequested || Stopwatch.GetTimestamp() >= deadline) break;
                if (String.IsNullOrWhiteSpace(raw)) continue;
                string root;
                try { root = Path.GetFullPath(raw); }
                catch (ArgumentException) { continue; }
                catch (IOException) { continue; }
                catch (NotSupportedException) { continue; }
                catch (System.Security.SecurityException) { continue; }
                if (root.StartsWith(@"\\?\", StringComparison.Ordinal) || root.StartsWith(@"\\.\", StringComparison.Ordinal)) continue;
                if (root.Length > Path.GetPathRoot(root).Length) root = root.TrimEnd('\\');
                string leaf = Path.GetFileName(root);
                if (leaf.StartsWith(".", StringComparison.Ordinal) || SkipDirs.Contains(leaf)) continue;
                if (seenDirs.TryAdd(root, 0)) validRoots.Add(root);
            }
            if (validRoots.Count == 0) return new List<RecentFile>();
            long sharedCutoff = 0;
            if (validRoots.Count == 1)
                return ScanRoot(validRoots[0], count, now, deadline, cancel, seenDirs, ref sharedCutoff);

            var lists = new List<RecentFile>[validRoots.Count];
            var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Min(validRoots.Count, Math.Max(2, Environment.ProcessorCount)) };
            Parallel.For(0, validRoots.Count, options, i =>
            {
                lists[i] = ScanRoot(validRoots[i], count, now, deadline, cancel, seenDirs, ref sharedCutoff);
            });

            var unique = new Dictionary<string, RecentFile>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < lists.Length; i++)
            {
                List<RecentFile> part = lists[i];
                if (part == null) continue;
                for (int j = 0; j < part.Count; j++)
                {
                    RecentFile f = part[j];
                    if (!unique.ContainsKey(f.Path)) unique[f.Path] = f;
                }
            }
            var merged = new List<RecentFile>(unique.Values);
            merged.Sort(Order);
            if (merged.Count > count) merged.RemoveRange(count, merged.Count - count);
            return merged;
        }
    }
}
