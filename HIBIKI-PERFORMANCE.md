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
