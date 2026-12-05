# Mouse Battery for the Attack Shark X11

A small Windows tray app that shows the battery level of the **Attack Shark X11** wireless mouse. It sits next to your Wi-Fi and volume icons.

I made it for my Attack Shark X11 because I wanted to see the battery at a glance without opening the Attack Shark software. It reads the battery straight from the mouse's 2.4 GHz USB receiver, so the Attack Shark software doesn't have to be running.

![Tray icons at different levels](assets/tray-icons.png)

## Features

- **A battery icon in the tray** that fills from the bottom up as the mouse charges
  - **White**: battery is fine
  - **Amber**: 40% or less
  - **Red**: 20% or less
  - **Green with a lightning bolt**: charging
  - **Faded**: mouse is asleep or not connected
- **Click the icon** to open a small panel with the exact percentage and charging status. The **✕** closes the panel, and **Exit app** closes the app.
- **Hover** over the icon for a quick tooltip, such as `Mouse battery: 60% (charging)`.
- **Low battery alert** when the mouse drops to 20%.
- **Right-click** for **Start with Windows** and **Exit**.
- Matches the Windows light or dark theme.

![Click panel](assets/popup.png)

## Install

1. Go to the [Releases](../../releases) page and download `MouseBatterySetup-x.y.z.exe`.
2. Run it. No admin rights are needed, because it installs for your user only.
3. If you want it to open every time you turn on your PC, tick **Start Mouse Battery when I sign in to Windows**.

**Can't see the icon?** Windows 11 hides new tray icons at first. Click the **^** arrow next to the Wi-Fi icon and drag the battery onto the taskbar. Or go to **Settings → Personalization → Taskbar → Other system tray icons** and turn on **MouseBattery**.

**Uninstall:** go to **Settings → Apps → Installed apps → Mouse Battery → Uninstall**.

## Supported mice

| Mouse | Status |
|---|---|
| **Attack Shark X11** (2.4 GHz receiver) | ✅ Made and tested for this mouse |
| Other mice with the same receiver | Will probably work (see below) |

The app looks for the X11's 2.4 GHz receiver, which has USB ID **`1D57:FA60`**. Device Manager shows it as *2.4G Wireless Device*. Other mice that use the same receiver will probably work too, but I've only tested the X11.

Bluetooth and wired modes aren't supported, because the battery reading comes from the 2.4 GHz receiver.

*This is a fan-made project. It isn't affiliated with or endorsed by Attack Shark.*

## How it works

About every 2 seconds, the receiver sends a 5-byte HID input report (report ID `0x03`, usage page `0x000A`):

| Bytes | Meaning |
|---|---|
| `03 55 40 <status> <percent>` | Battery report. `percent` is 0–100. `status` bit 1 (`0x02`) means charging. |
| `03 55 FE FF ..` | Mouse is asleep or out of range |
| Other `03 55 ..` | Other receiver messages (ignored) |

The app logs each different message it receives once, to `%LOCALAPPDATA%\MouseBattery\receiver.log`. If a reading looks wrong, or you want to add support for another mouse, check that file first.

## Build from source

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download) and [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`winget install JRSoftware.InnoSetup`).

```powershell
.\build.ps1
```

This builds a standalone `dist\app\MouseBattery.exe`, which runs without .NET installed, and the installer `dist\MouseBatterySetup-<version>.exe`.

To just run it while working on the code:

```powershell
dotnet run
```

| File | What it does |
|---|---|
| `Program.cs` | Tray icon, reading the receiver, right-click menu, startup setting |
| `Popup.cs` | The panel that opens when you click the icon |
| `BatteryArt.cs` | Draws the battery for the tray icon and the panel |
| `Hid.cs` | Talks to the USB receiver (Windows HID) |
| `installer/MouseBattery.iss` | Installer script (Inno Setup) |

## License

[MIT](LICENSE)
