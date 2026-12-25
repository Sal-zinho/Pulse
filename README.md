**English** · [Português (Brasil)](README.pt-BR.md)

# Pulse

![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-blue) ![Beta](https://img.shields.io/badge/status-beta-orange) ![License](https://img.shields.io/badge/license-MIT-green) ![Tweaks](https://img.shields.io/badge/reversible%20tweaks-41-purple)

> **Pulse is in beta.** Suggestions and bug reports are welcome in [GitHub Issues](https://github.com/Sal-zinho/Pulse/issues). If Pulse helped you, a star helps other Windows users find it. [Share on X](https://twitter.com/intent/tweet?text=Pulse%3A%20free%20open-source%20Windows%20utility%20with%20reversible%20tweaks%20and%20real%20FPS%20measurement&url=https%3A%2F%2Fgithub.com%2FSal-zinho%2FPulse)


Free, open-source Windows 10/11 x64 system and gaming utility. Pulse offers a dashboard, reviewed and reversible Windows tweaks, per-game and routine profiles, local hardware and network diagnostics, cleanup tools, and measured FPS comparisons.

> AI-assisted implementation: OpenAI Codex, at the user's direction.

## Download

See [Releases](https://github.com/Sal-zinho/Pulse/releases) for `Pulse-Setup-1.2.2-x64.exe`. Review the installer SHA-256 and unsigned status in the release notes. The installer allows a custom folder, optional shortcuts, and standard per-user Windows uninstall. It preserves Pulse preferences and history on uninstall.

## Features

- Overview: hardware inventory, CPU/RAM/GPU/disk readings, local gateway ping, session history, and live charts.
- PC Boost: review system state and apply selected recommendations with recorded restoration values.
- Game Mode: detect games, tune per-game process priority and supported Windows graphics preference, and optionally request closure of user-selected apps or temporarily pause selected nonessential services.
- FPS estimates: compare actual PresentMon baseline and profiled captures for the same game. No synthetic or guaranteed frame-rate promise.
- Routine profiles: Study, Work, Battery Saver, and Rendering. Sessions can expire or be ended manually; temporary changes are journaled for restoration.
- App Tuner: inspect known applications and supported Windows/NVIDIA graphics preferences.
- Tweaks: 41 reviewed settings with descriptions, risk levels, impact notes, search, category filters, state checks and restoration history.
- Debloat: review optional packages for the current Windows user before selected removals.
- Memory and cleanup: inspect temporary files, quarantine eligible files for recovery, trim selected processes, and clear local DNS cache.
- Network and DNS: compare public IPv4 resolvers and apply the selected resolver to a chosen adapter with a recorded previous value.
- Timer: measure local wait resolution and request a supported process-level timer resolution.
- Hardware and BIOS: read hardware, TPM and Secure Boot values and open Windows recovery controls; firmware settings remain under the PC's own controls.
- Preferences: rounded supplied logo, always-on fluid animations, light/dark themes, English/Português (Brasil), and close-to-tray behavior.

## Risk and restoration

Pulse labels settings by impact and explains consequences before use. Some changes can have lasting effects: uninstalling Store apps may remove their local data; emptying quarantine permanently deletes its contents; disabled updates can delay security fixes; hibernation changes affect Fast Startup; DNS changes can disrupt VPN, family-filter, or corporate networks; NTFS timestamp changes cannot reconstruct timestamps skipped during the interval. A restore journal covers only values Pulse can record. It cannot recover deleted user data, historical filesystem metadata, a firmware change, or reverse a Windows feature upgrade. Read the in-app impact details and `README.pt-BR.md` before applying high-impact settings.

The FPS card requires recordings of the same game and comparable scene, resolution and quality. It reports observed data and does not predict hardware capability without a baseline.

## Build

Requirements: Windows 10/11 x64 and the .NET 8 SDK.

```powershell
dotnet publish Pulse.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -o dist
Copy-Item PresentMon.exe,PresentMon-LICENSE.txt dist\
```

The bundled PresentMon 2.4.1 is Intel's MIT-licensed release. Its copyright and license are in `PresentMon-LICENSE.txt`. To build the installer, install NSIS 3.13 and compile `Pulse-Installer.nsi`, supplying the published payload folder and `Assets\Pulse.ico` according to the script's `PAYLOAD`, `ICON`, and `OUTPUT` definitions. The released setup is unsigned.

## Attribution

Pulse's source and original implementation in this workspace were prepared with OpenAI Codex assistance under user direction. The app is an independent implementation and uses original Pulse identity and supplied branding. PresentMon is a separate Intel component and is distributed under its included license.

## Languages

- English: [README.md](README.md)
- Português (Brasil): [README.pt-BR.md](README.pt-BR.md)
- Bilingual 1.2.1 release notes: [RELEASE_NOTES_1.2.1.md](RELEASE_NOTES_1.2.1.md)
- Detailed test report: [Pulse-1.2.1-relatorio-testes.md](Pulse-1.2.1-relatorio-testes.md)

