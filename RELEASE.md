# WirePulse 5.1.0 Kaito

- The macOS editor does less work when opening and switching objects. Its toolbar sits at the bottom of the display in editing mode.
- macOS uses the Windows lyric sweep and row style. Cider timing drives the highlight and stale lyrics are discarded on track changes.
- New installs and resets use a shared layout with two spectrum displays, the music card, a clock, lyrics, and an orb over the system wallpaper.
- Setup and Performance settings offer separate switches for maximized windows and fullscreen apps on all three platforms.

The Windows app uses WinUI 3 and supports native Direct3D and Direct2D visualization paths. macOS uses SwiftUI, AppKit, Metal, and Core Audio. Linux uses native GTK controls and PulseAudio-compatible capture, including PipeWire systems with its PulseAudio compatibility service.

## Installation

- **Windows 10 or 11, x64.** Run the setup executable or extract the portable ZIP.
- **macOS 14.2 or later, Apple Silicon.** Open the disk image and drag WirePulse to Applications, or extract the ZIP and move the app there. Allow system-audio recording when prompted.
- **Linux x64.** Install the Debian package with your package manager or extract the portable tarball and run WirePulse. FFmpeg is required for video backgrounds.

Use the SHA-256 manifest to verify your download. See the repository documentation for graphics backend and desktop-session requirements.

## Known limitations

On Linux, the animated desktop background requires a compatible X11 session or XWayland. Pure Wayland sessions cannot host the animated background in this release. The macOS downloads target Apple Silicon.
