# WirePulse 5.2.4 Kaito

WirePulse 5.2.4 adds desktop context-menu access to the editor on Windows, Linux Mint and macOS.

- Windows keeps its classic desktop menu command. On Windows 11 build 26100 or later, the installer offers an optional signed shell extension for the modern App extensions menu. Enabling it requires administrator approval to trust the bundled signing certificate.
- Linux Mint's Nemo desktop menu offers Edit desktop with WirePulse from the installed Debian package.
- macOS bundles a Finder Sync extension for the Desktop folder. Enable WirePulse Desktop in System Settings > General > Login Items & Extensions > File Providers if macOS does not enable it automatically.
- GNOME desktops without a desktop-icon extension do not provide a desktop context menu for applications to extend.

WirePulse 5.2.3 was a settings and stability update for Windows, Linux and macOS.

- Settings now show Audio, Third-party connections, Performance, and Startup. Music provider selection lives in the music-card editor, and lyrics objects have a font picker.
- Desktop editing, layout import, and layout export are grouped together. Audio settings no longer show the BPM estimation switches.
- Fixed a Cinnamon X11 error-handler recursion that could crash WirePulse while positioning its wallpaper behind desktop icons.

- Linux Mint Cinnamon now keeps Nemo desktop icons above the animated wallpaper without clipping or cutting out the background.
- The separate-display switch in Linux settings has a consistent height and layout.
- Sliders in platform settings and editors ignore the mouse wheel while remaining adjustable by dragging and keyboard.
- GitHub Actions now use Node 24 compatible actions. Platform-specific APIs, screenshot encoding, and GTK controls use supported calls.

The 5.2 improvements remain available:

- The startup animation plays on the wallpaper. Setup and release notes open directly at their final size, without the former expanding splash window.
- The macOS editor opens and changes objects with less work. Flipping the music card and other objects keeps their contents within the object's bounds; the editing toolbar aligns with the hidden Dock.
- The Windows settings window closes when entering the desktop editor. Background media controls are clearer, and multiple GIFs play more smoothly.
- Editor transform and layer controls are arranged consistently. Linux has a horizontal editor toolbar and a standard-size application-menu icon.
- Layout import and export sit beside the separate-display control on every platform. Lyrics without line timing show a clear synchronization notice instead of shrinking the entire text into the desktop element.
- Bundled setup and release-note audio has been normalized. Automated playback coverage now includes 15 GIFs running concurrently at normal speed.
- The shared first-run layout, Cider lyric synchronization and separate pause switches for maximized and fullscreen apps remain available on all platforms.

The Windows app uses WinUI 3 and supports native Direct3D and Direct2D visualization paths. macOS uses SwiftUI, AppKit, Metal, and Core Audio. Linux uses native GTK controls and PulseAudio-compatible capture, including PipeWire systems with its PulseAudio compatibility service.

## Installation

- **Windows 10 or 11, x64.** Run the setup executable or extract the portable ZIP.
- **macOS 14.2 or later, Apple Silicon.** Open the disk image and drag WirePulse to Applications, or extract the ZIP and move the app there. Allow system-audio recording when prompted.
- **Linux x64.** Install the Debian package with your package manager or extract the portable tarball and run WirePulse. FFmpeg is required for video backgrounds.

Use the SHA-256 manifest to verify your download. See the repository documentation for graphics backend and desktop-session requirements.

## Known limitations

On Linux, the animated desktop background requires a compatible X11 session or XWayland. Pure Wayland sessions cannot host the animated background in this release. The macOS downloads target Apple Silicon. Acoustic sound pressure depends on the user's output device and volume calibration; the bundled audio was checked digitally, not certified at a physical dB SPL level.
