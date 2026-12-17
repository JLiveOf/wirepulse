# WirePulse, Make your wallpaper groovy

[Español](README.es.md)

An audio-reactive wallpaper for **Windows, macOS and Linux Mint / Cinnamon X11**.

- Move, resize, rotate and layer objects in the desktop editor.
- Add orbs, visualizers, clocks, animated text, images, GIFs and HTML widgets.
- Customize colors and gradients; import and export layouts across systems.
- Show music metadata and artwork from supported players, including Cider.
- Use shared or independent layouts on multiple displays.
- Check GitHub for updates, with stable and beta channels.

> **Linux development is paused until further notice.** The project currently has no Linux machine available for testing. The existing Linux packages remain available in [WirePulse 5.3.7](https://github.com/JLiveOf/wirepulse/releases/tag/v5.3.7).

## About the use of artificial intelligence

As the creator of WirePulse, I believe it is important to be transparent about the role artificial intelligence plays in the development of this project.

Since I have no formal programming education, I use AI exclusively as an assistance tool for programming the application, automating tasks, and solving technical problems.

The creative direction, concept, visual identity, and decisions regarding the future of WirePulse are my own.

**Artistic and musical authorship**

- All original music was composed by me, with the exception of the television power-off sound effect.
- All original artwork was digitally drawn by me, with the exception of the WirePulse application icon.

My intention is not to replace my creativity with artificial intelligence, but rather to use it as a tool that allows me to overcome my technical limitations and bring my own ideas to life.

WirePulse is a free project that I develop primarily for my own personal enjoyment. I like to call it “the wallpaper of my dreams.”

I understand that the use of artificial intelligence may attract criticism and negative opinions. However, that will not make me abandon the project. After all, I am WirePulse's primary user, and I genuinely enjoy working on it.

Despite being a personal project, WirePulse is open to the community. Suggestions, new ideas, and constructive criticism are always welcome.

**Artificial intelligence helps me build WirePulse, but its creative identity comes from me.**

## Download

**[Get the latest release](https://github.com/JLiveOf/wirepulse/releases/latest)**

| System | Package |
| --- | --- |
| Windows 10/11 x64 | `win-x64-Setup.exe` or portable `.zip` |
| macOS 14.2+, Apple silicon | `macOS-arm64.zip` — move the app to Applications |
| Linux Mint / Cinnamon **X11**, x64 | `.deb` or portable `linux-x64.tar.gz` |

Linux uses native GTK 3 controls; the `.deb` installs their dependencies. Portable users also need `python3-gi`, `python3-gi-cairo`, `gir1.2-gtk-3.0` and `librsvg2-common`. Linux video backgrounds require FFmpeg. Audio and artwork may require system permissions. macOS builds are ad-hoc signed, not notarized; Windows builds are unsigned.

## Edit your desktop

Open WirePulse from the tray or menu bar → **Edit desktop**. Add objects, drag them into place and save. Text formatting, animation and gradients are in each object's properties.

https://github.com/user-attachments/assets/586ff496-34da-49b2-820b-7a625c7f0e12

Settings → **Startup** contains language, login startup and update preferences. Language changes require a restart. Beta includes GitHub prereleases. Updates ask before downloading; skipping one version or disabling future prompts is remembered. Linux `.deb` updates open the system package installer.

## Build

[Windows / Linux](desktop/README.md) · [macOS](macos/README.md) · [Report a bug](https://github.com/JLiveOf/wirepulse/issues)
