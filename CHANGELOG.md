# Changelog

## 5.3.6 · Kaito

- Keep the background at the bottom of the layer list and prevent removal, duplication and reordering. The tutorial now covers canvas navigation and exclusive object editing.
- Read privacy and license documents in the application, with localized WirePulse text and original third-party notices.
- Inspect live logs and resource details in Technical statistics.
- Move Windows diagnostics and startup polling off the wallpaper thread and improve focused Bluetooth capture when pairing aliases differ.

## 5.3.5 · Kaito

- Respect focused Windows audio when a Bluetooth phone connects. Require an identifiable session instead of switching to the entire output.
- Reset stale tempo history after silence and preserve onset response. Reuse deterministic star parameters.
- Discard superseded artwork, bound video invalidations and avoid paused decoder polling.
- Add optional CPU-side update and draw cadence percentiles to desktop diagnostics.

## 5.3.4 · Kaito

- Animate Windows editor zoom on the compositor and keep the preview aligned with selection outlines.
- Keep current release notes visible and group previous stable and experimental notes in a collapsed section on all three platforms.

## 5.3.3 · Kaito

- Animate the Windows editor along the same curved path as macOS and align its toolbar. Remove the remaining native panel borders.
- Animate the live macOS desktop with Core Animation and draw selection feedback before laying out the inspector.
- Reuse lyric layouts, pause covered animations and avoid redundant Metal submissions for silent spectra.

## 5.3.2 · Kaito

- Remove the white window borders from the Windows Objects panel and editor toolbar.

## 5.3.1 · Kaito

- Open the desktop editor at 68% zoom and leave room for the inspector and toolbar.
- Show dashed object outlines in the editor, including items whose content is currently hidden.
- Keep the macOS music card centered and aligned with its selection box when it is rotated and moved in Sidecar.
- Remove the object angle slider from the editor on Windows, Linux, and macOS.

## 5.2.14 · Kaito

- Leave only Orb enabled in the Add menu during the tutorial.

## 5.2.13 · Kaito

- Verify native GTK onboarding and editor sliders on Cinnamon, and keep sliders visible when the fallback editor is used.

## 5.2.12 · Kaito

- Restrict HTML widget navigation, external resources and shared storage.
- Enforce ZIP limits while extracting and reject linked assets.
- Keep non-scriptable app names out of macOS automation scripts.
- Cap artwork reads and downloads and restrict FFmpeg input protocols.
- Protect Windows Cider tokens with DPAPI and create private Linux settings files.

## 5.2.10 · Kaito

- Add illustrated layout choices and an optional tutorial invitation, with upward transitions across platforms.
- Play the splash sound with the tutorial completion message, and keep macOS editor panels from passing clicks to desktop objects.
- Release the active background video before deleting imported assets during full reset.

## 5.2.9 · Kaito

- Add an interactive desktop guide with two starting layouts and instructions for adding and saving an orb.
- Keep the system wallpaper as the starting background and leave the orb for the user to add.
- Preserve the What’s New song mute preference across updates.
- Refresh the audio meter at the display cadence and add native Windows settings transitions.
- Improve Apple Music capture and lyrics on Windows, add MOV playback through the video decoder, and add settings reset and issue reporting controls.

## 5.2.8 · Kaito

- Make linear object gradient motion scroll continuously in one direction, with a seamless repeating palette.

## 5.2.7 · Kaito

- Animate optional object gradients with rotation or linear drift, with adjustable speed and reverse direction.
- Adjust animation speed on artwork and custom gradient backgrounds.
- Reset individual object sliders without moving the object or replacing its content and colors.
- Keep clock glyphs and gradient placement stable when separators blink.
- Includes both 5.2.5 hotfixes: macOS AirPlay audio detection and smoother Windows GIF scaling.

## 5.2.5 · Kaito

- Limit each desktop layout to one background and consolidate duplicates in saved and imported layouts.
- On macOS, keep the wallpaper in place when the Dock changes without changing the display bounds.
- On macOS, honor GIF frame delays and fit the clock text inside its bounds.

## 5.2.4 · Kaito

- Add a Windows 11 desktop context command with optional signed shell package installation; retain the classic desktop menu command.
- Add a Nemo desktop action on Linux Mint and a Finder Sync desktop action on macOS.
- GNOME desktops without a desktop-icon extension need their extension to provide a desktop context menu.

## 5.2.3 · Kaito

- Simplified Settings to Audio, Third-party connections, Performance, and Startup across Windows, Linux, and macOS.
- Moved the music provider control into the music-card editor and added font selection for lyrics objects.
- Grouped desktop editing with layout import and export; removed the BPM estimation switches from Audio settings.
- Fixed a Cinnamon X11 error-handler recursion that could crash WirePulse when placing the wallpaper behind desktop icons.

## 5.2.2 · Kaito

- Fixed Linux Mint Cinnamon stacking so Nemo desktop icons remain visible above the animated wallpaper without cutouts.
- Aligned the separate-display switch in native Linux settings and prevented mouse-wheel changes on sliders in the platform editors and settings.
- Updated GitHub Actions for Node 24 and replaced deprecated platform, screenshot, and GTK calls without changing their behavior.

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
