Shows in the Windows taskbar, or on a floating island, which of your AI coding tools is at work.

**From 0.4.0 on it updates itself** within about six hours. To update at once, right-click the icon and choose **Check for updates now** (0.5.1 or later). To install it, run this in PowerShell. Needs 64-bit Windows and nothing else:

```powershell
irm https://raw.githubusercontent.com/cfdfireman/Claude-Live-Status/main/tray/install.ps1 | iex
```

New in 0.11.1:

- **Data on its way:** the words beneath the picture now name docs and web pages first. Until now the constant talk of a tool with its AI model hid what your Emberjar hub was doing.

New in 0.11.0:

- **Time left, always:** each tool at work now shows about how long it may still need. With a list of steps it goes by how long your steps took, from the first finished step on. Without one it is a rough guess from how long your earlier turns took, and it says so.
- **Connect my AI tools:** one button in the settings gives every AI tool found on this PC your Emberjar hub's address and a key, so that it can search your docs. The hub's Connect page can do the same; a switch in the settings forbids it. Needs Emberjar 0.1.7.
- **Tooltips:** hold the pointer over any setting or menu entry to see what it does.
- **Data on its way** now also shows when an AI tool talks to its model. How much that is, no tool tells.
