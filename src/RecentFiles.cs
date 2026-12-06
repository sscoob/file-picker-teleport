using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace FilePickerTeleport
{
    internal sealed class RecentFile
    {
        public string Path;
        public DateTime WhenUtc;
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

        [DllImport("kernel32", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindFirstFile(string path, out Entry data);
        [DllImport("kernel32", CharSet = CharSet.Unicode)]
        private static extern bool FindNextFile(IntPtr handle, out Entry data);
        [DllImport("kernel32")]
        private static extern bool FindClose(IntPtr handle);
        [DllImport("kernel32", CharSet = CharSet.Unicode)]
        private static extern uint GetFileAttributes(string path);

        private static readonly HashSet<string> Noise = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".crdownload", ".part", ".partial", ".download", ".tmp", ".opdownload", ".lnk", ".url" };
        private static readonly HashSet<string> SkipDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "node_modules", "$RECYCLE.BIN", "__pycache__" };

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
            // Cloud placeholders have 16 related tags. Never follow a junction or symbolic link directory.
            return (e.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) !=
                (FileAttributes.Directory | FileAttributes.ReparsePoint) || (e.Tag & 0xffff0fffU) == 0x9000001aU;
        }

        private static DateTime Stamp(System.Runtime.InteropServices.ComTypes.FILETIME time, long now)
        {
            long ticks = ((long)time.dwHighDateTime << 32) | (uint)time.dwLowDateTime;
            return ticks > 0 && ticks <= now ? DateTime.FromFileTimeUtc(ticks) : DateTime.MinValue;
        }

        private static bool IsNoiseExtension(string name)
        {
            int dot = name.LastIndexOf('.');
            return dot >= 0 && Noise.Contains(name.Substring(dot));
        }

        private static int Compare(RecentFile a, RecentFile b)
        {
            int order = b.WhenUtc.CompareTo(a.WhenUtc);
            return order != 0 ? order : StringComparer.OrdinalIgnoreCase.Compare(a.Path, b.Path);
        }

        private static readonly IComparer<RecentFile> Order = Comparer<RecentFile>.Create(Compare);

        public static List<RecentFile> Find(IEnumerable<string> roots, int count, TimeSpan budget)
        {
            var best = new List<RecentFile>();
            if (roots == null || count <= 0 || budget <= TimeSpan.Zero) return best;
            var watch = Stopwatch.StartNew();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var queue = new Queue<KeyValuePair<string, int>>();
            long now = DateTime.UtcNow.ToFileTimeUtc();
            foreach (string raw in roots)
            {
                if (watch.Elapsed >= budget) break;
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
                if (seen.Add(root)) queue.Enqueue(new KeyValuePair<string, int>(root, 0));
            }
            while (queue.Count > 0 && watch.Elapsed < budget)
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
                IntPtr handle = FindFirstFile(native + "*", out e);
                if (handle == new IntPtr(-1)) continue;
                try
                {
                    do
                    {
                        if (watch.Elapsed >= budget) break;
                        if (!Allowed(e)) continue;
                        string name = e.Name;
                        string path = prefix + name;
                        if ((e.Attributes & FileAttributes.Directory) != 0)
                        {
                            if (dir.Value < 5 && !name.StartsWith(".", StringComparison.Ordinal) &&
                                !SkipDirs.Contains(name) && seen.Add(path))
                                queue.Enqueue(new KeyValuePair<string, int>(path, dir.Value + 1));
                            continue;
                        }
                        if ((e.SizeHigh | e.SizeLow) == 0 || name.StartsWith("~$", StringComparison.Ordinal) ||
                            String.Equals(name, "Thumbs.db", StringComparison.OrdinalIgnoreCase) ||
                            String.Equals(name, "desktop.ini", StringComparison.OrdinalIgnoreCase) ||
                            IsNoiseExtension(name)) continue;
                        DateTime created = Stamp(e.Created, now), written = Stamp(e.Written, now);
                        var file = new RecentFile { Path = path, WhenUtc = created > written ? created : written };
                        int index = best.BinarySearch(file, Order);
                        if (index >= 0 || ~index >= count) continue;
                        best.Insert(~index, file);
                        if (best.Count > count) best.RemoveAt(count);
                    } while (FindNextFile(handle, out e));
                }
                finally { FindClose(handle); }
            }
            return best;
        }
    }
}
