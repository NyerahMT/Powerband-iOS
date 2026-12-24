# Powerband iOS

Native offline iPhone engine calibration and dyno simulator. This is the mobile edition of NyerahWorks' Powerband, using the original C# engine simulation, ECU maps, turbo and hardware models, and synthesized 48 kHz stereo audio. The interface uses UIKit; AudioQueue replaces Windows waveOut.

## Build & install

The public macOS Actions workflow builds a physical-device ARM64 app and packages **Powerband-unsigned.ipa**. Download the artifact from a successful [Actions run](https://github.com/NyerahMT/Powerband-iOS/actions), extract its ZIP, and sign the IPA with your own signing method. No signing secrets or provisioning profiles are stored in the repository.

Local build: install .NET 10, a compatible Xcode and the iOS workload (`dotnet workload install ios`), then run `dotnet build Powerband.iOS -c Release -r ios-arm64 -p:EnableCodeSigning=false`.

## Landscape controls

The iPhone edition shares the Windows calibration, dyno, logger, setup, DFCO, anti-lag, engine, camshaft, audio, hardware, library, boost and systems screens. The workshop is omitted. Core Graphics draws the Windows layout with iOS fonts.

Pinch to zoom and pan with two fingers. Drag across the map to select a region. Double-tap a cell or tap its value for numeric entry. Tap POWERBAND for the guide. Use Library to export the current tune or import the matching JSON file. Exported tunes and CSV files are available in Files under Powerband. Local autosaves are separate.

## Xbox controls

- Left stick moves the cursor. A or RB clicks and drags. Right stick up/down adjusts the selected cells.
- LB starts or stops the engine. RT applies throttle. Hold LT for enabled rolling anti-lag. X starts a pull. B aborts and lifts. Y switches banks.
- D-pad left opens Calibration, right opens Dyno, up opens Systems and down opens Logger. Menu pauses.
- In numeric entry, use the D-pad to select digits, A to type, X to delete, Menu to confirm and B to cancel.

Simulated calibrations are for this game only.

## Source and sound attribution

Original Powerband simulation and synthesis by NyerahWorks. Windows-specific UI and output have not been copied. The processed audio resource retains MIT and CC0 attribution in [assets/NOTICE.md](Powerband.Core/assets/NOTICE.md) and [MIT license](Powerband.Core/assets/LICENSE-exhaust.txt). See `Powerband.Tests` for the core regression harness.
