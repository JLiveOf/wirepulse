# Performance Lab · Hibiki

## Pendiente para la ronda de optimización · Neko Rain

El propietario observa caídas de FPS cuando hay muchas caras simultáneas. Aún sin medición controlada. Comparar Estrellas y Neko Rain a igual resolución, cadencia, opacidad y velocidad, con 10, 110, 200 y 400 partículas. Repetir con giro y degradado animado, registrar p50/p95 de CPU y GPU donde estén disponibles, fotogramas presentados y lotes de líneas en Windows y Metal. Conservar los trazos originales, densidad y calidad. El 005 no reduce el número de gatos.

## 001–002

## 002 · Multimedia

Ejecutar `python scripts/hibiki-media.py` en Windows o `python3 scripts/hibiki-media.py` en macOS. Usa Git local con la revisión de 001 disponible y el mismo banco para ambas versiones. Comparación de memoria privada en tres procesos por versión, con calentamiento, cuatro PNG opacos 3840×2160 de rutas distintas y cuatro duplicados. Mediana 253,27 → 126,45 MiB adicionales. Duplicados 0,00 MiB a precisión de dos decimales. Tras liberar las referencias quedaron 0,25–0,32 MiB de diferencia en 002. No mide memoria de GPU ni RAM global en uso normal.

En M1, mediana de 11 rondas de carga de 32 copias de dependent.gif ya abierto, 78,84 → 2,06 ms. Es una medición de inicialización con caché caliente. No demuestra una mejora general de FPS ni de tiempos de vídeo.


## Protocolo reproducible

Ejecutar desde la raíz con Python 3, Git y .NET 10 en Windows o Xcode en el Mac. Usar revisiones locales de confianza. Mantener resolución, perfil, escala, refresco, alimentación, canción, posición inicial, volumen y salidas constantes. No comparar cifras de equipos distintos. Repetir después de calentar el sistema.

- `python scripts/hibiki-stars.py 34e0ed3` y repetir añadiendo `--static`. En macOS usar python3. Compila las funciones de ambas revisiones, usa 400 puntos, 1920×1080, dirección 143°, paso 1/60 s, pausa cada 71 pasos, 2000 de calentamiento y 10000 muestras. Seis pasadas por versión alternadas ABBA. El modo estático reanuda movimiento durante los últimos 1000 pasos para verificar la fase. Una huella acumulada sobre los bits de todas las coordenadas debe coincidir entre versiones de un mismo sistema.
- `python scripts/hibiki-pair.py 34e0ed3` y repetir con `--reverse`. Exporta ambos árboles y aplica idéntico banco Avalonia/Skia sin pantalla. 12 fotogramas de calentamiento y 240 con render, FFT estéreo de referencia en el banco completo y señal sintética de 110 y 1000 Hz en la comparación. Los tiempos de dibujo excluyen alimentación de audio. La tasa del bucle sí incluye ese trabajo. CPU del proceso normalizada por procesadores lógicos, RSS puntual, asignaciones del hilo de dibujo. Apertura hasta primera rasterización del lienzo de texto 1000×600 y 100 movimientos de arrastre con rasterización. No mide la apertura de WinUI, SwiftUI ni la latencia hasta el monitor.
- `dotnet run -c Release --project desktop/tests/Performance -- outputs/full.json` para el banco heredado, resoluciones, lotes y FFT. Modos específicos `--lyrics` y `--lyrics-render`.
- `python scripts/hibiki-live.py stars --layout fixture01 --seconds 60` requiere escena preparada manualmente. Usar el mismo ID anónimo y archivo exportado en ambas versiones. Solo lee contadores permitidos, toma tiempos por proceso y comprueba la estabilidad del conjunto de PID. CPU total de procesos WirePulse, no de todo el equipo. El RSS agregado puede duplicar páginas compartidas. Los procesos externos de otros nombres quedan fuera. Sin muestra reciente devuelve lista vacía. Campos nulos indican medición no disponible.

## Escenarios en vivo

