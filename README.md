# AirPods Connector

A small Windows tray app that connects your AirPods when you open the case, shows their battery, and pauses your music when you take one out.

![The app showing left, right and case battery levels, a Disconnect button and settings](docs/screenshot.png)

> **Early version.** Connecting and battery levels have been tested with AirPods Pro 2 (USB-C). Other models should work but have not been tested yet. Please [report](../../issues) what works and what does not.

## What it does

- **Connects when you open the case** or put an AirPod in. It leaves them alone while your phone is using them.
- **Shows battery** for each AirPod and the case, in steps of 10%.
- **Switches PC sound** to your AirPods when they connect.
- **Keeps music sounding good.** Bluetooth drops to call quality when the AirPods mic is in use, so the app uses your PC's mic if it has one. You can turn this off.
- **Pauses when you take one out** and resumes when you put it back. This usually takes about a second, sometimes two or three, because Windows hears from the AirPods less often than an iPhone does.
- **Pairs new AirPods** from the app.

Each of these, apart from battery and pairing, has its own switch.

## Install

You need Windows 10 (version 2004) or later, 64-bit, and Bluetooth.

1. Download `AirPodsConnector.exe` from the [latest release](../../releases/latest).
2. Run it. The app is not code-signed, so Windows may show a blue "Windows protected your PC" box. Choose **More info**, then **Run anyway**.
3. If your AirPods aren't paired with the PC yet, follow the steps in the app.

The app lives in the tray, next to the clock. Click its icon to open it. To remove it, turn off **Start with Windows**, exit from the tray menu, and delete the file.

## Supported models

AirPods 1 to 5, AirPods Pro 1 to 3, and AirPods Max. AirPods Max don't report whether they are being worn, so pausing doesn't work with them.

## What it can't do

- **Change noise cancellation or transparency.** That needs a custom Windows driver. Use the controls on the AirPods.
- **Pause every single time.** AirPods don't always tell Windows that one was taken out, even when the same pair works perfectly with an iPhone. In testing with AirPods Pro 2, the left one was reported reliably and the right one only sometimes. The app can't react to a message it never gets.
- **Take AirPods off your phone automatically.** Click **Connect** when you want them on the PC.
- **Always tell two identical pairs apart.** If someone right next to you has the same model, the battery shown could be theirs.

## Troubleshooting

- **The case battery is missing or old:** AirPods only send the case level while at least one of them is in the case. The app shows the last level it saw and how old it is.
- **It won't connect:** open the lid next to the PC and click **Connect**. If that fails, remove the AirPods in Windows Bluetooth settings and pair them again.
- **People can't hear you on calls:** the app is using your PC's mic. Turn off **Use the PC's mic for better sound** and reconnect.
- **Something else:** right-click the tray icon, choose **Open log file**, and include it in an [issue](../../issues). The log has no device names or addresses.

## Privacy

The app makes no internet connections. Settings and the log stay in `%LOCALAPPDATA%\AirPodsConnector`.

## Build it yourself

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download), then:

```powershell
dotnet test tests/AirPodsConnector.Tests
dotnet run --project src/AirPodsConnector
```

Add `-- --demo` to the second command to see the window with sample data. Pushing a tag such as `v0.9.3` builds and publishes a release.

## How it works

AirPods broadcast a short Bluetooth message with their battery, lid and ear status. The app listens for it and matches it to your paired model. It connects by asking the Windows Bluetooth audio driver directly, the same thing the Connect button in Windows settings does.

The message format was worked out by others. Thanks to [OpenPods](https://github.com/adolfintel/OpenPods) and [CAPod](https://github.com/d4rken-org/capod) for documenting it, and to [ToothTray](https://github.com/m2jean/ToothTray) for the connection method. No code was copied from them.

## Licence

[MIT](LICENSE). This project is not made or endorsed by Apple. AirPods is a trademark of Apple Inc.
