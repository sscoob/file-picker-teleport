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

        public static Settings Load(out bool firstRun)
        {
            firstRun = !File.Exists(FilePath);
            Settings s = null;
            if (!firstRun)
            {
                try { s = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(FilePath)); }
                catch (Exception) { } // A damaged or unreadable file must not stop the app: use defaults.
            }
            if (s == null) s = new Settings();
            const ModifierKeys all = ModifierKeys.Alt | ModifierKeys.Control | ModifierKeys.Shift | ModifierKeys.Windows;
            if (!Enum.IsDefined(typeof(Key), s.Key) || KeyInterop.VirtualKeyFromKey(s.Key) == 0
                || (s.Modifiers & ~all) != 0 || (s.Modifiers & ~ModifierKeys.Shift) == 0)
            {
                s.Modifiers = ModifierKeys.Control | ModifierKeys.Alt;
                s.Key = Key.F;
            }
            if (s.Folders == null) s.Folders = DefaultFolders();
            return s;
        }

        // Returns an error to show, or null.
        public string Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                string temp = FilePath + ".new";
                File.WriteAllText(temp, new JavaScriptSerializer().Serialize(this));
                if (File.Exists(FilePath)) File.Replace(temp, FilePath, null);
                else File.Move(temp, FilePath);
                return null;
            }
            catch (IOException ex) { return ex.Message; }
            catch (UnauthorizedAccessException ex) { return ex.Message; }
        }

        private static List<string> DefaultFolders()
        {
            var result = new List<string>();
            foreach (string id in new[] {
                "374DE290-123F-4565-9164-39C4925E467B",   // Downloads
                "B4BFCC3A-DB2C-424C-B029-7FE99A87C641",   // Desktop
                "FDD39AD0-238F-46AF-ADB4-6C85480369C7",   // Documents
                "33E28130-4E1E-4676-835A-98395C3BC3BB",   // Pictures
                "18989B1D-99B5-455B-841C-AB7C74E4DDFC" }) // Videos
            {
                IntPtr p;
                if (SHGetKnownFolderPath(new Guid(id), 0, IntPtr.Zero, out p) == 0) result.Add(Marshal.PtrToStringUni(p));
                Marshal.FreeCoTaskMem(p);
            }
            return result;
        }

        [DllImport("shell32.dll")]
        private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);
    }
}
