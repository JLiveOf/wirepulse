# Rendimiento, método de prueba y límites

## Correcciones de 2.2

La versión 2.1 tenía dos límites independientes: la app usaba un temporizador de interfaz a 120 Hz y un máximo manual de 120 FPS; Avalonia 11.3.12, además, inicializaba el reloj de Win32 a 60 Hz. El nuevo código usa solicitudes de fotograma del sistema y Avalonia 12.1.6, que ajusta su reloj de Windows a la frecuencia máxima de las pantallas. Un contador de plazos mantiene la fracción sobrante cuando el objetivo no divide la frecuencia del reloj. Por ejemplo, limitar a 60 desde 165 Hz no debe convertir el resultado en 55 FPS.

Cada pantalla tiene su propio contador y objetivo. En Windows la frecuencia se consulta al monitor que contiene su rectángulo físico; en X11 se consulta el modo activo de xrandr. El objetivo no garantiza la presentación de todos los fotogramas: depende del hardware, controladores, compositor y carga del sistema.

El orbe/LED se dibuja mediante una operación Skia en el hilo de renderizado. Se reutilizan vértices, conexiones, pinturas, clips y caminos. En GPU se envían lotes de segmentos visibles; el fallback por CPU reutiliza caminos. Fondo y tarjeta tienen capas propias; el texto de la tarjeta se conserva y su progreso se actualiza cuatro veces por segundo. Las portadas se decodifican a 512 píxeles y se reutilizan; el audio usa una FFT compleja para recuperar la potencia de dos canales reales independientes.

La malla tiene un único vértice en cada polo y una envolvente suave de deformación. Las pruebas comprueban que no aparecen aristas polares de longitud cero y que el sonido no separa los polos para crear agujas.

## Perfiles

- **Automático:** conserva el aspecto inicial y reduce gradualmente la densidad y el resplandor cuando aumenta el coste de dibujo o faltan FPS.
- **Calidad:** respeta la densidad y el resplandor elegidos, sin adaptación.
- **Ligero:** malla de hasta 24 divisiones, sin resplandor, hasta 60 FPS. Es el punto de partida para equipos antiguos o sin aceleración gráfica.

Windows puede suspender el dibujo de cada pantalla mientras una aplicación ocupa toda su superficie. Se configura por pantalla. La lectura de audio y los metadatos siguen disponibles para reanudar el fondo.

## Comparación reproducible

Desde `desktop/`:

```
dotnet run --project tests/Performance -c Release -- test-results/performance.json
dotnet run --project tests/UiTests -c Release
dotnet run -c Release -f net10.0 -- --self-test
```

El benchmark conserva el dibujo anterior en `tests/Performance/LegacyWallpaperView.cs` y la FFT anterior en `LegacySpectrum.cs`. Ambos renderizadores se ejecutan en el mismo proceso con el mismo framework y rasterización **por CPU**, sin GPU. Se usan 12 fotogramas de calentamiento y 80 medidos por caso, una pose fija y audio sintético fresco antes de cada dibujo. El coste de generar/analizar ese audio se excluye del tiempo del renderizador y se mide por separado. Los JSON y una imagen de referencia quedan disponibles como artefactos de GitHub Actions en Windows y Linux.

Medición local orientativa en macOS arm64; son costes de dibujo offscreen, **no FPS de una RTX 3050 ni de un PC de 2012**:

| Caso | Dibujo anterior | Calidad nueva | Ligero nuevo |
| --- | ---: | ---: | ---: |
| 1920×1080, esquina | 5,79 ms | 4,92 ms | 1,23 ms |
| 1440×900, esquina | 3,97 ms | 3,81 ms | 0,75 ms |
| 3840×2160, esquina | 10,38 ms | 10,53 ms | 3,73 ms |
| 1920×1080, orbe centrado | 19,94 ms | 19,56 ms | 1,72 ms |

