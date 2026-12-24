using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace FilePickerTeleport
{
    internal enum FileCategory { All, Images, Videos, Docs }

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

        internal static bool MatchesCategory(string path, FileCategory category)
        {
            if (category == FileCategory.All) return true;
            if (string.IsNullOrEmpty(path)) return false;
            string ext = Path.GetExtension(path);
            if (string.IsNullOrEmpty(ext)) return false;
            if (category == FileCategory.Images) return ImageExts.Contains(ext);
            if (category == FileCategory.Videos) return VideoExts.Contains(ext);
            if (category == FileCategory.Docs) return DocExts.Contains(ext);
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

        internal static bool MatchesQuery(string path, string query)
        {
            return MatchesQuery(path, null, query);
        }

        internal static bool MatchesQuery(string path, string root, string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;
            string name = Path.GetFileName(path) ?? "";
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
            string[] tokens = query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < tokens.Length; i++)
            {
                string t = tokens[i];
                if (name.IndexOf(t, StringComparison.OrdinalIgnoreCase) < 0 &&
                    scope.IndexOf(t, StringComparison.OrdinalIgnoreCase) < 0)
                    return false;
            }
            return true;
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
