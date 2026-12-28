# File Picker Teleport

An app asks you to pick a file. Press **Ctrl + Alt + F**. Your 5 newest files appear. Press **1 to 5**. The file name box is filled. Press **Enter**.

No more clicking through folders to find the thing you just exported.

![The list of five newest files](docs/demo.png)

## Get it

1. Download `FilePickerTeleport.exe` from [Releases](https://github.com/sscoob/file-picker-teleport/releases/latest).
2. Double-click it. There is nothing to install.
3. Open any "Choose file" window and press **Ctrl + Alt + F**.

Windows 10 or 11. One small file, no extra downloads, no internet use.

Windows may say "Windows protected your PC" because the exe is not code-signed. Choose **More info**, then **Run anyway**, or build it yourself below. Each release lists the file's SHA-256 hash.

## Keys

| Key | What it does |
| :--- | :--- |
| Ctrl + Alt + F | Open or close the list |
| 1 to 5 | Pick that file |
| Up, Down, Enter | Pick with the arrows |
| Left, Right, PageUp, PageDown, Home, End, Wheel | Browse more pages (up to 80 newest files) |
| Type letters | Accent-insensitive ranked fuzzy filter across filenames and folders (`Backspace` edits, `Esc` clears) |
| All / Images / Videos / Docs / Match (`Ctrl + 1–5`) | Filter by file type or the active dialog's file-type filter |
| Shift + Enter | Teleport (or copy) the selected file's parent folder — handy in Save As dialogs |
| Ctrl + V | Save a clipboard screenshot/image as PNG and teleport or copy it |
| F5 / Ctrl + R | Rescan folders immediately |
| Ctrl + Space / Ctrl + Click | Select multiple files to fill or copy together |
| Drag a row | Drag file(s) straight out of the popup into any app or browser |
| Space | Toggle Quick Preview (image + dimensions, text/code snippet, or `.zip` file list) |
| Ctrl + P | Pin or unpin the selected file to the top |
| Ctrl + O | Open the selected file with its default app |
| Ctrl + C | Copy the selected file(s) and path (or folder path in folder pickers) |
| Ctrl + Shift + C | Copy the selected file path(s) only |
| Ctrl + E | Reveal the selected file in Explorer |
| F1 / ? | Toggle the inline keyboard shortcuts reference |
| Click | Pick with the mouse (or click Pin / Copy / Reveal on the selected row) |
| Esc | Close help/preview, clear selection or filter, reset type, or close |

## Where files come from

Downloads, Desktop, Documents, Pictures and Videos, including subfolders. Click the icon by the clock to:

- add, remove, drag-and-drop, or reset folders
- change the shortcut
- start it with Windows

It skips unfinished downloads, hidden files, shortcuts, empty files, `node_modules`, and Git projects inside those folders. It looks 5 folders deep for about 2 seconds (a disconnected network folder can take longer).

## Good to know

- **It never presses Open or Save for you.** It only fills the box, so nothing is uploaded or overwritten by accident.
- **No file window open?** Picking a file copies it. Paste it into a chat app or a folder with Ctrl + V.
- **Custom file windows** (some creative apps draw their own) cannot be filled. You get the copied path instead.
- **Apps run as administrator** cannot be filled by a normal app. You get the copied path instead.
- **Folder pickers** show your newest distinct folders and fill the folder that holds the file you picked.
- Settings live in `%APPDATA%\FilePickerTeleport\settings.json`. Put a `settings.json` next to the exe to make it portable.

To remove it: turn off **Start with Windows**, right-click the icon and choose **Quit**, then delete the exe and that settings folder.

## Build it

Nothing to install. Windows already includes the compiler.

```powershell
git clone https://github.com/sscoob/file-picker-teleport.git
cd file-picker-teleport
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
```

The exe lands in `bin`. `-Test` opens real file windows for a few seconds; leave it out to only build.

## License

[MIT](LICENSE)
