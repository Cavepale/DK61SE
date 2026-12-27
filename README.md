# DK61SE

**English** | [简体中文](README.zh.md) | [Italiano](README.it.md)

A Windows app that replaces the original software for the DIERYA DK61SE keyboard. It handles keys, Snap Key, macros, lighting and profiles, in English, Chinese and Italian.

**[Download the latest version](https://github.com/Cavepale/DK61SE/releases/latest)**

![Keys section](immagini/en-tasti.png)

## What it does

- **Keys**: click a key and choose what it should do. It can become another key, a combo such as Ctrl + C, a media command, a macro, or do nothing at all. You can also drag keys from the catalog onto the keyboard.
- **Snap Key**: hold A and tap D, and the app releases A for you. You choose the pairs, and which key wins when both are held.
- **Macros**: record them by typing, then edit each step. They can repeat up to 999 times, and pressing the same key again stops them.
- **Lighting**: the keyboard's 19 effects, with brightness and speed. The keyboard picks the colors, as with the original software.
- **Profiles**: as many as you like, each with its own keys, pairs and lighting. Macros are shared between them.

There is also an update button in Settings, a light and a dark theme, start with Windows, undo and redo, and export of your profiles to a file.

| Snap Key | Macros |
| --- | --- |
| ![Snap Key](immagini/en-snap-key.png) | ![Macros](immagini/en-macro.png) |

![Lighting](immagini/en-luci.png)

## Install

You need 64-bit Windows 10 or 11.

1. Close or uninstall the old keyboard software, because the two interfere with each other.
2. Download `DK61SE-setup` from the [releases page](https://github.com/Cavepale/DK61SE/releases/latest) and open it. It doesn't ask for administrator rights.
3. Connect the keyboard with the USB cable. When "Found..." appears, press "Yes, it's mine".

The app starts in English. You can pick another language at the top right of the setup, or later in Settings.

Windows may warn that the publisher is unknown: the setup has no digital signature, which costs money. If you prefer, you can build it yourself from source.

If WebView2 is missing (the Microsoft component that shows the window, usually already there), the setup gives you the download link.

## Shortcuts

| Keys | What they do |
| --- | --- |
| Ctrl + Alt + 1, 2, 3, 4 | Switch to one of the first four profiles |
| Ctrl + Alt + P | Switch to the next profile |
| Ctrl + Alt + S | Turn Snap Key on or off |
| Ctrl + Alt + 0 | Pause or resume everything |

All of them can be changed in Settings. Each macro can have its own shortcut too.

## Good to know

- Remapped keys, Snap Key and macros are run by the PC, not by the keyboard. They only work while the app is open (minimized near the clock is fine) and apply to every connected keyboard.
- The Fn key can't be remapped: Windows doesn't see it.
- Programs running as administrator don't get your changes unless DK61SE also runs as administrator.

### Online games

The app stays active in every game. Some of them forbid macros or Snap Key: Counter-Strike 2, for example, kicks you from the match. Others might ban you. **Using them is your choice, at your own risk**, so check the game's rules first.

The app reads and sends keys with ordinary Windows functions and does nothing to hide from anti-cheat software.

## What it sends to the keyboard

Only three messages, worked out by studying the original software. Anything else is blocked before it reaches USB, and nothing is sent until you confirm that the keyboard is yours.

| Message (8 bytes) | Meaning |
| --- | --- |
| `07 FF FF effect brightness speed 00 00` | Change the lighting |
| `07 F1 00 00 00 00 00 00` | Ask for the firmware version |
| `07 F0 AA 00 00 00 00 00` | Restore factory lighting |

The firmware is never changed and no drivers are installed. The keys you press aren't saved (except the ones you record in a macro) and the app doesn't send data to anyone. The app only goes online when you press **Check for updates** in Settings: it asks GitHub for the latest release of this repository and, if you want it, downloads the setup. The file is opened only if its SHA-256 matches the one published by GitHub. Microsoft's WebView2 may contact Microsoft for its own updates.

The app looks for a USB device with vendor ID `1A2C`, interface 1, collection 7.

## Build from source

You need the .NET 10 SDK. Then, from PowerShell in the project folder:

```powershell
powershell -ExecutionPolicy Bypass -File .\crea-pacchetto.ps1
```

The setup ends up in the `pacchetto` folder. To run the automated tests:

```powershell
dotnet run --project src/Prove -c Release
```

To try the app without the keyboard, run `DK61SE.exe --simula`: keys, macros and Snap Key work with the keyboard you have, but your changes aren't saved.

| Folder | Contents |
| --- | --- |
| `src/DK61SE` | The app. `Engine.cs` decides what happens to each key, `Protocol.cs` holds the three messages, `ui/index.html` is the window. Translations are in `Lang.cs` and at the top of `ui/index.html` |
| `src/Setup` | Install and uninstall |
| `src/Prove` | Automated tests, including 25,000 random sequences that check no key ever gets stuck |
| `testi` | Guides included with the app |

Code comments are in Italian.

## Remove it

Windows Settings, Apps, DK61SE, Uninstall. It asks whether to keep your profiles and macros.

## License

MIT with Commons Clause, see [LICENSE](LICENSE). You can use, change and share the app for free, at work too. You can't sell it, or sell a product whose value comes mostly from it, even if you changed it. If you share it, keep the license text.

The WebView2 files belong to Microsoft and have [their own license](testi/WebView2-LICENSE.txt).

## Author

Made by [Cavepale](https://github.com/Cavepale).

Independent project, not affiliated with DIERYA or the keyboard's manufacturer.