Partir de fondo liso sin objetos (empty). Activar un solo orbe (orb), espectro (spectrum), 400 estrellas (stars), malla (mesh) o gradiente (gradient). Usar tres PNG 4K locales (images), dos copias desfasadas del mismo GIF (gif), un vídeo 1080p30 (video), misma pista con LRC (lyrics), tarjeta (card) y un widget local autorizado (widgets). Guardar el diseño combinado (complex). Repetir en dos monitores (multi), editor abierto y cerrado (editor-open, editor-closed), ventana maximizada con pausa verificada (covered), sin audio ni movimiento (idle) y OBS activo (obs) con salida a 1080p60. Anotar por separado decodificadores, capturas, envío y presentación solo si existen trazas verificables. Los escenarios no se activan solos ni se sobrescriben diseños.

## Resultados

Kaito en vivo durante unos diez segundos por equipo, diseños locales distintos. Windows 4,24 % CPU, 339,1 MiB RSS, 162,6–165,4 FPS dibujados. Muestra GPU posterior de 238,6 MiB dedicados y 216,8 MiB compartidos según CIM. M1 3,57 %, 36,2 MiB RSS y 60 FPS dibujados. Una instancia observada por equipo. Sin equivalencia con el banco sin pantalla ni datos de presentación real.

Medianas del núcleo en µs por paso, Kaito → Hibiki. En Windows movimiento 18,5 → 15,3 y p95 24,25 → 20,15. En M1 21,375 → 21,375 y p95 22,479 → 22,438. Velocidad cero en Windows 18,15 → 2,10 y en M1 19,104 → 1,667. Coincidieron las huellas. Se descartó la primera variante y se retiró el ajuste de bordes de Swift al no mostrar ventaja clara.

El trabajo por estrella es pequeño frente al dibujo. No hubo evidencia suficiente para cambiar SIMD, cachés, bloqueos, temporizadores, suscripciones, procesos o decodificación. Siguen pendientes perfiles prolongados de memoria, actividad de decodificadores y número de capturas. No se midieron GPU de Hibiki ni FPS enviados o presentados.

Objetivos futuros: reposo ≤100 MB y CPU estática <1 % si es viable, diseño convencional ≤150 MB y ≤20 % CPU, 60 FPS sostenidos y alta frecuencia, respuesta del editor <50 ms, sin fugas detectables y coste mínimo de funciones inactivas. No se acreditan con este ensayo.


### Windows x64 · 1920×1080

[Datos de las ocho pasadas](docs/hibiki/001.json). Media de cuatro pasadas por versión, orden ABBA y BAAB. Percentiles promediados por pasada. La última columna incluye trabajo de audio y solo representa iteraciones del banco.

| Escena | Versión | CPU % | RSS MiB | Dibujo ms | p50 | p95 | p99 | B/cuadro | Ciclos/s |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| optimized | Kaito | 11.99 | 109.57 | 5.07 | 4.95 | 6.54 | 7.94 | 18864.75 | 87.19 |
| optimized | Hibiki | 11.96 | 109.60 | 5.20 | 4.99 | 7.04 | 9.13 | 18833.25 | 83.54 |
| stars | Kaito | 8.54 | 110.58 | 4.93 | 4.81 | 6.28 | 6.91 | 18738.00 | 92.39 |
| stars | Hibiki | 8.53 | 110.28 | 4.93 | 4.73 | 6.51 | 7.81 | 18740.75 | 89.13 |
| mesh | Kaito | 8.25 | 101.62 | 5.21 | 5.01 | 6.91 | 7.79 | 18684.00 | 90.76 |
| mesh | Hibiki | 8.25 | 101.70 | 5.18 | 4.97 | 6.74 | 8.51 | 18684.00 | 88.49 |

Lienzo aislado, apertura y arrastre p50/p95/p99 en ms.

- Kaito 216.67 / 4.18 / 5.88 / 7.96
- Hibiki 204.80 / 4.73 / 6.45 / 8.27

---

## Archivo anterior a Foundation

# Accuracy First · 13 de diciembre de 2026

Base Kaito 5.3.6 (6f175bb). Mediciones de laboratorio locales. No equivalen al instante de emisión de luz ni al audio en el altavoz.

## Selección a 60 Hz simulados

