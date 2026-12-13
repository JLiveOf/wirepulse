# Vídeo en Kaito · Video playback

Windows uses Media Foundation. For MOV, optionally set WIREPULSE_FFMPEG_DIR to a trusted local fixed-drive directory containing independently obtained ffmpeg.exe and ffprobe.exe, then restart. Linux uses system FFmpeg. macOS uses AVFoundation. Codec support varies. This candidate ships no Gyan decoder.

Windows utiliza Media Foundation. Para MOV se puede indicar en WIREPULSE_FFMPEG_DIR un directorio local de confianza en disco fijo con ambos ejecutables instalados por separado y reiniciar la aplicación. Linux requiere FFmpeg del sistema y macOS utiliza AVFoundation. La compatibilidad depende de los códecs. No se descargan ejecutables. Revisar por separado cualquier carpeta VideoDecoder residual de una actualización anterior.

## Registro histórico y aviso provisional de descarga

Los ZIP Windows marcados con CRC en docs/legal/releases.csv contienen ambos programas. No se acredita todavía acceso al código correspondiente completo. Se recomienda suspender su distribución y la de los instaladores derivados hasta subsanarlo. Preservar copias y evidencias. No confundir CRC con prueba criptográfica. Comprobados 65 índices de ZIP entre 70 versiones, 25 positivos. Los demás paquetes requieren extracción independiente. El script entró en a72f496 y cambió de origen en 04c8a31. Revisar también artefactos de v5.2.9 aunque no haya coincidencia en el índice.

ZIP 5.3.4 y copia instalada coinciden para los dos ejecutables. SHA-256

* ffmpeg.exe ed8f66cb877087a96f5bbb40a2944f0e764f2ad8870d5cb647360d912e62bc07
* ffprobe.exe df0199f606faa88e9ad192732a7c3987acfb647663534c297772e17730611a08
* Archivo Gyan de referencia B9BBBB3ACECE000CBEEC994F856649354E52C773807841E78908374B24D658FD

~~~text
ffmpeg version 9.1-essentials_build-www.gyan.dev Copyright (c) 2000-2026 the FFmpeg developers
built with gcc 16.2.0 (Rev6, Built by MSYS2 project)
configuration: --enable-gpl --enable-version3 --enable-static --disable-w32threads --disable-autodetect --enable-cairo --enable-fontconfig --enable-iconv --enable-gnutls --enable-libxml2 --enable-gmp --enable-bzlib --enable-lzma --enable-zlib --enable-libcurl --enable-libsrt --enable-libssh --enable-libzmq --enable-avisynth --enable-sdl2 --enable-vapoursynth --enable-libwebp --enable-libx264 --enable-libx265 --enable-libxvid --enable-libaom --enable-libopenjpeg --enable-libvpx --enable-mediafoundation --enable-libass --enable-libfreetype --enable-libfribidi --enable-libharfbuzz --enable-libvidstab --enable-libvmaf --enable-libzimg --enable-amf --enable-cuda-llvm --enable-cuvid --enable-dxva2 --enable-d3d11va --enable-d3d12va --enable-ffnvcodec --enable-libvpl --enable-nvdec --enable-nvenc --enable-vaapi --enable-openal --enable-libgme --enable-libopenmpt --enable-libopencore-amrwb --enable-libmp3lame --enable-libtheora --enable-libvo-amrwbenc --enable-libgsm --enable-libopencore-amrnb --enable-libopus --enable-libspeex --enable-libvorbis --enable-librubberband
~~~

[Gyan](https://www.gyan.dev/ffmpeg/builds/) identifica GPLv3. La configuración estática habilita GPL y versión 3, incluidas bibliotecas como x264 y x265. No figura enable-nonfree. Las opciones no acreditan revisiones, parches, licencias de cada biblioteca, patentes ni ausencia de componentes restringidos. La etiqueta n9.1 apunta a 74e4393595cf2b5857f0da925c4e0dd74ea306e5. No está acreditada como revisión efectiva del distribuidor.

### Subsanación por cada huella

1. Solicitar a Gyan fuentes exactas de FFmpeg y dependencias incluidas, revisiones, parches, avisos y recetas de compilación e instalación. Identificar excepciones de bibliotecas de sistema y reproducir en entorno limpio. Verificar contra cada binario y documentar diferencias.
2. Conforme a [GPLv3 §§1, 5, 6d y 8](https://www.gnu.org/licenses/gpl-3.0.html), preparar archivo completo por huella y manifiesto con hashes de fuentes y ejecutables. Ofrecer acceso equivalente gratuito junto a cada descarga, mantenerlo mientras se distribuya y comprobar descarga anónima. Texto para completar antes de reactivar «FFmpeg y ffprobe GPLv3 · Fuentes correspondientes, dependencias, parches e instrucciones de compilación [enlace verificado por huella]». Licencia y README solos no prueban cumplimiento. No publicar enlaces ficticios. Consultar subsanación con titulares y abogado incluso si se retiran paquetes.
3. Los procesos intercambian argumentos, datos de vídeo y salida estándar, sin enlace directo de WirePulse con libav. Revisar agregación frente a obra combinada antes de inferir obligaciones para el código propio. Para futuras compilaciones propias fijar fuentes y scripts, evaluar una variante LGPL sin GPL ni nonfree, revisar licencias transitivas y requisitos de reenlace si se usan bibliotecas. [Guía de FFmpeg](https://ffmpeg.org/legal.html). No sustituye las fuentes históricas.
