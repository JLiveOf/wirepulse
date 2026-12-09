# WirePulse 5.2.10 Kaito

- Open the interactive guide in Settings → Startup. Choose the default layout or start with two spectra, then follow the editor as you add and position an orb.
- Keep the system wallpaper in both tutorial layouts. Existing layouts are preserved until you save the tutorial draft.
- Keep the What’s New song muted across updates.
- Draw the settings audio meter at the display’s refresh rate. Windows settings now transitions upward when switching categories.
- Improve Apple Music capture and lyrics on Windows, support MOV backgrounds through the video decoder, and add settings reset and issue reporting controls.

- Choose a starter layout from illustrated cards, then take or skip the guided tour. Startup pages slide up as you move between them.
- Follow the orb’s customization controls, get help with reporting issues, and finish with the desktop splash animation and sound.
- Keep pointer input within the macOS tutorial and properties panels so clicks reach their controls.
- Fix full reset when a video background is playing.

## Installation

- **Windows 10 or 11, x64.** Run the setup executable or extract the portable ZIP.
- **macOS 14.2 or later, Apple Silicon.** Open the disk image and drag WirePulse to Applications, or extract the ZIP and move the app there. Allow system-audio recording when prompted.
- **Linux x64.** Install the Debian package with your package manager or extract the portable tarball and run WirePulse. FFmpeg is required for video backgrounds.

Use the SHA-256 manifest to verify your download. See the repository documentation for graphics backend and desktop-session requirements.

## Known limitations

On Linux, the animated desktop background requires a compatible X11 session or XWayland. Pure Wayland sessions cannot host the animated background in this release. The macOS downloads target Apple Silicon. Acoustic sound pressure depends on the user's output device and volume calibration; the bundled audio was checked digitally, not certified at a physical dB SPL level.
