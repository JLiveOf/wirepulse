# WirePulse 5.3.0 Kaito

WirePulse 5.3.0 Kaito brings a redesigned multi-display editor, Bluetooth audio reception on Windows and Linux, and native crash recovery with a safe startup option.

## Desktop editor

- Edit multiple displays in one session, move objects between independent layouts, and back up layouts before changing the display configuration.
- Zoom the canvas with Ctrl + mouse wheel. Double-click an object to edit it exclusively, then zoom the object instead of the canvas. Objects can be moved outside the desktop frame and selected there.
- Pan the canvas with Ctrl + drag on Windows or with two fingers on a Mac trackpad. On macOS, pinch to zoom, rotate with a gesture, and use two fingers to move an exclusively selected object with snapping.
- The desktop animates into and out of the editor. An animated mesh surrounds the canvas and fades at the edges when the desktop itself uses a mesh.

## Audio, performance, and recovery

- Opt in to Bluetooth audio reception on supported Windows and Linux systems. Windows shows the connected device name. Linux can use track metadata from an AVRCP player when the device supplies it.
- Reuse textures and decoded frames across objects that use the same image or GIF, while each GIF keeps its own playback position.
- View render and resource metrics in Technical Statistics. The recovery window can open WirePulse in safe mode and prepare a GitHub report with logs from the previous session.
- A signed update manifest identifies the source commit and protects the integrity of the release packages.

## Installation

- **Windows x64:** Run the setup executable or extract the portable ZIP.
- **macOS 14.2 or later, Apple Silicon:** Open the DMG and drag WirePulse to Applications, or use the ZIP. Allow system audio recording for audio visualizations.
- **Linux x64:** Install the DEB package or extract and run the portable tarball. FFmpeg is required for video backgrounds.

Use the included SHA-256 checksums to verify downloads.

## Known limitations

- Linux animated wallpapers require a compatible X11 session or XWayland. Pure Wayland sessions cannot host the animated wallpaper in this release.
- The macOS build targets Apple Silicon and is ad-hoc signed. Repeated rotation gestures on a Sidecar display can be unstable.
- Bluetooth reception depends on the system and adapter capabilities. Windows does not expose track metadata through WirePulse's Bluetooth receiver.

[Full changes since 5.2.14](https://github.com/JLiveOf/wirepulse/compare/v5.2.14...v5.3.0)
