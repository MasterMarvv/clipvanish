<img src="assets/clipvanish.png" width="96" alt="">

# ClipVanish

Screenshots that delete themselves from the clipboard. For Windows 10 and 11.

[Deutsche Anleitung](README.de.md)

Press a shortcut, select a region, paste it wherever you need it. After 90 seconds at most, ClipVanish removes the screenshot from the clipboard, so it cannot be pasted into the wrong chat an hour later.

## Features

- **Region or window:** drag for a region, click for a window. The screen is frozen while you select.
- **Active window, one monitor or all monitors** with their own shortcuts.
- **Delayed capture:** gives you 3, 5 or 10 seconds to open a menu first.
- **Automatic deletion** after 5 to 90 seconds. A ring in the notification area shows the time left.
- **Immediate deletion** by shortcut, from the tray menu, when the PC is locked and when ClipVanish exits.
- **Your own content is safe:** if you have copied something else in the meantime, it is kept.
- **No trace in the clipboard history** (Win + V) and no sync to other devices.
- **Also as a file, if you like:** a setting saves every screenshot as PNG in a folder of your choice. It is off by default. ClipVanish can delete these files again after a number of days that you set.
- **Updates only if you agree:** ClipVanish asks GitHub once a day for a new version. You can install it with a click, ignore it or turn the check off.
- **No other network use:** Screenshots are never sent over the internet. If the folder for files is in OneDrive, the settings point it out.

## Installation

Download the file from the [releases page](../../releases) and start it. There is no installer, and administrator rights are not needed.

| File | For |
| --- | --- |
| `ClipVanish-<version>-x64.exe` | Almost every PC. Runs without further downloads. |
| `ClipVanish-<version>-x64-small.exe` | The same, but much smaller and with lower memory use. Needs the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0). |
| `ClipVanish-<version>-arm64.exe` | Windows on ARM. |

The files are not signed, so Windows SmartScreen warns on the first start: *More info* → *Run anyway*. You can compare the file with `SHA256SUMS.txt`.

To remove ClipVanish, turn off *Start with Windows*, exit it and delete the file and the folder `%APPDATA%\ClipVanish`.

## Updates

ClipVanish looks for a new version on GitHub when it starts and then once a day. If there is one, a notice offers three choices:

- **Update** downloads the file, compares its checksum with the one that GitHub states, replaces the program and restarts it. A screenshot on the clipboard is deleted in the process.
- **Ignore this version** turns off the notice for this version. You are told about the next one again.
- **Later** reminds you the next day or at the next start. The menu of the tray icon and the settings offer the update in the meantime.

The program file keeps its name and place, so that shortcuts and *Start with Windows* still work. A name such as `ClipVanish-0.5.0-x64.exe` therefore says nothing about the version after an update; the settings show it. If ClipVanish may not write to its folder, it opens the download page instead.

The check sends no information about you or your PC. As with any website, GitHub sees your IP address. To turn it off, use *Check for updates automatically* in the settings. Versions up to 0.4.0 cannot update themselves.

## Shortcuts

| Action | Default |
| --- | --- |
| Select region or window | Ctrl + Print Screen |
| Active window | Ctrl + Alt + Print Screen |
| Screen with the mouse pointer | Ctrl + Shift + Print Screen |
| All screens | – |
| Region or window, delayed | – (also in the menu of the tray icon) |
| Delete screenshot immediately | – |

All of them can be changed or removed in the settings (click the icon in the notification area). ClipVanish tells you if a shortcut is already in use or would block typing.

**Shortcut already taken?** The settings offer up to three free ones that you can assign with a click. To find out who is using it, click *Which program is it?*. Windows does not reveal who uses a shortcut, so ClipVanish triggers it once and reports which program reacts by showing a window, copying something or starting. Icons on the desktop and in the start menu that have a shortcut key are found right away.

To use **Print Screen** alone on Windows 11, first turn off *Windows Settings → Accessibility → Keyboard → Use the Print screen key to open screen capture*.

## Delayed capture

Some menus close as soon as you press a key. Start the delayed capture, open the menu and wait. The screen freezes when the time is up, and you select the region as usual. Pressing the shortcut again or clicking the countdown cancels.

## Saved files

If *Delete files* is set, ClipVanish checks the folder at startup, once an hour and when you change the setting. It permanently deletes a file only if all of this is true:

- ClipVanish saved it. Every file carries an invisible note about that, so files by other programs are safe even if they have a similar name.
- It still has its original name. Rename a screenshot to keep it.
- It is in the chosen folder itself, not in a subfolder.
- It has not been changed for the set number of days.

If the setting would delete files right away, ClipVanish asks first.

## What ClipVanish cannot do

- **Delete what has already been pasted.** A screenshot in a chat or document stays there.
- **Control other clipboard managers.** ClipVanish marks its screenshots as "do not record". Windows and many programs respect that, but a clipboard manager can ignore it. The same goes for remote desktop sessions that share the clipboard.
- **Delete while it is not running.** If the process is killed, the screenshot stays until ClipVanish starts again; it then finishes the job.
- **Name every program that uses a shortcut.** A program that reacts invisibly cannot be identified. ClipVanish then lists running programs that often use shortcuts.
- **Capture protected content.** Some video players and password managers appear black. That is decided by those programs.

## Keyboard access

Shortcuts are registered with Windows in the usual way, so ClipVanish does not see anything else you type. Only while you record a new shortcut in the settings does it read the keyboard directly (`src/ClipVanish/Platform/KeyRecorder.cs`). Nothing of that is stored, and it ends as soon as the shortcut is set or the window loses the focus.

## Building

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). It also builds on Linux and macOS.

```
dotnet test tests/ClipVanish.Tests
dotnet run --project src/ClipVanish
```

| Folder | Content |
| --- | --- |
| `src/ClipVanish.Core` | Logic without Windows: shortcuts, settings, countdown, image format, texts |
| `src/ClipVanish` | Windows program: capture, clipboard, tray icon, settings |
| `tests/ClipVanish.Tests` | Unit tests |
| `tests/ClipVanish.E2E` | Presses real keys and checks the real clipboard. Run it by hand on Windows, see `Program.cs`. |

To add a language, add a block to `src/ClipVanish.Core/Texts.cs`. The compiler reports every missing text.

### Release

Set the version in `Directory.Build.props`, describe the changes in `CHANGELOG.md` and push a tag such as `v0.1.0`. GitHub Actions then builds the files and creates a draft release for you to check and publish. As soon as it is published as the latest release, ClipVanish offers it to its users. Drafts and prereleases are not offered. Do not rename the files, because the update looks for these names.

## License

[MIT](LICENSE)
