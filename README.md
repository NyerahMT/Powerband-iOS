# Powerband iOS

Native offline iPhone engine calibration and dyno simulator. This is the mobile edition of NyerahWorks' Powerband, using the original C# engine simulation, ECU maps, turbo and hardware models, and synthesized 48 kHz stereo audio. The interface uses UIKit; AudioQueue replaces Windows waveOut.

## Build & install

The public macOS Actions workflow builds a physical-device ARM64 app and packages **Powerband-unsigned.ipa**. Download the artifact from a successful [Actions run](https://github.com/NyerahMT/Powerband-iOS/actions), extract its ZIP, and sign the IPA with your own signing method. No signing secrets or provisioning profiles are stored in the repository.

Local build: install .NET 10, a compatible Xcode and the iOS workload (`dotnet workload install ios`), then run `dotnet build Powerband.iOS -c Release -r ios-arm64 -p:EnableCodeSigning=false`.

## Controls

Use the fixed station bar to switch between Dyno, ECU calibration, Engine (hardware and camshaft), Setup (ECU strategies), Audio, and Logs without resetting the running engine. Start, pull, abort and throttle controls remain available in every station. Select an engine and turbo in Engine, start it, and move the throttle slider. Enable cell hold to request RPM/load on the absorber. Start a dyno pull at idle for an automatic full-load sweep. Choose an ECU map and tap a cell to increment, decrement, enter an exact value, undo, or reset the map. Scroll only the ECU grid horizontally and vertically. Dyno and Logs have dedicated graphs; the logger retains the latest 60 seconds at approximately 10 Hz with freeze, and the dyno keeps the last ten pulls for comparison. Hardware, setup and acoustic controls have their own scrollable panels. The live operating cell is highlighted amber; your selected cell is teal. The dyno graph displays horsepower (teal) and torque (orange). DFCO, knock guard, ALS and exhaust audio are adjustable.

This initial native edition is a tuning bench, not the desktop 3D workshop. Engine simulation and acoustics are retained; the interface and device runtime require physical phone testing. Simulated calibrations are not intended for real engines.

## Xbox controller

Pair the controller in iOS and release the buttons and triggers when connecting or returning to the app. RT controls throttle. Hold LT for enabled rolling anti-lag. X starts a pull and B aborts and lifts. LB and RB cycle stations. Y switches between Dyno and ECU.

- Dyno — A starts or stops the engine. D-pad up toggles cell hold.
- ECU — A switches tune banks. D-pad selects a cell. Move the left stick horizontally to change maps and the right stick vertically to edit. Fine mode steps by 0.001 lambda or 0.1 on other maps. Each bank has its own 64-edit undo history. More includes smooth, copy to the other bank and reset.
- Engine, Setup and Audio — D-pad up/down selects a control. Left/right adjusts it. Stop the engine to cycle engine or induction packages. A controls ignition outside ECU.
- Logs — D-pad left/right changes the channel group.

Banks live in memory and reset when changing to incompatible hardware or closing the app. Touch remains available for numeric entry, dialogs and all other controls.

## Source and sound attribution

Original Powerband simulation and synthesis by NyerahWorks. Windows-specific UI and output have not been copied. The processed audio resource retains MIT and CC0 attribution in [assets/NOTICE.md](Powerband.Core/assets/NOTICE.md) and [MIT license](Powerband.Core/assets/LICENSE-exhaust.txt). See `Powerband.Tests` for the core regression harness.
