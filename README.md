# Metro 10 Explorer

**v1.0 Beta**  Under Construction - Unstable and Not Complete
 
 
Windows 8.1's shell ported to Windows 10 22H2, including the desktop, taskbar, and start screen.

<img width="716" height="306" alt="image" src="https://github.com/user-attachments/assets/dce6cd04-aa45-4c54-9f9b-efdd3ae4c5c9" />

## Working
 
- 8.1 Start screen with its background patterns and open/close animations
- Pinning, moving, resizing and grouping tiles
- Desktop tile
- Apps view
- Desktop apps open from Start and the taskbar
- 8.1 taskbar and Start button
 
## Broken
 
These are planned for future builds.
 
- Most UWP apps don't open. A few apps that make their own window, such as Photos, do open.
- No charms bar or hot corners
- The network icon opens a basic menu instead of the 8.1 side panel
- No live tiles
- Typing on the Start screen doesn't search yet
- The notification icon settings page is disabled
- File explorer unchanged
- Logon UI is 10's
- Only English Locale has been tested

Note: This is only for the shell experience such as desktop, file explorer, charms bar, start screen etc, not the theme, icons, sounds, etc, those will be seperate projects.
## How It Works
 
The patcher reads `install.wim\esd` from the Windows 8.1 image and takes out only the shell files it needs, such as `explorer.exe`, `twinui.dll` and `Windows.UI.Immersive.dll`. Each patched file is checked against a known hash first, and nothing is patched if it doesn't match. The files are copied to `C:\explorer81` under private names and patched there. A few small helper DLLs fill in for functions that changed or were removed between 8.1 and 10. Windows 10's files are only read, to check that they are compatible. The patcher sets `C:\explorer81\explorer.exe` as the shell for your user account and restarts Explorer.
 
## Requirements
 
- Windows 10 22H2 x64 (build 19045). Build 19041 is untested.
- A Windows 8.1 x64 ISO or `install.wim\esd`, build 9600 with Update 3 (files at version 6.3.9600.17415). Original 8.1 images without the update have older files and won't work.
 
No Windows files are included in this. You need your own copy of Windows 8.1.
 
## Install Steps
 
1. Create a restore point, or back up anything important.
2. Run `Metro10ExplorerPatcher.exe`.
3. Click **Browse** and pick your Windows 8.1 ISO or `install.wim\esd`. 
4. Save your work and close any open folders.
5. Click **Patch**. The output box shows each step.
  
## Restore and Remove
 
- **Restore** brings back the Windows 10 shell and keeps the patched files.
- **Remove** brings back the Windows 10 shell and deletes the patched files.
 
## If You Get a Black Screen
 
1. Press `Ctrl` + `Shift` + `Esc` to open Task Manager. If nothing happens, press `Ctrl` + `Alt` + `Del` and pick it there.
2. Click **File** > **Run new task**, type `cmd` and press Enter.
3. Run this, then sign out and back in:
 
```
reg delete "HKCU\Software\Microsoft\Windows NT\CurrentVersion\Winlogon" /v Shell /f
```
 
 
## Credits & Compatibility
This is a early release, don't expect full functionality or stability, use this at your own risk.
Developed with the assistance of Claude AI, Not guaranteed to work on all configurations, Thanks!

[www.powerblastx.com/software](https://www.powerblastx.com/software)

<img width="320" height="136" alt="image" src="https://github.com/user-attachments/assets/a0798371-4c16-492c-b47d-6a5a4b43c2a3" />

