# WirePulse · Third-party notices

These notices apply to their respective components. They grant no rights over unrelated WirePulse code, artwork or music. See ASSET-LICENSES.md for media and FFMPEG.md for external video tools and older releases.

Windows and Linux packages include ThirdPartyNotices/COMPONENTS.txt, upstream attribution and license files found in restored packages, including the Avalonia and Inter notices. Legal/inventory.csv records exact versions, project, direct reference, declared terms and upstream links. “payload” means at least one runtime filename matched, “manifest” means a dependency declaration only and “restore” includes build-only candidates. REVIEW, filename-only terms and missing copies require manual reconciliation. Legal/sbom.cdx.json also inventories staged files before final signing, excluding this documentation, notices and signature folders. It does not certify the licenses of embedded native code.

* Desktop renderer — Avalonia, Inter, SkiaSharp, HarfBuzz, .NET and platform runtimes. Check native Skia and font notices separately from wrapper licenses.
* Windows — WinUI settings use Windows App SDK. Check Windows redistributable terms for that SDK and WebView2 loader separately from the system browser runtime. Review NAudio, Vortice, ANGLE and packaged native libraries against the inventory. Inno Setup produces a distributed installer stub. Visual Studio, MakeAppx and SignTool are build tools.
* Linux — system GTK, PyGObject, WebKitGTK, audio tools, playerctl and FFmpeg are external requirements. See package metadata. dpkg-deb is a build tool.
* Apple Silicon — Swift compiler, SDK and disk image tools are build dependencies. AppKit, SwiftUI, Core Audio, Metal, WebKit, AVFoundation and FinderSync are system frameworks. The macOS CSV has no NuGet entries. See the file inventory for the application and extension.

Before distribution verify missing notices, bundled runtime components, fonts, embedded resources, source obligations and installer terms against the final artifacts. Trademarks belong to their respective owners. No sponsorship is implied.
