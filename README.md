# easyDesktop

A lightweight Windows desktop switcher built with .NET 10 WPF.

## What it does

- Press your bound key (default: `Y`) to instantly cycle between virtual desktops
- **Gaming mode**: desktop names are replaced with a single space so the Task View switcher popup shows nothing — no distracting app names while gaming
- **Study mode**: switching is locked to Desktop 1; watched blocked apps get a warning and can be auto-closed so you stay focused
- Hotkey is fully configurable — any modifier + any key, or a multi-key sequence
- Settings saved to `%LOCALAPPDATA%\easyDesktop\settings.json`
- Non-activating toast notifications (never steals focus from a game or full-screen app)
- Windows Search discoverable as `easyDesktop` via a Start Menu shortcut

## Building from source

```powershell
dotnet publish -c Release -r win-x64 --nologo -v q
```