El perfil Calidad no mejora todos los casos por CPU; a 4K el coste es prácticamente igual dentro de la variación de la prueba. Ligero reduce mucho más la carga al modificar explícitamente el detalle y el resplandor. Las asignaciones administradas del benchmark bajan de unos 218–220 KB a unos 16–19 KB por fotograma. El coste del texto está incluido; el programa en vivo conserva esa capa entre actualizaciones.

A 48 kHz, el análisis pasa aproximadamente de 24,2 a 10,6 ms por segundo de audio. Se comparan dos FFT reales independientes con la recuperación estéreo empaquetada usando señal aleatoria a 44,1/48/96/192 kHz; la diferencia máxima observada entre bandas es inferior a 7×10⁻¹⁴. Se mantienen las pruebas de contrafase, DC, Nyquist, silencio y cobertura de frecuencias.

## Diagnóstico en el equipo real

Ajustes → Audio y Rendimiento muestra los FPS de dibujo, objetivo, tiempo medio del orbe/LED y si Skia está usando GPU o CPU. `status.json` añade frecuencia y perfil por pantalla, suspensión, CPU y memoria del proceso. Los FPS se cuentan al ejecutar el dibujo; no son una medición del fotograma finalmente presentado por DWM.

La validación automática incluye el programa con Cinnamon/Nemo y captura real de un monitor PulseAudio, además de compilación/pruebas en Windows y macOS. Para confirmar 165 Hz se necesita medirlo en un equipo con esa pantalla. No se garantiza fluidez universal en cualquier ordenador de 2012; el sistema operativo, GPU, resolución y controladores también deben ser compatibles.


## Medición adicional en Windows CI (CPU, sin RTX física)

En el ejecutor de Windows, 1080p pasó de 8,86 ms/fotograma a 7,91 ms en Calidad y 1,67 ms en Ligero. Las asignaciones bajaron de 222.758 a 17.370 bytes por fotograma en Calidad. La FFT a 48 kHz pasó de 21,21 a 10,98 ms por segundo de audio. Los valores dependen del ejecutor y no equivalen a un i5-12400F/RTX 3050.

También se prueba la firma binaria de la operación de líneas de Skia y que los puntos fuera de la porción enviada no se dibujan, incluso en CI sin GPU física. Las nuevas aperturas de la app reutilizan la instancia existente y sus ajustes; hay pruebas entre procesos para excluir capturas/renderizadores duplicados y comprobar recuperación tras un cierre inesperado.


## Fondo y reloj (2.4)

El banco de pruebas conserva los tres casos anteriores con los elementos nuevos desactivados y añade `stars` y `mesh` a 1080p con el reloj visible. El fondo reutiliza caminos y búferes; el reloj se invalida a 1 Hz y conserva el texto formateado. Ligero limita las estrellas a 80 y la separación mínima de la malla a 120 px. El análisis de tempo se comparte entre pantallas y se actualiza dos veces por segundo, con una ventana de ocho segundos.

En la prueba local por CPU de macOS/Skia, la escena 1080p de referencia midió 4,90 ms por cuadro; con estrellas 4,76 ms, y con malla 4,94 ms. La variación entre pasadas impide interpretar diferencias pequeñas como una mejora. Estos valores no son una medición de la RTX 3050 ni garantizan una frecuencia de refresco física.


## Selección de motor en Windows (2.5)

El selector cambia `Win32PlatformOptions.RenderingMode` antes de inicializar Avalonia. DirectX 11 corresponde a ANGLE EGL; Vulkan usa el backend nativo; OpenGL usa WGL; CPU fuerza Software. La preferencia se guarda globalmente y requiere reinicio. No modifica el perfil de calidad ni la configuración de cada monitor.

El nombre activo procede del contexto de plataforma y de `GRContext.Backend`, leídos bajo un préstamo de la API gráfica en el primer dibujo. Para ANGLE/WGL se consulta `GL_RENDERER` dentro de ese contexto. Así se puede distinguir la selección pedida de su alternativa y reconocer un controlador WARP por su descripción, sin llamarlo RTX u otra GPU por suposición. `status.json` incluye `rendererRequested` y `rendererActive`.

