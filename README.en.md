# Pulse 1.2.1 · Quick guide

Run **Pulse-Setup-1.2.1-x64.exe** on Windows 10 or 11 x64. Choose a writable folder and select your Start menu and desktop shortcuts. The user-level installer includes .NET and PresentMon. Choose **English** or **Português (Brasil)** and a light or dark theme in the top bar. Data stays in **%LOCALAPPDATA%\Pulso.Windows**.

Open **Settings → Apps → Installed apps** (or **Apps & features** on Windows 10) to uninstall Pulse. The uninstaller preserves preferences and the history. Use **History & restore** before uninstalling if you want to undo Windows tweaks. To move an existing installation, uninstall it and then run Setup again.

Closing the window keeps Pulse in the notification area. Double-click its tray icon to return, or use **Exit Pulse** to end temporary profiles and exit. Exit before installing an update or uninstalling.

Study, Work, Battery Saver and Rendering profiles can time out or be ended manually. Game Mode has per-game settings, including optional requests to close selected apps and temporary pauses for selected nonessential services. The dashboard estimates FPS for the last game after recording a baseline and a profiled session. Compare the same scene and graphics settings for at least a minute per session.

- **Overview** shows hardware, recorded changes, CPU, RAM, GPU, disk and local gateway ping. Use the chart with the mouse or the arrow keys.
- **PC Boost** reads current settings, then applies selected recommendations. You can restore the recorded settings.
- **Game Mode** can detect registered games and apply temporary priority, power, notification and background app settings. Capture may require administrator rights or membership in Performance Log Users.
- **Tweaks** lists 41 settings by category. Use **View impact and restore steps** for each setting. **Check Windows settings** reads actual values without changing them.
- **Debloat** removes selected optional apps for the signed-in user. Uninstalling may delete local projects or settings. A Store reinstall may not recover that data.
- **Memory & cleanup** quarantines eligible temporary files and can trim selected processes. Emptying quarantine is permanent.
- **Network & DNS** compares 10 IPv4 resolvers and records the old configuration when applying one. Resolver timing is separate from game latency.
- **Windows timer** benchmarks short waits and can temporarily request the best supported resolution for Pulse. Modern Windows does not apply that request to other processes.
- **Hardware & BIOS** reads hardware, TPM and Secure Boot values and opens Windows Recovery. Firmware changes are made through the PC's own controls.
- **History & restore** restores supported settings recorded by Pulse or moves quarantined files back when the original paths are free.

## Settings that can have a lasting impact

Turning off automatic Windows updates can delay security fixes. Turning off automatic Store updates can leave apps outdated. Turning off error reporting can reduce information available to support. Disabling Fax affects the legacy fax feature. Turning off hibernation can also remove Fast Startup and hybrid sleep. Removing Wireless Display affects incoming Miracast projection, while casting out with Windows + K is separate. Disabling NTFS access timestamps requires a restart, and timestamps skipped during the change cannot be recreated.

The Windows 11 upgrade entry sets a legacy option that current installers may ignore. Secure Boot and TPM hardware stay unchanged. Pulse can restore the registry option, but rolling back a Windows installation depends on recovery options or a backup. [Windows 11 compatibility guidance](https://support.microsoft.com/en-us/windows/experience/compatibility/windows-11-on-devices-that-don-t-meet-minimum-system-requirements)

For a comparison of the visible reference items, build instructions and additional Microsoft documentation, see **LEIA-ME.md**. The detailed warnings and recovery steps are available in both interface languages.

