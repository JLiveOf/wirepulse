# WirePulse 5.0.1 Kaito

This hotfix removes the import size limit for background videos on Windows, Linux, and macOS. Video format support and the portable layout packaging limits still apply.

Kaito expands the desktop editor with stereo spectrum modes, textured orbs, timed lyrics, animated artwork gradients, and photo or video backgrounds. The startup animation plays on the wallpaper and restores the scene when it ends. Portable layouts carry compatible scene objects and assets between systems.

The spectrum returns to the WirePulse 4.5.1 frequency bands, amplitude normalization, and smoothing. The original orb responds to smoothed bass. Background motion follows detected onsets, with tempo available to control movement.

The Windows app uses WinUI 3 and supports native Direct3D and Direct2D visualization paths. macOS uses SwiftUI, AppKit, Metal, and Core Audio. Linux uses native GTK controls and PulseAudio-compatible capture, including PipeWire systems with its PulseAudio compatibility service.

## Installation

- **Windows 10 or 11, x64.** Run the setup executable or extract the portable ZIP.
- **macOS 14.2 or later, Apple Silicon.** Open the disk image and drag WirePulse to Applications, or extract the ZIP and move the app there. Allow system-audio recording when prompted.
- **Linux x64.** Install the Debian package with your package manager or extract the portable tarball and run WirePulse. FFmpeg is required for video backgrounds.

Use the SHA-256 manifest to verify your download. See the repository documentation for graphics backend and desktop-session requirements.

## Known limitations

On Linux, the animated desktop background requires a compatible X11 session or XWayland. Pure Wayland sessions cannot host the animated background in this release. The macOS downloads target Apple Silicon.
