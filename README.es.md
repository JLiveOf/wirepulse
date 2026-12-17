# WirePulse, Dale marcha a tu fondo de escritorio

[English](README.md)

Un fondo reactivo al audio para **Windows, macOS y Linux Mint / Cinnamon X11**.

- Mueve, redimensiona, gira y ordena objetos en el editor de escritorio.
- Añade orbes, visualizadores, relojes, textos animados, imágenes, GIF y widgets HTML.
- Personaliza colores y gradientes; importa y exporta diseños entre sistemas.
- Muestra canción y portada de reproductores compatibles, incluido Cider.
- Usa diseños compartidos o independientes en varias pantallas.
- Busca actualizaciones de GitHub mediante canales estable y beta.

> **El desarrollo de Linux queda en pausa hasta nuevo aviso.** Actualmente no hay una máquina Linux disponible para realizar pruebas. Los paquetes existentes siguen disponibles en [WirePulse 5.3.7](https://github.com/JLiveOf/wirepulse/releases/tag/v5.3.7).

## Sobre el uso de la inteligencia artificial

Como creador de WirePulse, considero importante ser transparente respecto al papel que desempeña la inteligencia artificial en el desarrollo del proyecto.

Al no disponer de formación en programación, utilizo la IA exclusivamente como herramienta de asistencia para programar la aplicación, automatizar tareas y resolver problemas técnicos.

La dirección creativa, el concepto, la identidad visual y las decisiones sobre el futuro de WirePulse son personales.

**Autoría artística y musical**

- Toda la música original ha sido compuesta por mí, a excepción del efecto sonoro de apagado de televisión.
- Todo el arte original ha sido dibujado digitalmente por mí, a excepción del icono de WirePulse.

Mi intención no es sustituir mi creatividad mediante la inteligencia artificial, sino utilizarla como una herramienta que me permita superar mis limitaciones técnicas y materializar mis propias ideas.

WirePulse es un proyecto gratuito que desarrollo principalmente para mi disfrute personal. Yo mismo lo defino como «el fondo de pantalla de mis sueños».

Soy consciente de que el uso de la inteligencia artificial puede generar opiniones negativas y rechazo. Sin embargo, esto no hará que abandone el proyecto, ya que su principal usuario soy yo mismo y disfruto trabajando en él.

A pesar de su carácter personal, WirePulse está abierto a la comunidad. Las sugerencias, nuevas ideas y críticas constructivas siempre serán bienvenidas.

**La inteligencia artificial me ayuda a construir WirePulse, pero su identidad creativa nace de mí.**

## Descargar

**[Descargar la última versión](https://github.com/JLiveOf/wirepulse/releases/latest)**

| Sistema | Paquete |
| --- | --- |
| Windows 10/11 x64 | `win-x64-Setup.exe` o `.zip` portátil |
| macOS 14.2+, Apple silicon | `macOS-arm64.zip` — mueve la app a Aplicaciones |
| Linux Mint / Cinnamon **X11**, x64 | `.deb` o `linux-x64.tar.gz` portátil |

Linux usa controles nativos GTK 3; el `.deb` instala sus dependencias. La versión portátil necesita también `python3-gi`, `python3-gi-cairo`, `gir1.2-gtk-3.0` y `librsvg2-common`. Los fondos de vídeo en Linux necesitan FFmpeg. El audio y las portadas pueden solicitar permisos del sistema. La app de macOS lleva firma ad hoc y no está notarizada; Windows no lleva firma comercial.

## Editar el escritorio

Abre WirePulse desde la bandeja o barra de menús → **Editar escritorio**. Añade objetos, arrástralos y guarda. Las propiedades de cada objeto incluyen formato de texto, animación y gradientes.

https://github.com/user-attachments/assets/586ff496-34da-49b2-820b-7a625c7f0e12

En Ajustes → **Inicio** están el idioma, el inicio de sesión y las actualizaciones. El idioma se aplica al reiniciar. El canal beta incluye las prereleases de GitHub. La app pregunta antes de descargar y recuerda la versión omitida o la decisión de no volver a preguntar. Las actualizaciones `.deb` de Linux abren el instalador de paquetes del sistema.

## Compilar

[Windows / Linux](desktop/README.es.md) · [macOS](macos/README.es.md) · [Comunicar un fallo](https://github.com/JLiveOf/wirepulse/issues)
