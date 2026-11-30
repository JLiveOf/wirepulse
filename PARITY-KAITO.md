# WirePulse Kaito macOS parity

## Baseline

- Latest published Kaito tag observed: `v5.0.0-beta.9`, commit `ed53356`.
- Latest Kaito source inspected: local and remote `kaito-beta-10` at `0991da4`. No beta 10 tag was present. Use its Windows implementation first, Linux second.
- Since beta 9 the desktop changes are `b45bd6e` (selectable sound pulses) and `b31e350` (beta 10 integration). The native starting branch already includes the prior port and subsequent audio band changes. Initial working tree was clean.

| Feature | Desktop reference | macOS status | Correction or validation |
|---|---|---|---|
| Background geometry and imported mode defaults | `desktop/Scene/SceneDocument.cs` | VERIFIED | Malformed mode and displaced background fixture imports and re-exports with desktop defaults and full-screen bounds. Background geometry controls and handles are omitted. |
| Rotation grip | `desktop/Editor/EditorCanvas.cs` | IMPLEMENTED | Preserve initial pointer angle and rotation so grabbing the edge of the handle cannot introduce a jump. |
| Directional flips | `desktop/Editor/EditorWindow.cs` | IMPLEMENTED | Provide idempotent left, right, up and down operations. Compare editor and round-trip behavior. |
| Focused audio and provider priority | `desktop/Platform/ProcessAudioCapture.cs` | MANUAL_TEST_REQUIRED | Exercise two real simultaneous sources, source changes, browser helpers, permission denial and recovery. |
| Beta 10 DC regression | `desktop/Core/Spectrum.cs` | VERIFIED | Replaced the stale beta 9 assertion. Native FFT self-test covers DC magnitude and peak, Nyquist, silence and stereo at 44.1, 48, 96 and 192 kHz. |
| FFT, stereo, BPM and sound pulses | `desktop/Core/Spectrum.cs`, `TempoPulse.cs`, `desktop/Rendering/VisualizerPainter.cs` | PARTIAL | Compare deterministic fixtures against beta 10 after its band changes. Verify per-channel pulse envelopes. |
| Rendering and reactive gradients | `desktop/Rendering/CoverGradient.cs`, `VisualizerPainter.cs`, `Rendering/Native/VectorFrame.cs` | PARTIAL | Compare identical scene frames, gradient transitions, scaling and object opacity. Profile CPU, GPU and allocations. |
| Media and lyrics | `desktop/Rendering/MediaBackground.cs`, `desktop/Core/CiderLyrics.cs`, `LrclibLyrics.cs` | MANUAL_TEST_REQUIRED | Run real Apple Music, Cider and Spotify sessions, extended playback and media replacement. Audit retries and timing against desktop. |
| Editor and layout portability | `desktop/Editor/EditorWindow.cs`, `EditorCanvas.cs`, `desktop/Scene/LayoutPackage.cs` | PARTIAL | Reuse editor and layout tests, then import and re-export a beta 10 desktop export. Compare snapping, resize, undo and layer ordering. |
| Settings, clock, fonts and localization | `desktop/SettingsWindow.cs`, `desktop/LinuxUI/native.py`, `desktop/Assets/controls.json` | PARTIAL | Run shared checks, compare conditional controls and defaults by variant and scene state. |
| Displays, Sidecar, coverage and splash | `desktop/WallpaperView.cs`, native platform hosts | MANUAL_TEST_REQUIRED | Confirm offset placement, fullscreen and maximized coverage, mixed refresh and splash restoration with multiple real displays. |
| Startup, updates and beta channel | `desktop/Core/UpdateService.cs`, `.github/workflows/release.yml` | PARTIAL | Exercise beta-channel metadata and package selection plus legacy settings preservation. |

## Resume

