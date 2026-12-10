# WirePulse 5.2.14 Kaito

- Leave only Orb enabled in the Add menu during the tutorial.
- Verify native GTK onboarding and editor sliders on Cinnamon, and keep sliders visible when the fallback editor is used.
- Restrict HTML widget navigation, external resources and shared storage.
- Enforce ZIP limits while extracting and reject linked assets.
- Keep non-scriptable app names out of macOS automation scripts.
- Cap artwork reads and downloads and restrict FFmpeg input protocols.
- Protect Windows Cider tokens with DPAPI and create private Linux settings files.

## Installation

- **Windows 10 or 11, x64.** Run the setup executable or extract the portable ZIP.
- **macOS 14.2 or later, Apple Silicon.** Open the disk image and drag WirePulse to Applications, or extract the ZIP and move the app there. Allow system-audio recording when prompted.
- **Linux x64.** Install the Debian package with your package manager or extract the portable tarball and run WirePulse. FFmpeg is required for video backgrounds.

Use the SHA-256 manifest to verify your download. See the repository documentation for graphics backend and desktop-session requirements.

## Known limitations

On Linux, the animated desktop background requires a compatible X11 session or XWayland. Pure Wayland sessions cannot host the animated background in this release. The macOS downloads target Apple Silicon. Acoustic sound pressure depends on the user's output device and volume calibration; the bundled audio was checked digitally, not certified at a physical dB SPL level.
