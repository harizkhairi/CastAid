# CastAid

A Windows 11 tray app for casting to a TV and recovering Wi-Fi without using airplane mode. Protect Bluetooth input while Windows looks for a wireless display.

<p align="center"><img src="preview.png" width="415" alt="CastAid with Wi-Fi, Bluetooth and timed Bluetooth guard controls"></p>

**[Download CastAid for Windows x64](https://github.com/harizkhairi/CastAid/releases)** · [Build from source](#build-from-source)

## Cast to a display

1. Save the unsigned portable `CastAid.exe` from Releases and launch it on 64-bit Windows 11.
2. For a Bluetooth keyboard or mouse, choose 5, 15 or 30 minutes and select **Start guard**. You can also enable **Start guard when I use Open Cast**.
3. Choose **Open Cast** and select a TV in the Windows picker. Pressing Win + K directly bypasses automatic guard startup.

The guard stays active in the tray. It asks Windows to turn Bluetooth back on if the radio switches off. It cannot repair missing hardware, restore pairing, override a policy, or guarantee that input devices will reconnect. Keep airplane mode off. Stop the guard before intentionally turning off Bluetooth.

## Recover Wi-Fi

Open **Connection details** to check the adapter, service, and Miracast driver report. If more than one physical Wi-Fi adapter is detected, select the one you want to use. The app checks the selected device again before repair.

Depending on what Windows reports, CastAid can turn on Wi-Fi, enable a disabled device, start WLAN AutoConfig or restart the selected Wi-Fi adapter. The confirmation explains the action. Windows may request admin approval. **Restart Wi-Fi briefly disconnects the network and any active cast.** Save online work before continuing.

CastAid checks the Windows network class, physical interface type and device identity. Supported candidates include PCI, USB and SD/SDIO Wi-Fi devices across vendors. It does not target Ethernet, Bluetooth PAN, virtual devices or a parent bus. If the driver does not expose enough information, use Windows settings. No reset runs automatically.

## Controls

| Shortcut | Action |
| --- | --- |
| Ctrl + Alt + W | Open CastAid globally, if available |
| Ctrl + K | Open Windows Cast from the app |
| Ctrl + G | Start or stop the Bluetooth guard |
| F5 | Refresh status |
| Esc | Go back or hide the app |

Right-click the tray icon to quit. Launch `CastAid.exe --tray` to start hidden. The app saves duration and the optional automatic guard preference in `%LOCALAPPDATA%\CastAid\preferences.txt`.

## Compatibility

Designed for Windows 11 x64 with .NET Framework 4.8. Casting requires working wireless display support on both devices. The Miracast diagnostic reads the local Windows driver report. Unrecognized languages, missing fields or multiple reports show **Not verified**. Bluetooth guard needs one accessible Bluetooth radio. Hardware support varies by driver.

The first prerelease was checked against a physical MediaTek Wi-Fi card and simulated adapter data for other vendors. Tests cover target selection and command construction without executing disruptive repairs.

## Build from source

Run `.\build.ps1` in PowerShell from the extracted repository. This creates `CastAid.exe` using the .NET Framework compiler and Windows Runtime metadata. Run `.\test.ps1` for read-only tests, or `.\test.ps1 -Inspect` to include local adapter detection and the Miracast report.
