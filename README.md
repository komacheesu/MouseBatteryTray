# Mouse Battery

A tiny Windows tray app that shows your wireless mouse's battery level next to the Wi-Fi and volume icons.

![Tray icons at different levels](assets/tray-icons.png)

- **Battery icon in the tray** that fills from the bottom up
  - white: fine · amber: 40% or less · red: 20% or less · green with a bolt: charging · faded: mouse asleep / not connected
- **Click it** for a small panel with the exact percentage and charging status, a close (✕) button, and an **Exit app** button
- **Hover** for a tooltip such as `Mouse battery: 60% (charging)`
- **Low battery alert** at 20%
- **Right-click** → *Start with Windows* / *Exit*
- Follows the Windows light/dark theme

![Click panel](assets/popup.png)

## Install

1. Download `MouseBatterySetup-x.y.z.exe` from the [Releases](../../releases) page.
2. Run it. No admin rights are needed (it installs for your user only).
3. Optionally tick **Start Mouse Battery when I sign in to Windows**.

Windows 11 hides new tray icons at first. If you don't see the battery, click the **^** arrow next to the Wi-Fi icon and drag it onto the taskbar, or turn it on in **Settings → Personalization → Taskbar → Other system tray icons**.

To uninstall, go to **Settings → Apps → Installed apps → Mouse Battery → Uninstall**.

## Supported mice

This reads the battery straight from the mouse's 2.4 GHz USB receiver, so no vendor software has to be running. It currently supports receivers with USB ID **`1D57:FA60`** (shown in Device Manager as *2.4G Wireless Device*). Several budget gaming mice use this receiver, including some Attack Shark models. This project is not affiliated with any mouse maker.

### How it works

The receiver sends a 5-byte HID input report (report ID `0x03`, usage page `0x000A`) about every 2 seconds:

| Bytes | Meaning |
|---|---|
| `03 55 40 <status> <percent>` | Battery report. `status` bit 1 (`0x02`) means charging. `percent` is 0–100. |
| `03 55 FE FF ..` | Mouse asleep or out of range |
| other `03 55 ..` | Other receiver messages (ignored) |

Each distinct message the app receives is logged once to `%LOCALAPPDATA%\MouseBattery\receiver.log`, which helps when adding support for another mouse.

## Build from source

Requirements: [.NET 8 SDK](https://dotnet.microsoft.com/download) and [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`winget install JRSoftware.InnoSetup`).

```powershell
.\build.ps1
```

This publishes a self-contained `dist\app\MouseBattery.exe` (no .NET install needed to run it) and builds `dist\MouseBatterySetup-<version>.exe`.

To just run it while developing:

```powershell
dotnet run
```

| File | What it does |
|---|---|
| `Program.cs` | Tray icon, HID reader loop, menu, startup setting |
| `Popup.cs` | The click-to-open panel |
| `BatteryArt.cs` | Draws the battery (tray icon and panel) |
| `Hid.cs` | Minimal Windows HID access (SetupAPI + hid.dll) |
| `installer/MouseBattery.iss` | Inno Setup installer script |

## License

[MIT](LICENSE)