La CI de Windows abre una ventana nativa con cada selección, exige fotogramas dibujados y verifica que el motor activo pertenezca al orden de alternativas. La prueba por CPU debe permanecer en CPU. Los informes de `windows-renderers` registran las alternativas efectivamente utilizadas. Estas pruebas no certifican Vulkan con una RTX 3050 física ni una mejora de FPS; el corredor puede carecer de un controlador Vulkan y usar una alternativa.


## Presentación compatible en el escritorio moderno (2.5.1)

La prueba inicial de 2.5 abría una ventana normal; no certificaba que su imagen se viese después de integrarla bajo los iconos de Explorer. La nueva regresión utiliza el escritorio real de una cuenta desechable de Windows CI y comprueba píxeles de la captura, además del recuento de dibujos. Una ventana directa sin el presentador debe permanecer invisible en ese escenario; la presentación compatible debe mostrar la imagen.

En el escritorio elevado, CPU y WGL mantienen sus contextos y sus DC originales, sin forzarles `WS_EX_LAYERED`. Una ventana nativa independiente sin `CS_OWNDC` presenta los fotogramas completos mediante una capa opaca y blits redirigidos. El ejecutable declara compatibilidad con Windows 8/8.1/10/11, necesaria para las capas hijas. El fondo incluye tarjeta, portada y reloj porque se captura después de dibujar toda la escena.

Los búferes se reutilizan y las presentaciones se agrupan para no acumular tareas si el escritorio va más lento. La copia adicional tiene un coste, especialmente en OpenGL por la lectura GPU→CPU: es una ruta de compatibilidad, sin promesa de superar Vulkan. Vulkan y DirectX 11 conservan su presentación directa. El diagnóstico `presentation` registra el modo, los fotogramas presentados, el tiempo de copia y cualquier error.

### Editor de macOS · mantenimiento Kaito (12 de diciembre de 2026)

MacBook Air M1, macOS 27.2.1, escritorio lógico de 1440 × 900. Dos aperturas por proceso con compilaciones instrumentadas optimizadas de la base 5.3.2 y del cambio local. Se inició el editor desde la aplicación, se seleccionaron orbe, reloj y tarjeta por modelo y se canceló sin guardar. El trabajo inicial de SwiftUI se pospone hasta terminar o interrumpir la transición de 280 ms. La enumeración de fuentes queda en una vista separada.

- Entrada en openEditor hasta el primer callback de animación en ms, antes 214 y 170, después 34 y 44. Último callback a los 457 y 428 ms frente a 306 y 313 ms. Intervalo medio de 18,7 y 18,5 ms frente a 18,1 y 18,0 ms.
- Desde el cambio de selección hasta la entrada en draw, 65–169 ms frente a 0,17–0,47 ms. El dibujo inmediato precede al inspector. La primera tarea en cola tras agregar los controles se ejecutó a los 460 y 405 ms desde la apertura. Queda latencia tras la transición.
- 18 muestras por proceso, CPU media 48,0 % y 50,2 %, RSS máximo observado 208 y 175 MiB. Dos ejecuciones cortas no demuestran una tendencia de consumo. No se midieron GPU, presentación física, interacción táctil ni latencia del clic real. Captura propia del editor, sin sesión VNC autenticada.

### Transiciones con música y consumo · 12 de diciembre de 2026

El escritorio cubierto por el editor suspende las animaciones de letras, tarjeta y degradado del reloj. Se comparten hasta 24 diseños de texto. Metal conserva el último fotograma transparente de los espectros vacíos y sigue evaluando cada tick de audio. El editor de macOS anima la capa mediante Core Animation. En Windows, RequestAnimationFrame controla el zoom y se transforma el origen inferior del lienzo para conservar la trayectoria de AppKit.

En tres entradas con música en el M1, los intervalos entre callbacks se estabilizaron alrededor de 17 ms después del inicio. Persistieron intervalos iniciales de hasta 58 ms. No se midió la presentación física. La CPU de los ciclos de 14 s varió con el contenido musical, sin reducción concluyente entre las variantes. No se verificaron 165 FPS físicos en Windows.
