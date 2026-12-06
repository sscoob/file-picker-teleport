using System.Reflection;
using System.Runtime.Versioning;

[assembly: AssemblyTitle("File Picker Teleport")]
[assembly: AssemblyProduct("File Picker Teleport")]
[assembly: AssemblyVersion("1.0.2.0")]
// csc.exe defaults to .NET 4.0 behavior; this turns on 4.8 behavior (per-monitor DPI, modern path handling).
// Paths past 260 characters stay out of app.manifest (this OS build rejects longPathAware) and go through
// RecentFiles.ExtendedPath instead; File.Exists and File.GetAttributes on a plain long path still throw.
[assembly: TargetFramework(".NETFramework,Version=v4.8")]
