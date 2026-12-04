# Changelog

## 5.2.1 · Kaito

- Fixed Linux Mint Cinnamon stacking so Nemo desktop icons remain visible above the animated wallpaper without cutouts.
- Aligned the separate-display switch in native Linux settings and prevented mouse-wheel changes on sliders in the platform editors and settings.
- Updated GitHub Actions to Node 24 compatible action versions and removed platform API and obsolete screenshot encoder warnings.

## 5.2.0 · Kaito

- Removed the old expanding splash window on Windows, Linux and macOS. The startup animation now runs on the wallpaper; setup and release notes open at their final size.
- Fixed macOS object mirroring so flipping the music card or other scene objects keeps their content inside the object's bounds.
- Reduced macOS editor work when switching to lyrics and aligned the editing toolbar with the hidden Dock.
- Fixed the Windows settings-to-editor handoff, GIF playback performance and background media controls.
- Reordered editor transform and layer controls across platforms, improved the Linux GTK toolbar, and added a standard-size Linux launcher icon.
- Normalized bundled UI audio assets and added a 15-concurrent-GIF playback regression test.
- Moved layout import/export next to separate-display settings and replaced untimed lyric lists with a clear synchronization notice on all platforms.

## 5.1.0 · Kaito

- The macOS editor does less work when opening and switching objects. Its toolbar sits at the bottom of the display in editing mode.
- macOS uses the Windows lyric sweep and row style. Cider timing drives the highlight and stale lyrics are discarded on track changes.
- New installs and resets use a shared layout with two spectrum displays, the music card, a clock, lyrics, and an orb over the system wallpaper.
- Setup and Performance settings offer separate switches for maximized windows and fullscreen apps on all three platforms.

## 5.0.1 · Kaito

- Removed the import size limit for background videos on Windows, Linux, and macOS.

## 5.0.0 · Kaito

- Added timed lyrics, cover-art and custom gradients, media backgrounds, stereo spectrum controls and textured orbs.
- Added rotation snapping, directional flips and multi-stop gradients to the desktop editor.
- Moved the startup animation onto the wallpaper and restored the scene after playback.
- Restored the WirePulse 4.5.1 spectrum response and bass-driven orb pulse.
- Added Apple Silicon disk image packaging alongside the ZIP.
