using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace FilePickerTeleport
{
    internal enum Placement { OverWindow, MiddleOfScreen, BottomOfScreen }

    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo { public int Size; public Rect Monitor, Work; public int Flags; }

        [StructLayout(LayoutKind.Sequential)]
        private struct Size { public int Width, Height; }

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemImageFactory
        {
            [PreserveSig] int GetImage(Size size, int flags, out IntPtr bitmap);
        }

        [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
        private class FileOpenDialogCom { }

        [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler();
            void GetParent();
            [PreserveSig] int GetDisplayName(uint sigdnName, out IntPtr ppszName);
            void GetAttributes();
            void Compare();
        }

        [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileDialog
        {
            [PreserveSig] int Show(IntPtr parent);
            void SetFileTypes();
            void SetFileTypeIndex();
            void GetFileTypeIndex();
            void Advise();
            void Unadvise();
            [PreserveSig] int SetOptions(uint fos);
            [PreserveSig] int GetOptions(out uint fos);
            void SetDefaultFolder();
            void SetFolder();
            void GetFolder();
            void GetCurrentSelection();
            void SetFileName();
            void GetFileName();
            [PreserveSig] int SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
            void SetOkButtonLabel();
            void SetFileNameLabel();
            [PreserveSig] int GetResult(out IShellItem item);
        }

        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] public static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] public static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] public static extern bool UnregisterHotKey(IntPtr window, int id);
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetWindowRect(IntPtr window, out Rect rect);
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
        [DllImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DeleteObject(IntPtr handle);
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] public static extern bool AllowSetForegroundWindow(int processId);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
        [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr min, IntPtr max);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHCreateItemFromParsingName(string path, IntPtr context, [MarshalAs(UnmanagedType.LPStruct)] Guid id, out IShellItemImageFactory item);

        // True for this app's own windows, such as the tray menu.
        public static bool IsOwnWindow(IntPtr window)
        {
            uint pid;
            return window != IntPtr.Zero && GetWindowThreadProcessId(window, out pid) != 0 && pid == GetCurrentProcessId();
        }

        public static void TrimWorkingSet()
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, false);
            SetProcessWorkingSetSize(GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1));
        }

        public static void DarkTitleBar(IntPtr window)
        {
            const int immersiveDarkMode = 20;
            int on = 1;
            DwmSetWindowAttribute(window, immersiveDarkMode, ref on, sizeof(int)); // Ignored before Windows 10 2004.
        }

        // Places window relative to target, kept inside target's monitor.
        public static void Place(IntPtr window, IntPtr target, Placement placement)
        {
            const uint nearest = 2, noSizeNoZOrderNoActivate = 0x15;
            var info = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
            if (!GetMonitorInfo(MonitorFromWindow(target, nearest), ref info)) return;
            Rect area = info.Work, over, own;
            if (placement != Placement.OverWindow || !GetWindowRect(target, out over)
                || over.Right <= over.Left || over.Bottom <= over.Top
                || over.Right <= area.Left || over.Left >= area.Right
                || over.Bottom <= area.Top || over.Top >= area.Bottom)
                over = area;
            // Twice: landing on a monitor with another DPI resizes the window.
            for (int i = 0; i < 2; i++)
            {
                if (!GetWindowRect(window, out own)) return;
                int w = own.Right - own.Left, h = own.Bottom - own.Top;
                int x = Math.Max(area.Left, Math.Min((over.Left + over.Right - w) / 2, area.Right - w));
                int wanted = placement == Placement.BottomOfScreen ? area.Bottom - 2 * h : (over.Top + over.Bottom - h) / 2;
                int y = Math.Max(area.Top, Math.Min(wanted, area.Bottom - h));
                SetWindowPos(window, IntPtr.Zero, x, y, 0, 0, noSizeNoZOrderNoActivate);
            }
        }

        // Keeps an already-placed window inside its monitor's work area (e.g. after Quick Preview expands).
        public static void KeepOnScreen(IntPtr window)
        {
            const uint nearest = 2, noSizeNoZOrderNoActivate = 0x15;
            var info = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
            Rect own;
            if (!GetMonitorInfo(MonitorFromWindow(window, nearest), ref info) || !GetWindowRect(window, out own)) return;
            Rect area = info.Work;
            int w = own.Right - own.Left, h = own.Bottom - own.Top;
            int x = Math.Max(area.Left, Math.Min(own.Left, area.Right - w));
            int y = Math.Max(area.Top, Math.Min(own.Top, area.Bottom - h));
            if (x != own.Left || y != own.Top)
                SetWindowPos(window, IntPtr.Zero, x, y, 0, 0, noSizeNoZOrderNoActivate);
        }

        // Thumbnail, or the file type icon. Null when Windows has neither.
        public static BitmapSource Thumbnail(string path, bool iconOnly, int pixels)
        {
            const int resizeToFit = 0, icon = 4;
            IShellItemImageFactory item;
            if (SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out item) != 0) return null;
            IntPtr bitmap = IntPtr.Zero;
            try
            {
                if (item.GetImage(new Size { Width = pixels, Height = pixels }, iconOnly ? icon : resizeToFit, out bitmap) != 0) return null;
                BitmapSource image = Imaging.CreateBitmapSourceFromHBitmap(bitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                image.Freeze();
                return image;
            }
            finally
            {
                if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
                Marshal.ReleaseComObject(item);
            }
        }

        // Modern Windows folder picker (Explorer style with address bar and Quick Access).
        // Returns true if the dialog ran cleanly (path is null when cancelled); false to fall back.
        public static bool TryPickFolder(IntPtr owner, string title, out string path)
        {
            path = null;
            IFileDialog dialog = null;
            IShellItem item = null;
            IntPtr namePtr = IntPtr.Zero;
            try
            {
                dialog = (IFileDialog)new FileOpenDialogCom();
                uint options;
                if (dialog.GetOptions(out options) != 0) return false;
                const uint pickFolders = 0x20u, forceFileSystem = 0x40u, pathMustExist = 0x800u;
                if (dialog.SetOptions(options | pickFolders | forceFileSystem | pathMustExist) != 0) return false;
                if (!string.IsNullOrEmpty(title)) dialog.SetTitle(title);
                int hr = dialog.Show(owner);
                const int errorCancelled = unchecked((int)0x800704C7);
                if (hr == errorCancelled) return true;
                if (hr != 0) return false;
                if (dialog.GetResult(out item) != 0 || item == null) return true;
                const uint sigdnFileSysPath = 0x80058000u;
                if (item.GetDisplayName(sigdnFileSysPath, out namePtr) == 0 && namePtr != IntPtr.Zero)
                    path = Marshal.PtrToStringUni(namePtr);
                return true;
            }
            catch (COMException) { return false; }
            catch (InvalidCastException) { return false; }
            finally
            {
                if (namePtr != IntPtr.Zero) Marshal.FreeCoTaskMem(namePtr);
                if (item != null) Marshal.ReleaseComObject(item);
                if (dialog != null) Marshal.ReleaseComObject(dialog);
            }
        }
    }
}
