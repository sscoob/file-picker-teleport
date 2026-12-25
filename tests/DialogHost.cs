using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FilePickerTeleport
{
    internal static class DialogHost
    {
        [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileDialog
        {
            [PreserveSig] int Show(IntPtr parent);
            void SetFileTypes(uint count, IntPtr filters);
            void SetFileTypeIndex(uint index);
            void GetFileTypeIndex(out uint index);
            void Advise(IntPtr events, out uint cookie);
            void Unadvise(uint cookie);
            void SetOptions(uint options);
            void GetOptions(out uint options);
            void SetDefaultFolder(IShellItem folder);
            void SetFolder(IShellItem folder);
            void GetFolder(out IShellItem folder);
            void GetCurrentSelection(out IShellItem selection);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetFileName(out IntPtr name);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
            void GetResult(out IShellItem item);
            void AddPlace(IShellItem item, uint position);
            void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string extension);
            void Close(int hr);
            void SetClientGuid(ref Guid guid);
        }
        [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler(IntPtr ctx, ref Guid handler, ref Guid iid, out IntPtr result);
            void GetParent(out IShellItem parent);
            void GetDisplayName(uint format, [MarshalAs(UnmanagedType.LPWStr)] out string name);
        }
        [DllImport("shell32", CharSet = CharSet.Unicode, PreserveSig = false)]
        private static extern void SHCreateItemFromParsingName(string path, IntPtr ctx, ref Guid iid, out IShellItem item);
        [DllImport("user32", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateWindowEx(int exStyle, string cls, string title, int style,
            int x, int y, int width, int height, IntPtr parent, IntPtr id, IntPtr instance, IntPtr data);

        public static int Run(string kind, string path)
        {
            if (kind == "message")
            {
                MessageBox.Show("Test message", "Teleport test");
                return 0;
            }
            if (kind == "other")
            {
                IntPtr hwnd = CreateWindowEx(0, "#32770", "Teleport test", 0x10c80000, 150, 150, 260, 150,
                    IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                CreateWindowEx(0, "Edit", "", 0x50000000, 10, 10, 120, 24, hwnd, new IntPtr(1152), IntPtr.Zero, IntPtr.Zero);
                Application.Run();
                return 0;
            }
            if (kind == "legacy")
            {
                using (var dialog = new OpenFileDialog { AutoUpgradeEnabled = false, InitialDirectory = Path.GetDirectoryName(path),
                    RestoreDirectory = true, ShowHelp = true, Title = "Teleport test" })
                    return dialog.ShowDialog() == DialogResult.Cancel ? 0 : 1;
            }
            if (kind == "multi")
            {
                string[] want = path.Split('|');
                using (var dialog = new OpenFileDialog { InitialDirectory = Path.GetDirectoryName(want[0]),
                    Multiselect = true, RestoreDirectory = true, Title = "Teleport test" })
                {
                    if (dialog.ShowDialog() != DialogResult.OK) return 1;
                    if (dialog.FileNames.Length != want.Length) return 2;
                    for (int i = 0; i < want.Length; i++)
                    {
                        bool found = false;
                        for (int j = 0; j < dialog.FileNames.Length; j++)
                            if (String.Equals(dialog.FileNames[j], want[i], StringComparison.OrdinalIgnoreCase)) found = true;
                        if (!found) return 3;
                    }
                    return 0;
                }
            }
            Guid cls = new Guid(kind == "save" ? "C0B4E2F3-BA21-4773-8DBA-335EC946EB8B" : "DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7");
            var picker = (IFileDialog)Activator.CreateInstance(Type.GetTypeFromCLSID(cls));
            uint options;
            picker.GetOptions(out options);
            picker.SetOptions(options | 0x02000000U | 8U | (kind == "folder" ? 32U : 0U));
            Guid client = new Guid("1becc72d-72dc-4508-8dcc-44f5c9751cdc");
            picker.SetClientGuid(ref client);
            IShellItem folder;
            Guid iid = typeof(IShellItem).GUID;
            SHCreateItemFromParsingName(Path.GetDirectoryName(path), IntPtr.Zero, ref iid, out folder);
            picker.SetFolder(folder);
            picker.SetTitle("Teleport test");
            int hr = picker.Show(IntPtr.Zero);
            if (kind != "open") return hr == unchecked((int)0x800704c7) ? 0 : 1;
            if (hr != 0) return 1;
            IShellItem result;
            picker.GetResult(out result);
            string actual;
            result.GetDisplayName(0x80058000U, out actual);
            return String.Equals(actual, path, StringComparison.Ordinal) ? 0 : 1;
        }
    }
}
