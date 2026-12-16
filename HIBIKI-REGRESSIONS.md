# Regresiones y recuperación · 001–002

## 002 · Verificación

Windows superó 300 comparaciones de fotograma, equivalencia temporal a 60/75/165/240 Hz, 15 GIF concurrentes, cinco ciclos de liberación de presupuesto, duplicados y autoprueba. M1 superó reproducción y pausa independientes, liberación de la vista original, autopruebas generales y Kaito. ZIP de ambas plataformas comprobados con legal-check, en Mac con signed002.cdx.json posterior a la firma ad hoc. Pendiente revisión manual de derechos y SDK antes de distribuir.

Para volver, cerrar 002 y abrir la versión anterior conservada. Si hace falta recuperar datos, seguir las precauciones de 001 usando %LOCALAPPDATA%/WirePulseBackups/Hibiki002/Data o ~/hib001/backup002/Data. Se verificaron los archivos instalados de Windows frente al SBOM y la firma del bundle instalado de Mac.


- Windows x64, comprobación local en el ejecutable instalado con `--self-test` correcta. Banco Performance en ambas revisiones con lotes Skia, cambio de resolución 0,5–1,5 y FFT estéreo en contrafase a 44,1/48/96/192 kHz, error máximo observado 7,08 × 10⁻¹⁶.
- Mac ARM64, `--self-test` en la copia instalada y `--kaito-self-test` en el paquete correctos (silencio, fase, DC, Nyquist, tiempos LRC, splash y oclusión). Firma local ad hoc comprobada con codesign --verify --deep --strict. Se conservan Spout2 y Syphon en sus plataformas.
- scripts/legal-check.py pasó en los ZIP de Windows y Mac. El primer cotejo macOS usó la huella firmada de Kaito y falló. Se regeneró signed.cdx.json a partir del bundle firmado y se repitió con WIREPULSE_MACOS_SIGNED_SBOM. Pendientes derechos de terceros, muestras, SDK, WebView2 y permisos de instaladores. El EXE Inno se compiló pero se instaló la carpeta portable para no alterar el registro de Kaito.
- No se ejecutó una segunda instancia de escritorio. Pendiente prueba humana de inicio normal, audio y silencio, arrastre y selección exclusiva, editor con música, letras, OBS, monitores, imágenes, vídeo, consumo prolongado y recuperación completa. Esperar mismos diseños, respuesta y orientación que Kaito. No hay certificación de ausencia de fugas.

## Recuperación

Cerrar desde Salir antes de alternar. Windows conserva la aplicación original en `%LOCALAPPDATA%/Programs/WirePulse` y la copia en `%LOCALAPPDATA%/WirePulseBackups/Hibiki001/Kaito`. Abrir la original para volver. Si se alteraron preferencias, con ambas cerradas, guardar primero el perfil actual y restaurar diseños, recursos y preferencias de `Data` del respaldo en `%APPDATA%/WirePulse`. Se excluyeron caché del navegador, estado vivo y marcador de sesión. Se cotejaron las huellas de DLL, ajustes y bienvenida.

Mac conserva /Applications/WirePulse.app y ~/hib001/backup/Kaito.app. Abrir la original para volver. Si es necesario, preservar los datos recientes y recuperar los diseños y ajustes de ~/hib001/backup/Data en ~/Library/Application Support/WirePulse con las aplicaciones cerradas. No restaurar active-session.json ni status.json. Importar Preferences.plist en dev.wirepulse.macos solo si se exportó. Se verificaron firma del respaldo y binario idéntico con cmp.

## Señales a vigilar

La tasa del bucle completo bajó en las tres escenas medidas. En estrellas el dibujo medio se mantuvo en 4,93 ms y el p99 pasó de 6,91 a 7,81 ms. También varió la cola de latencia en controles sin cambios, incluido el arrastre. Cuatro pasadas por versión no permiten aislar el origen. Repetir con trazas de presentación y carga controlada antes de atribuir una regresión o una mejora global.
