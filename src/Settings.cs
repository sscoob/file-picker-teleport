using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows.Input;

namespace FilePickerTeleport
{
    internal sealed class Settings
    {
        // Saved as numbers: JavaScriptSerializer writes these enums as numbers but cannot read them back.
        public int ModifierBits { get; set; }
        public int KeyNumber { get; set; }
        [ScriptIgnore] public ModifierKeys Modifiers { get { return (ModifierKeys)ModifierBits; } set { ModifierBits = (int)value; } }
        [ScriptIgnore] public Key Key { get { return (Key)KeyNumber; } set { KeyNumber = (int)value; } }
        public List<string> Folders { get; set; }
        public List<string> Pinned { get; set; }

        // A settings.json beside the exe makes the app portable.
        private static string FilePath
        {
            get
            {
                string portable = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.json");
                if (File.Exists(portable)) return portable;
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FilePickerTeleport", "settings.json");
            }
        }

        public static bool IsValidHotkey(ModifierKeys mods, Key key)
        {
            const ModifierKeys all = ModifierKeys.Alt | ModifierKeys.Control | ModifierKeys.Shift | ModifierKeys.Windows;
            if (!Enum.IsDefined(typeof(Key), key) || KeyInterop.VirtualKeyFromKey(key) == 0) return false;
            if (key == Key.Escape || key == Key.LeftCtrl || key == Key.RightCtrl || key == Key.LeftAlt || key == Key.RightAlt
                || key == Key.LeftShift || key == Key.RightShift || key == Key.LWin || key == Key.RWin) return false;
            return (mods & ~all) == 0 && (mods & ~ModifierKeys.Shift) != 0;
        }

        public static Settings Load(out bool firstRun)
        {
            return Load(FilePath, out firstRun);
        }

        internal static Settings Load(string path, out bool firstRun)
        {
            firstRun = !File.Exists(path);
            Settings s = null;
            if (!firstRun)
            {
                try { s = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(path)); }
                catch (Exception) { } // A damaged or unreadable file must not stop the app: use defaults.
            }
            if (s == null) s = new Settings();
            if (!IsValidHotkey(s.Modifiers, s.Key))
            {
                s.Modifiers = ModifierKeys.Control | ModifierKeys.Alt;
                s.Key = Key.F;
            }
            if (s.Folders == null) s.Folders = DefaultFolders();
            else s.Folders.RemoveAll(string.IsNullOrWhiteSpace);
            if (s.Pinned == null) s.Pinned = new List<string>();
            else s.Pinned.RemoveAll(string.IsNullOrWhiteSpace);
            return s;
        }

        // Returns an error to show, or null.
        public string Save()
        {
            return Save(FilePath);
        }

        internal string Save(string path)
        {
            string temp = path + ".new";
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(temp, new JavaScriptSerializer().Serialize(this));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                return null;
            }
            catch (IOException ex) { TryDelete(temp); return ex.Message; }
            catch (UnauthorizedAccessException ex) { TryDelete(temp); return ex.Message; }
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        internal static List<string> DefaultFolders()
        {
            var result = new List<string>();
            foreach (string id in new[] {
                "374DE290-123F-4565-9164-39C4925E467B",   // Downloads
                "B4BFCC3A-DB2C-424C-B029-7FE99A87C641",   // Desktop
                "FDD39AD0-238F-46AF-ADB4-6C85480369C7",   // Documents
                "33E28130-4E1E-4676-835A-98395C3BC3BB",   // Pictures
                "18989B1D-99B5-455B-841C-AB7C74E4DDFC" }) // Videos
            {
                IntPtr p = IntPtr.Zero;
                if (SHGetKnownFolderPath(new Guid(id), 0, IntPtr.Zero, out p) == 0 && p != IntPtr.Zero)
                    result.Add(Marshal.PtrToStringUni(p));
                if (p != IntPtr.Zero) Marshal.FreeCoTaskMem(p);
            }
            return result;
        }

        [DllImport("shell32.dll")]
        private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);
    }
}
