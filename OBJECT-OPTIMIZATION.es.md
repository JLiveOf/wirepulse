# Optimización de objetos en WirePulse 5.3.0

## Evidencia del equipo Windows

El diseño tiene 13 objetos: seis imágenes (cinco JPEG y un GIF), un fondo con recurso MP4, un orbe, dos espectros, una tarjeta, un reloj y letras. No hay widgets ni referencias de imagen duplicadas en este diseño. Las dimensiones de las fotos son 1536 × 2731 (dos), 1537 × 2049, 960 × 1280 y 736 × 650. En BGRA de 32 bits equivalen a unos 50,5 MiB sin contar mipmaps ni copias. El GIF mide 320 × 240 y ffprobe leyó 86 fotogramas. Es un inventario del recurso, no una medición de la frecuencia con que WirePulse lo presenta. Se preservó el diseño original mediante copia y comparación de hash.

Las pruebas autorizadas de la 004 mostraron ~15 cambios visibles por segundo con el diseño completo, ~111 al retirar solo los objetos de imagen y ~162 con el fondo y el orbe. Retirar solo los espectros o las letras dio ~16–17. Las comparaciones miden cambios DXGI en la misma región del orbe. El ensayo no mide tiempos de render individuales ni atribuye todo el coste de las imágenes al GIF. Véase [la investigación de cadencia](PERFORMANCE-INVESTIGATION.es.md).

## Cambios de este checkpoint

- **Fotos estáticas, Windows y Linux.** ImageFrames conserva el SKImage de origen a resolución completa y solicita una textura persistente con mipmaps dentro del contexto de Skia que la usa. AssetVisual conserva los filtros lineales, colores, opacidad y composición existentes. El presupuesto estimado de texturas retenidas es 192 MiB por proceso. Si falta contexto GPU, falla la conversión o se alcanza el presupuesto, se usa la representación original. Se libera la referencia al cambiar de contexto o eliminar el objeto.
- **GIF, Windows y Linux.** Se conserva la decodificación secuencial en trabajadores, con cachés de 128 MiB por imagen y 384 MiB globales. La disponibilidad de nuevos fotogramas se agrupa en una invalidación pendiente por objeto. No se altera el reloj, las duraciones, la disposición, la resolución ni la selección del fotograma.
- **GIF, macOS.** TimedImageView añade una caché compartida de fotogramas ImageIO de resolución original, con coste objetivo de 96 MiB y hasta 512 entradas. El archivo, su tamaño y su fecha identifican la versión del recurso. Cada vista conserva su reloj y temporizador. Las vistas siguen mostrando el NSImage del fotograma; la caché retiene cuadros decodificados, no copias de una textura Metal.
- **Diagnóstico.** El estado local registra cantidades por tipo, objetos visibles, bytes reservados de la caché GIF y estimación de texturas estáticas retenidas. WinUI muestra esos datos en Estadísticas técnicas. La cifra de texturas no representa la VRAM medida ni el coste total del proceso.

## Otras rutas auditadas

| Objetos | Ruta y resultado |
| --- | --- |
| Fondos y vídeo | MediaBackground y BackdropMedia conservan decodificadores independientes. La intervención más eficaz de la 004 mantuvo el fondo. No se modificaron sus límites ni su cadencia. |
| Orbe, espectros y pulso | SceneLayer y NativeDrawers conservan el orden y las fuentes DSP. Con el fondo y el orbe se observaron ~162 cambios visibles por segundo en la 004. No se modificaron los shaders ni la respuesta al audio. |
| Tarjeta, portada, letras y texto | WallpaperView y LyricsVisual conservan el reloj y sus invalidaciones. Retirar solo las letras tuvo un efecto reducido en el escenario medido. No se aisló todavía el coste de tarjeta o texto. |
| Widgets y capas | No había widgets en el diseño. Se conservó su ejecución y el orden de mezcla de la escena. El coste individual de widgets y las pruebas de grandes cantidades quedan pendientes. |
| Recursos repetidos | La caché ImageIO puede compartir cuadros idénticos entre vistas de macOS. La textura de Skia es por objeto y contexto. Queda pendiente compartir imágenes y GIF entre instancias independientes de Skia y comprobar varios monitores. |

## Validación pendiente

El cambio de resolución de la propuesta inicial se retiró antes de publicar. No se hicieron pruebas funcionales de la 005 ni se ejecutó GitHub Actions. No se ha medido la mejora de la nueva caché ni verificado su equivalencia píxel a píxel. Para aprobarla, repetir la captura de la misma región sobre el diseño original, comparar imágenes con recursos y posiciones iguales, y revisar el coste de carga inicial y el consumo de RAM/VRAM durante sesiones largas. Probar por separado 1, 5, 10 y 20 GIF, mezclas de GIF repetidos y distintos, cambio de DPI, reutilización en varios monitores y cierre del editor. La compilación macOS, la ejecución Intel/Catalina y las pruebas de Linux en sesiones X11/Wayland quedan pendientes.

## Validación de la 005 autorizada en el equipo Windows

Se compararon la 004 (`2a5ea7c`) y la 005 (`1b1d987`) con el diseño completo de 13 objetos y Direct3D 11. Cada proceso usó un archivo de estado independiente y se verificó la identidad de ambos. El diseño original mantuvo el mismo SHA-256. Tras la comparación se volvió a iniciar la 005.

| Métrica | Experimental 004 | Experimental 005 |
| --- | ---: | ---: |
| Cambios visibles/s en la región DXGI de 200 × 190 del orbe, 7 s | 30,7 | 105,8 |
| Última lectura del contador de dibujo | 30,2 | 120,2 |
| Última lectura del reloj de escena | 164,0 | 165,0 |
| Intentos sin textura libre desde el inicio de la sonda | 2465 de 3057 | 875 de 3081 |
| Periodo mediano del GIF medido con hashes recurrentes | 1,721 s | 1,721 s |

La tasa de cambios DXGI se refiere a los píxeles de la región capturada en la salida del monitor. No equivale al refresco físico ni a la cadencia de todos los objetos. La comparación emparejada registró 740 cambios frente a 215 en 6,994 s, aproximadamente 3,44×.

**Fotos.** Con Ajustes cerrado se hicieron tres capturas por versión y se cotejaron cinco áreas, una por fotografía. Los 179.571 píxeles RGB comparados coincidieron exactamente, con diferencia máxima de 0 en cualquier canal. No se afirma una comparación de todos los píxeles de la escena ni de otras escalas de pantalla.

**GIF.** Se capturaron unos ocho segundos por versión sin incluir el cursor ni insertar fotogramas duplicados. Se encontraron 43 huellas de cuadro idénticas entre ambas versiones y el mismo periodo mediano del bucle. Hubo más cambios visibles en la 005 (27,6/s frente a 24,8/s), con diferencias de qué cuadros coinciden con la captura. La prueba confirma el periodo y los cuadros emparejados, no el cotejo exhaustivo de los 86 cuadros fuente.

Este resultado se obtuvo solamente en el Windows y el monitor indicados. Quedan pendientes otras configuraciones, los diseños con múltiples GIF y las sesiones prolongadas. Este informe local amplía el que se adjuntó al checkpoint, sin reemplazar los artefactos publicados.