The first beta 10 build exposed a stale FFT assertion; relocation also failed because it launches that self-test. The corrected build passed focused FFT and portable-layout checks. Next compare beta 10 audio fixtures and sound pulse envelopes before working through rendering and editor differences. Keep prior installed preferences and layouts. Remote writes require separate authorization.

The corrected Apple Silicon build passed all 18 local workflow commands, including editor, Kaito, relocation, signature, localization and the shared parity check. The existing editor test does not simulate grabbing the rotation grip off-center.

## Live visual QA

- Remote beta 10 still matched `0991da4`. Inspected the historical Windows `docs/media/editor-demo.jpg` for composition. It uses different media, dimensions and audio from the live Mac scene, so direct visual equivalence remains unverified.
- VERIFIED on the pre-fix app: CUA captured and displayed the live wallpaper, Audio settings and editor. The wallpaper showed Apple Music artwork, metadata, progress and instrumental status. The editor showed selected-object handles. Clicking the left flip disabled its action, and the discard dialog closed the changed draft without saving.
- BUG seen in screenshots: the 170-point settings sidebar clipped “Conexiones de terceros”. Widened to 225 points. The editor clipped all four flip labels in a single row. Split them into two rows. Both fixes need post-build screenshot checks.
- BUG seen in the release highlights window: beta 10 showed the generic GitHub fallback. Its catalog omits icons, which the Swift decoder previously required. Missing icons now use the native sparkles symbol.
- The shell screenshot command failed with “could not create image from display”. CUA window capture worked. Closed both temporary test app instances at the user’s request. Resume the post-fix visual checks with a single WirePulse instance. Other settings pages and the remaining visual matrix are still pending.

- Spectrum flip regression (reported on the live app). The legacy layer transform could move the Metal drawable outside the clipped scene node. Spectrum flips now mirror only the spectrum's Metal vertices in place. The editor's hit region and other layers keep their existing coordinates. A deterministic Metal renderer test checks both axes and their combination for original and minimalist spectra.

The rebuilt Apple Silicon app passed the spectrum flip regression, the existing editor self-test and signature verification. Live screenshot confirmation remains pending.

## User-selected pulse baseline

The Mac now uses the pulse behavior from `v5.0.0-beta.6` (`61d4157`). The Swift renderer and desktop reference use detected onsets with decay. BPM no longer schedules visual pulses. The Cider/estimated BPM remains available for the background speed multiplier. Per-object pulse selection is removed from the Mac editor, while the layout decoder and encoder retain the field for compatibility. This is an intentional divergence from beta 10 Windows/Linux. The standalone onset probe verified silence with BPM alone, detected onset decay, stale-sample cutoff and channel isolation.

The user subsequently selected the latest published macOS stable build, 4.5.1 (`a63bfd5)), as the pulse reference. The native mesh orb now uses the stable smoothed 20–160 Hz band average for scaling. Background motion keeps the stable onset and decay behavior and the widget receives the stable raw beat value. The beta's image orb has no stable counterpart and uses the same bass envelope for uniform scaling. Existing capture options and layout fields are retained.

- Layout transport: macOS now preserves stored orb assets in both orb modes, and imports/re-exports nested widget bundles with their shared resources. Verified by round-tripping a fixture and comparing all object IDs and selected assets byte-for-byte. The original portable fixture also passed. A Windows/Linux runtime import of the new export remains unverified.

- Editor magnetism shows cyan lines at the actual snap targets during moves, clearing them on release or when the drag no longer snaps. The native editor self-test passed. Live guide visibility still needs a visual pass.
- Cover and custom gradients pulse their saturation at fixed brightness and use the Windows phase rate of 0.22. The custom editor exposes gradient stops with no separate solid-color setting. A deterministic pixel probe verified increased saturation with stable luminance and palette movement.

- Lyrics use wider row spacing and a slightly smaller automatic type size. Newly added layers default to the supplied screenshot's centered 42.8% × 28.6% frame. Existing saved geometry remains intact. The native build and Kaito smoke test passed; live visual comparison is pending.
