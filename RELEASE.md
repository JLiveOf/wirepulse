# WirePulse 5.2.8 Kaito

- Make linear object gradient motion scroll continuously in one direction, with a seamless repeating palette.

- Animate optional object gradients with rotation or linear drift, with adjustable speed and reverse direction.
- Adjust animation speed on artwork and custom gradient backgrounds.
- Reset individual object sliders without moving the object or replacing its content and colors.
- Keep clock glyphs and gradient placement stable when separators blink.
- Includes both 5.2.5 hotfixes: macOS AirPlay audio detection and smoother Windows GIF scaling.

## Installation

- **Windows 10 or 11, x64.** Run the setup executable or extract the portable ZIP.
- **macOS 14.2 or later, Apple Silicon.** Open the disk image and drag WirePulse to Applications, or extract the ZIP and move the app there. Allow system-audio recording when prompted.
- **Linux x64.** Install the Debian package with your package manager or extract the portable tarball and run WirePulse. FFmpeg is required for video backgrounds.

Use the SHA-256 manifest to verify your download. See the repository documentation for graphics backend and desktop-session requirements.

## Known limitations

On Linux, the animated desktop background requires a compatible X11 session or XWayland. Pure Wayland sessions cannot host the animated background in this release. The macOS downloads target Apple Silicon. Acoustic sound pressure depends on the user's output device and volume calibration; the bundled audio was checked digitally, not certified at a physical dB SPL level.
