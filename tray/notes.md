Shows in the Windows taskbar, or on a floating island, which of your AI coding tools is at work.

**From 0.4.0 on it updates itself** within about six hours. To update at once, right-click the icon and choose **Check for updates now** (0.5.1 or later). To install it, run this in PowerShell. Needs 64-bit Windows and nothing else:

```powershell
irm https://raw.githubusercontent.com/cfdfireman/Claude-Live-Status/main/tray/install.ps1 | iex
```

New in 0.7.0:

- **All your computers in one place:** connects to [Emberjar](https://github.com/cfdfireman/emberjar), a companion you run on a server of your own, such as a Proxmox LXC container. Nothing is sent until you connect it in the settings.
- **Finds the hub on your network** when you press "Find it on my network", and finds it again by itself if its address changes (needs Emberjar 0.1.1 or later).
- **Light, dark or the same as Windows**, for the window, the menu, the settings and the island.
- **The settings scroll** on small or much enlarged screens.

The app is not code-signed, so Windows may warn when `LiveStatusTray.exe` is downloaded and opened by hand.
