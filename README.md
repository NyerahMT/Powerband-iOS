# Powerband iOS

Native offline iPhone engine calibration and dyno simulator. This is the mobile edition of NyerahWorks' Powerband, using the original C# engine simulation, ECU maps, turbo and hardware models, and synthesized 48 kHz stereo audio. The interface uses UIKit; AudioQueue replaces Windows waveOut.

## Build & install

The public macOS Actions workflow builds a physical-device ARM64 app and packages **Powerband-unsigned.ipa**. Download the artifact from a successful [Actions run](https://github.com/NyerahMT/Powerband-iOS/actions), extract its ZIP, and sign the IPA with your own signing method. No signing secrets or provisioning profiles are stored in the repository.

Local build: install .NET 10, a compatible Xcode and the iOS workload (`dotnet workload install ios`), then run `dotnet build Powerband.iOS -c Release -r ios-arm64 -p:EnableCodeSigning=false`.

## Controls

Select an engine and turbo, start it, and move the throttle slider. Enable cell hold to request RPM/load on the absorber. Start a dyno pull at idle for an automatic full-load sweep. Choose an ECU map and tap a cell to increment, decrement, enter an exact value, undo, or reset the map. Scroll the map horizontally and vertically. The live operating cell is highlighted amber; your selected cell is teal. The dyno graph displays horsepower (teal) and torque (orange). DFCO, knock guard, ALS and exhaust audio are adjustable.

This initial native edition is a tuning bench, not the desktop 3D workshop. Engine simulation and acoustics are retained; the interface and device runtime require physical phone testing. Simulated calibrations are not intended for real engines.

## Source and sound attribution

Original Powerband simulation and synthesis by NyerahWorks. Windows-specific UI and output have not been copied. The processed audio resource retains MIT and CC0 attribution in [assets/NOTICE.md](Powerband.Core/assets/NOTICE.md) and [MIT license](Powerband.Core/assets/LICENSE-exhaust.txt). See `Powerband.Tests` for the core regression harness.
