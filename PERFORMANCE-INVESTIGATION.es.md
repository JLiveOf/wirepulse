# Investigación de rendimiento de WirePulse 5.3.0 en Windows

## Resultado

En la experimental 003 se observó un objetivo de 165 FPS y unos 26–35 FPS de dibujo. Al usar un reloj Win32 independiente y conservar el compositor original, el proceso instalado registró 165,0–165,6 actualizaciones/s, pero solo 28,0–30,6 dibujos/s en tres lecturas de diagnóstico. La FFT publicó 241 muestras de espectro en unos cuatro segundos (aproximadamente 60/s). Esto localiza una pérdida posterior a la actualización de la escena. La etapa de presentación final de DWM todavía requiere una traza.

## Equipo y configuración observada

- Windows 11 Pro, compilación 26300. Intel Core i5-12400F, 12 procesadores lógicos, unos 15,8 GiB de RAM física visible.
- RTX 3050, 6.144 MiB de VRAM, controlador NVIDIA 616.92. Una lectura de NVIDIA indicó 31 °C, 772 MHz y 30 % de uso de GPU global. No se midió el uso GPU exclusivo de WirePulse.
- LG ULTRAGEAR, 1920 × 1080, objetivo derivado de 165 Hz. WMI informó 164 Hz en la GPU. El monitor PnP informa 96 DPI lógicos mediante WMI. Solo una superficie activa de WirePulse en la muestra. Existe además un controlador de pantalla virtual, sin modo activo informado.
- Plan Alto rendimiento. Perfil de WirePulse Calidad en la captura diagnóstica, sin suspensión. Direct3D 11 nativo, lotes GPU, textura compartida y Skia. El fondo es una ventana hija de Explorer con atributos de capa.
- WirePulse registró 6,0–6,8 % de CPU del equipo en la muestra de cuatro segundos; la memoria de trabajo de una captura próxima fue 535 MiB. No se detectaron procesos RTSS, MSI Afterburner ni FFmpeg en el sondeo puntual. No apareció una preferencia DXGI por aplicación en el registro consultado.
- Una consulta previa de solo lectura al Driver Settings API de NVIDIA no encontró perfil para WirePulse.exe ni valores globales explícitos para el límite activo, en segundo plano o en reposo. G-SYNC, VSync efectivo, preferencias del controlador y overlay no quedan descartados por esa consulta. No se alteró la configuración de Windows ni NVIDIA.

## Cadena y límites

| Etapa | Implementación | Evidencia |
| --- | --- | --- |
| PCM | AudioCapture y ProcessAudioCapture entregan muestras a Spectrum.Push | Captura a 44,1 kHz |
| Análisis | Spectrum.Push ejecuta Analyze aproximadamente cada sampleRate/60 muestras y Snapshot lee la última publicación | FFT 8192; unas 60 publicaciones/s. El código de dibujo no espera una publicación nueva |
| Escena | App.Schedule calcula el objetivo, FramePacer acumula plazos fraccionales y WallpaperView.Advance actualiza SceneLayer | La versión observada con reloj Win32 alcanzó 165 actualizaciones/s sin modificar audio |
| Solicitud de dibujo nativo | GpuContentControl.Queue coalescía solicitudes y llamaba a RequestCompositionUpdate; UpdateFrame aplicaba FrameBudget y comprobaba una sola textura | Existe una dependencia posterior al reloj de escena; la proporción exacta entre cola y texturas requiere los nuevos contadores |
| Textura y composición | NativeTexture.Begin verifica tarea anterior y adquiere el mutex sin bloquear; Present hace Flush y solicita UpdateWithKeyedMutexAsync. La textura se entrega a CompositionDrawingSurface | Se conserva el protocolo de claves. La confirmación de copia del compositor no acredita el escaneo de pantalla |
| Escritorio | DesktopHost.Windows y AttachWindowsSurface enlazan la ventana con Explorer. WindowsLayeredPresenter es la ruta de compatibilidad para OpenGL/CPU cuando corresponde | No se cambió la jerarquía ni el compositor. Cambiar de modo de composición durante la investigación hizo desaparecer el fondo y se revirtió |
| Métricas | RenderStatistics.Record mantiene media del tiempo medido y cadencia por ventana temporal. SceneLayer.Statistics elige un visualizador visible por número acumulado de dibujos | El contador original era de un visualizador, no de DWM. Los 0,12–0,14 ms corresponden al trabajo de CPU medido al enviar el dibujo y excluyen la espera anterior y el tiempo asíncrono posterior |

