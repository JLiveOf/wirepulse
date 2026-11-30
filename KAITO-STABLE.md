# WirePulse 5 Kaito release validation

Target: `5.0.0`, tag `v5.0.0`. The tag was free at the initial audit. The published stable reference is `v4.5.1`. The integration starting point is `0991da4`, with additional macOS changes recovered from the working tree over SSH. See [the macOS audit](PARITY-KAITO.md) for historical findings.

| Area | Windows | Linux | macOS |
|---|---|---|---|
| UI and desktop integration | WinUI 3, Win32 desktop host, Skia and Direct3D/Direct2D paths. Live validation pending. | GTK companion and X11 desktop surface. Wayland-native desktop surface missing. | SwiftUI/AppKit and Metal. Prior captures surfaced clipping, with current fixes pending a live retest. |
| Scene and layouts | Shared desktop model. Updated cross-platform round trip pending. | Shared desktop model. Real X11 and Wayland validation pending. | Native editor and layout codec. Imported fixes cover snapping, flips, asset preservation and viewport geometry. |
| Media, lyrics and gradients | Reference for Kaito controls. Real playback comparison pending. | Shared rendering, Linux provider integration. Playback comparison pending. | Imported fixes for labels, lyric spacing and artwork blending. Custom gradient brightness now uses the scene property. |
| Pulse and spectrum | Restored the 4.5.1 bass-driven orb and onset decay in Skia and native rendering. Added regression checks for onset behavior and FFT. CI result pending. | Shares the restored desktop DSP and rendering. CI and real playback comparison pending. | Restored bass-driven orb. SSH build passed scene and FFT checks at 44.1, 48, 96 and 192 kHz, including silence, isolated stereo and antiphase. Cross-platform numerical comparison remains pending. |
| Performance and distribution | Installer and portable ZIP in CI. Hardware measurements pending. | Tarball and Debian package in CI. Hardware measurements pending. | Apple Silicon ZIP in CI. DMG, Intel feasibility, signing and notarization pending. |

Baseline validation is running in [GitHub Actions](https://github.com/JLiveOf/wirepulse/actions/runs/46500626606). The initial audit confirmed working SSH authentication and an Apple Silicon Mac with Swift and the macOS 26.5 SDK. No changes were made to the Mac working tree during capture of the patch.

The shared desktop self-test passed locally on Windows with .NET 10. The optimized FFT matched the independent reference within the regression tolerance at all four sample rates. NuGet reported no vulnerable packages for the checked project. The macOS GUI domain exists, but SSH screen capture returned “could not create image from display.” The CachyOS VM boots under QEMU. The Linux app still requires an X11 desktop surface.

Next: implement the native Wayland desktop path, finish deterministic 4.5.1 comparisons, capture matching scenes across real sessions, verify distribution packages and review the release gate before tagging.
