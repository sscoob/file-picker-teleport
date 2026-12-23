using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace FilePickerTeleport
{
    internal enum DialogKind { None, File, Folder }

    internal static class FileDialogFiller
    {
        internal delegate bool WindowCallback(IntPtr hwnd, IntPtr param);
        [DllImport("user32")]
        internal static extern bool EnumChildWindows(IntPtr parent, WindowCallback callback, IntPtr param);
        [DllImport("user32", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int capacity);
        [DllImport("user32")]
        internal static extern int GetDlgCtrlID(IntPtr hwnd);
        [DllImport("user32")]
        internal static extern IntPtr GetParent(IntPtr hwnd);
        [DllImport("user32")]
        private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        [DllImport("user32")]
        private static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32")]
        private static extern bool IsWindowEnabled(IntPtr hwnd);
        [DllImport("user32", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")]
        private static extern IntPtr Send(IntPtr hwnd, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
        [DllImport("user32", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")]
        private static extern IntPtr Write(IntPtr hwnd, uint msg, IntPtr w, string text, uint flags, uint timeout, out IntPtr result);
        [DllImport("user32", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")]
        private static extern IntPtr Read(IntPtr hwnd, uint msg, IntPtr w, StringBuilder text, uint flags, uint timeout, out IntPtr result);

        [StructLayout(LayoutKind.Sequential)]
        private struct GuiThreadInfo
        {
            public int Size, Flags;
            public IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret;
            public int Left, Top, Right, Bottom;
        }

        [DllImport("user32")]
        private static extern bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);
        [DllImport("user32")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, IntPtr pid);

        internal static string ClassName(IntPtr hwnd)
        {
            return ClassName(hwnd, new StringBuilder(128));
        }

        private static string ClassName(IntPtr hwnd, StringBuilder buffer)
        {
            buffer.Clear();
            GetClassName(hwnd, buffer, buffer.Capacity);
            return buffer.ToString();
        }

        private static IntPtr FindEdit(IntPtr dialog, out bool folder)
        {
            folder = false;
            var buf = new StringBuilder(128);
            if (dialog == IntPtr.Zero || GetAncestor(dialog, 2) != dialog || ClassName(dialog, buf) != "#32770") return IntPtr.Zero;
            IntPtr edit = IntPtr.Zero;
            bool shell = false, modern = false, nameCombo = false, ambiguous = false;
            EnumChildWindows(dialog, delegate(IntPtr hwnd, IntPtr unused)
            {
                string cls = ClassName(hwnd, buf);
                if (cls == "SHELLDLL_DefView") shell = true;
                if (cls == "DUIViewWndClassName" && GetParent(hwnd) == dialog) modern = true;
                if (cls == "ComboBoxEx32" && GetDlgCtrlID(hwnd) == 1148) nameCombo = true;
                if (cls != "Edit" || !IsWindowVisible(hwnd) || !IsWindowEnabled(hwnd)) return true;
                int id = GetDlgCtrlID(hwnd);
                IntPtr parent = GetParent(hwnd);
                bool known = parent == dialog && (id == 1148 || id == 1152);
                if (ClassName(parent, buf) == "ComboBox")
                {
                    IntPtr outer = GetParent(parent);
                    known = (GetDlgCtrlID(outer) == 1148 && ClassName(outer, buf) == "ComboBoxEx32") ||
                        (GetDlgCtrlID(parent) == 1148) ||
                        (id == 1001 && ClassName(outer, buf) == "FloatNotifySink" &&
                         ClassName(GetParent(outer), buf) == "DirectUIHWND" &&
                         ClassName(GetParent(GetParent(outer)), buf) == "DUIViewWndClassName");
                }
                if (known)
                {
                    ambiguous |= edit != IntPtr.Zero;
                    edit = hwnd;
                }
                return true;
            }, IntPtr.Zero);
            // The modern folder picker uses a direct edt1 instead of the filename combo.
            // Legacy templates can also have edt1, so require the modern shell layout.
            folder = modern && !nameCombo && edit != IntPtr.Zero && GetParent(edit) == dialog && GetDlgCtrlID(edit) == 1152;
            return shell && !ambiguous ? edit : IntPtr.Zero;
        }

        public static DialogKind Detect(IntPtr hwnd)
        {
            bool folder;
            if (FindEdit(hwnd, out folder) == IntPtr.Zero) return DialogKind.None;
            return folder ? DialogKind.Folder : DialogKind.File;
        }

        public static bool IsFileDialog(IntPtr hwnd)
        {
            return Detect(hwnd) != DialogKind.None;
        }

        // Windows restores a dialog's old focus when it is activated, so call this after activating it.
        public static void Focus(IntPtr dialog)
        {
            bool folder;
            IntPtr edit = FindEdit(dialog, out folder), result;
            if (edit == IntPtr.Zero) return;
            Send(dialog, 0x28, edit, new IntPtr(1), 0x23, 250, out result);
            Send(edit, 0xb1, new IntPtr(32767), new IntPtr(32767), 0x23, 250, out result);
        }

        public static bool Fill(IntPtr dialog, string path)
        {
            bool folder;
            IntPtr edit = FindEdit(dialog, out folder);
            if (edit == IntPtr.Zero || String.IsNullOrWhiteSpace(path) || path.Length > 32767 || path.IndexOf('\0') >= 0) return false;
            if (folder)
            {
                try { path = Path.GetDirectoryName(path); }
                catch (ArgumentException) { return false; }
                catch (IOException) { return false; }
                catch (NotSupportedException) { return false; }
                if (String.IsNullOrEmpty(path)) return false;
            }
            IntPtr result;
            const uint flags = 0x23; // Block reentrancy, abort hung sends, fail if the window exits.
            if (Send(dialog, 0x28, edit, new IntPtr(1), flags, 250, out result) == IntPtr.Zero ||
                Write(edit, 0x0c, IntPtr.Zero, path, flags, 250, out result) == IntPtr.Zero || result == IntPtr.Zero ||
                Send(edit, 0xb1, new IntPtr(path.Length), new IntPtr(path.Length), flags, 250, out result) == IntPtr.Zero) return false;
            var actual = new StringBuilder(path.Length + 2);
            var gui = new GuiThreadInfo { Size = Marshal.SizeOf(typeof(GuiThreadInfo)) };
            uint thread = GetWindowThreadProcessId(edit, IntPtr.Zero);
            return thread != 0 && GetGUIThreadInfo(thread, ref gui) && gui.Focus == edit &&
                Read(edit, 0x0d, new IntPtr(actual.Capacity), actual, flags, 250, out result) != IntPtr.Zero &&
                String.Equals(actual.ToString(), path, StringComparison.Ordinal);
        }
    }
}