El tope explícito de 30 FPS encontrado en FfmpegVideoControl afecta al vídeo de esa ruta. No explica este caso: no se observó un proceso FFmpeg y el contador examinado pertenece al visualizador D3D11. Los otros límites explícitos son el objetivo configurado, el refresco del monitor y las reglas de perfil ligero, pausa y escritorio estático. El perfil Calidad y la ausencia de suspensión descartan esas reglas en la captura. El volumen de trabajo puntual no demuestra un límite de potencia de CPU o GPU. Una traza será necesaria para separar cualquier problema restante de DWM, sincronización entre monitores o controlador.

## Cambio experimental 004

- El reloj Win32 de alta resolución programa un trabajo de escritorio a la vez, sin espera activa y sin modificar la resolución global de temporizadores. Conserva el objetivo por monitor, los límites del usuario y la suspensión. Mantiene el reloj anterior como alternativa.
- Cuando el reloj Win32 impulsa un visualizador nativo del fondo, la preparación de dibujo se encola directamente en el dispatcher de render en lugar de esperar otro callback de composición. El compositor sigue recibiendo las mismas texturas compartidas.
- Se comprueban las dos texturas antes de saltar una entrega. Se mantienen los mutex, el límite de envíos y la protección contra trabajos concurrentes. El editor y los decodificadores mantienen sus colas anteriores.
- Estadísticas técnicas en WinUI separa actualización y dibujo, identifica los tiempos parciales de CPU y muestra contadores acumulados de solicitudes, ejecuciones y falta de textura. FPS realmente presentados y tiempo GPU figuran como no disponibles. El JSON local distingue además el reloj activo.

## Validación pendiente

La compilación observada antes de 004 ya contenía el reloj Win32 experimental. Las cifras de arriba son de esa instalación, no de la nueva corrección de la cola. La experimental 004 se compila y empaqueta antes de la revisión humana, sin pruebas funcionales ni Actions. Para la fase autorizada, comparar las diferencias de contadores por segundo, el FPS de dibujo y de presentación con ETW, y validar que se ve el fondo al abrir/cerrar Ajustes, al entrar en el editor, con pausa y en monitores de refresco distinto. Si PresentMon no atribuye la superficie compuesta al proceso, correlacionar DWM y DXGI mediante WPR/WPA o GPUView. Registrar una variable por comparación y conservar el diseño del usuario.

## Validación de la 004 autorizada en el equipo Windows

Se muestreó una región de 200 × 190 píxeles del orbe mediante Desktop Duplication (DXGI), sin cursor ni duplicación sintética. Se contaron cambios de hash entre imágenes consecutivas y se dividieron por la duración. El resultado representa cambios visibles en la región, no la tasa de escaneo físico ni el contador global de DWM. No se guardaron imágenes del escritorio.

| Escenario | Cadencia de dibujo | Cambios visibles/s |
| --- | ---: | ---: |
| Diseño completo, Direct3D 11 | ~30 FPS | ~15 |
| Mismo diseño, Skia con ANGLE | ~27 FPS | ~27 |
| Diseño completo excepto objetos de imagen, Direct3D 11 | ~128 FPS | ~111 |
| Diseño completo excepto espectros, Direct3D 11 | ~35 FPS | ~16 |
| Diseño completo excepto letras, Direct3D 11 | ~36 FPS | ~17 |
| Solo fondo y orbe, Direct3D 11 | ~163 FPS | ~162 |

El reloj de escena se mantuvo cerca de 165 FPS en las comparaciones. La prueba integrada en una ventana convencional con escena de referencia también dibujó ~163 FPS. En la escena completa, 9.497 de 11.819 solicitudes no encontraron una textura libre en la muestra inicial. El DWM informó una frecuencia nominal global de 164,95 Hz. La supresión aislada de los objetos de imagen es la intervención con mayor efecto medido. El diseño y las preferencias originales se restauraron y se verificó su hash.

Cinco de los seis recursos de imagen eran fotos JPEG, varias de alrededor de 3–4 megapíxeles. La escena también incluía un GIF de 320 × 240. El código pasaba imágenes completas a Skia incluso en elementos de unos cientos de píxeles. La experimental 005 prepara, en segundo plano, una copia de las fotos estáticas al tamaño físico del elemento. La copia se reutiliza hasta un cambio de tamaño, y los originales y el decodificador animado se conservan. Falta repetir con el mismo diseño completo y la misma región para cuantificar el efecto de la 005.