240 líneas por canción desde 7 ms, dos palabras de 12 y 18 ms por línea. Se compara cada consulta con la última marca alcanzada. En .NET se reproduce la cadencia anterior de 75 ms, que a 60 Hz ocupa cinco fotogramas. Windows y Mint dieron registros JSON idénticos tras el cambio. Swift comprobó por separado cada fila con las mismas marcas y las 480 oportunidades de palabra por pista.

| Intervalo ms | Fotogramas con línea incorrecta .NET antes → ahora | Líneas omitidas antes → ahora | Máximo nuevo línea / palabra ms |
|---|---|---|---|
|3000|960 → 0|0 → 0|9,67 / 9,67|
|301|481 → 0|0 → 0|16,33 / 16,67|
|151|480 → 0|0 → 0|16,67 / 16,67|
|47|414 → 0|105 → 0|16,33 / 16,33|

Error hasta la primera consulta que ya conoce el inicio, en ms, intervalo de 151 ms. Una palabra completada entre dos fotogramas cuenta como alcanzada, aunque no se vea su barrido.

| .NET | Media | P50 | P95 | P99 | Máximo | Último menos primero |
|---|---:|---:|---:|---:|---:|---:|
|Línea anterior|41,56|41,33|78,67|82,33|83|−5,67|
|Línea nueva|8,22|8|15,67|16,33|16,67|−5,67|
|Palabra anterior|33,56|31|74,67|81,67|83|−26,67|
|Palabra nueva|8,17|8|15,67|16,33|16,67|+6,67|

La diferencia entre extremos incluye la fase de muestreo. No se observó crecimiento acumulativo fuera del periodo de fotograma. En saltos de reloj irregulares, retroceso y reinicio, la primera consulta devolvió la fila esperada sin pasos de recuperación. El bloqueo se modela omitiendo consultas, sin suspender el equipo.

## Renderizado .NET

Skia fuera de pantalla, repintado forzado 650 × 150, 1800 fotogramas por pasada, tres palabras por línea, intervalo 151 ms. Release x64 sin compilación escalonada. Orden base, nuevo, nuevo, base. Medianas de seis pasadas calientes por versión tras descartar la primera de cada proceso. CPU total en ms por pasada, asignaciones gestionadas del hilo por cuadro, RSS del proceso en MiB. Última columna acumulada sobre 10 800 cuadros.

| Sistema | Media ms | P95 ms | P99 ms | CPU ms | B/cuadro | RSS | >16,67 ms |
|---|---:|---:|---:|---:|---:|---:|---:|
|Windows base|0,288|0,768|1,344|523,4|38876|95,2|4|
|Windows nuevo|0,118|0,376|0,765|211,0|9167|94,6|0|
|Mint VM base|0,340|0,873|1,623|638,9|40162|114,8|5|
|Mint VM nuevo|0,120|0,331|0,735|218,5|9570|110,3|1|

Una primera revisión elevó la media de Mint a unos 0,53 ms. El coste se concentraba al cambiar el tamaño de los glifos. En Linux se reutilizan escalas intermedias cercanas, manteniendo extremos, desplazamiento y barrido. Falta comparar visualmente con fuentes personalizadas. La VM aún tuvo un cuadro fuera de presupuesto.

## Mac M1

Swift optimizado, reloj y movimiento nativos, sin pintar AppKit. La fila semántica ya era correcta. Con 151 ms por línea el tiempo de consulta pasó de 67,1 a 31,5 ns. El foco visual quedó detrás de la fila en 2177 → 875 muestras. El avance máximo subió de 0,296 a 0,620 filas por cuadro. A 47 ms se pasa directamente a destino (680 → 0 muestras rezagadas). Con 3 s se mantiene la curva anterior. No hay medición comparable de CPU, RAM ni asignaciones del renderizador de macOS.

## Reproducción desde la raíz

- dotnet run -c Release --project desktop/tests/Performance -- --lyrics
- dotnet run -c Release --project desktop/tests/Performance -- --lyrics-render
- python3 desktop/tests/Performance/lyrics-mac.py en macOS con swiftc.

Añadir --legacy-cadence reproduce solo el muestreo antiguo. Para comparar costes se usó el código base con el mismo banco de renderizado y su punto de entrada. Las cifras dependen de la carga del equipo. No se midieron GPU, presentación, latencia real de red ni salida Bluetooth.
