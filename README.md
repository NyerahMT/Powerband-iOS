# Powerband for iOS

A native iPhone engine tuning and dyno simulator, based on the original Powerband C# simulation. The goal is to retain the desktop game's engine behavior and sound while building an interface designed specifically for iOS.

## Development status

Early port — not yet playable or buildable. Seven original simulation and acoustic source files have been imported unchanged. Compilation and dependency resolution are pending.

## Repository layout

- `Powerband.Core/` — original engine, hardware, blueprint, powertrain, driving strategies, acoustics and effects source files.
- Native iOS application, audio output, tests and CI packaging will be added as the port progresses.

## Planned implementation

- Preserve engine physics, ECU maps, hardware customization, forced induction, DFCO and rolling anti-lag.
- Port the original audio synthesis and its required PCM resource; replace Windows audio output with native iOS audio.
- Implement landscape touch controls, calibration tables, live telemetry and dyno runs.
- Compile for ARM64 using .NET for iOS on GitHub-hosted macOS runners.
- Package an unsigned IPA for manual signing and installation.

## Building

No supported build command or IPA is available yet. The imported core is not a complete project and has not been compiled on iOS. Build instructions will be added once the project and workflow are verified.

## Project history

This repository previously hosted ReflexRecomp. Its legacy files were removed from the active tree, but previous commits remain available in Git history. The original Windows Powerband project is maintained separately and is not modified by this port.
