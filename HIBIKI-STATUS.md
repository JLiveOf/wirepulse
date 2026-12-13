# Hibiki · Accuracy First · 2026-12-13

Prototipo local experimental sin validación humana. Rama local/hibiki-lyrics-accuracy sobre Kaito 5.3.6 (6f175bb). No se encontró una base Hibiki independiente en este checkout. Sin instalación, publicación ni Actions. Mediciones en [HIBIKI-PERFORMANCE.md](HIBIKI-PERFORMANCE.md).

## Auditoría y contrato

- Windows y Linux retenían la selección durante 75 ms y la animación avanzaba según el tiempo del renderizador. La consulta de metadatos y la descarga quedan separadas de la selección por cuadro. Se descartan respuestas obsoletas. No se encontró una cola que obligase a terminar cada línea.
- La última posición válida, instante monotónico, reproducción y velocidad disponible determinan el tiempo. Cada muestra nueva corrige el ancla sin añadir filtros que retrasen un salto. Sin posición válida se evita la sincronización. Una fuente cuantizada puede seguir introduciendo saltos.
- Windows SMTC usa la antigüedad declarada y velocidad disponible. Se retiró el adelanto fijo de medio segundo para posiciones enteras sin evidencia de que fuese correcto. Pendiente medir Spotify real. MPRIS toma la referencia antes de completar las demás consultas. Bluetooth depende de los datos publicados por el dispositivo.
- macOS ya proyectaba la posición y activaba la línea a tiempo. Se ancla la muestra de automatización al recibirla, antes del despacho a interfaz. El sondeo de Apple Music y Spotify puede tardar en comunicar pausa o salto. Cider distingue posición ausente de inicio real.
- Cider conserva las marcas de palabra disponibles. LRCLIB usa las de línea, incluido offset LRC. Coincidencias favorecen la última fila. El barrido se obtiene del intervalo original de cada palabra. No se sintetizan sílabas ni se añaden pistas independientes de coros simultáneos.
- Selección por búsqueda binaria y fase visual absoluta, sin cola. Transición limitada al 40 % del intervalo y 420 ms, inmediata hasta 80 ms. Ejemplos de 3000, 301, 151 y 47 ms dan 420, 120,4, 60,4 y 0 ms. Se reutilizan medidas y disposiciones de texto. En pasajes muy rápidos aumenta el salto espacial por cuadro.
- Validación local de compilación .NET, comprobación de tipos Swift y laboratorios sintéticos en Windows x64, Mint x64 virtualizado y macOS arm64. La prueba HTTP controlada de cambios de proveedor y respuestas invertidas corresponde a .NET. Se comprobaron pausas, reinicios, posiciones ausentes, marcas repetidas, huecos, cambios de velocidad y recuperación con muestras discontinuas según las pruebas de cada plataforma.

## Pendiente

Validación humana de tipografías, gradientes y desplazamiento, reproductores reales, comparación con salida acústica y pantalla, cambio físico de dispositivo, suspensión, editor y ocultación del escritorio. Medir el coste AppKit completo y comprobar la cuantización de cada proveedor antes de introducir cualquier corrección específica. No se certifica ausencia de regresiones fuera del laboratorio.
