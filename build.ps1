# Builds bin\FilePickerTeleport.exe with the C# compiler that ships inside Windows. Nothing to install.
# -Test also builds and runs the tests (they open real file dialogs for a few seconds; -NoUi skips those).
param([switch]$Test, [switch]$NoUi)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$fw = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
if (-not (Test-Path $fw)) { $fw = $fw.Replace('Framework64', 'Framework') } # 32-bit Windows
New-Item -ItemType Directory -Force bin | Out-Null

function Invoke-Csc {
    & "$fw\csc.exe" /nologo /warn:4 /warnaserror /optimize /platform:anycpu "/lib:$fw\WPF" @args
    if ($LASTEXITCODE) { throw "Compile failed" }
}

if ($Test) {
    Invoke-Csc /target:exe /out:bin\tests.exe /win32manifest:src\app.manifest `
        /r:System.Windows.Forms.dll /r:WindowsBase.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll `
        src\AssemblyInfo.cs src\RecentFiles.cs src\FileDialogFiller.cs src\Settings.cs tests\*.cs
    if ($NoUi) { & .\bin\tests.exe --no-ui } else { & .\bin\tests.exe }
    if ($LASTEXITCODE) { throw "Tests failed" }
}

Invoke-Csc /target:winexe /out:bin\FilePickerTeleport.exe /win32manifest:src\app.manifest /win32icon:src\app.ico `
    /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll src\*.cs
Write-Host "Built bin\FilePickerTeleport.exe"
