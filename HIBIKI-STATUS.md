# WirePulse 6.0.0 — Hibiki Prototype 004

16 de diciembre de 2026. Seguir [el plan maestro](HIBIKI-MASTER.md). Desarrollo local, sin CI ni publicación. Linux y BluePulse en pausa.

- 003 · 4002a3a, pruebas y procedencia en hibiki-003-local. Estrellas, Aurora y Neko Rain con los cinco dibujos originales. Compilado en Windows x64 y macOS ARM64. Skia comprobó visibilidad, pausa y avance. Falta revisión física de los fondos en ambas GPU. Sin instalación independiente.
- 004 · c468ea785fdf165ca3f6106ab22ad180d76322a8. Incluye 003. Audio permite activar golpes visuales al ritmo de los BPM. El detector clásico se conserva. La cuadrícula comienza en un ataque real, ajusta la fase un 22 % ante desviaciones inferiores a 0,22 ciclos y abandona la predicción al perder señal o ataques. Prioriza tempo reciente de Cider ajustado a velocidad, admite estimación local con confianza mínima 0,45 y conserva el pulso tradicional sin tempo fiable. Sin nuevas dependencias.
- Cider v2 local en Windows respondió a reproducción, posición de cola y letras. Una pista devolvió 109 BPM, clave 12A y velocidad 1. Pendiente mostrar tonalidad, probar cambios de velocidad y saltos, medir desfase y validar el efecto visual con música real. No se almacenaron credenciales en el repositorio.
- Windows x64 instalado en %LOCALAPPDATA%/Programs/WirePulse-Hibiki-004, ZIP en outputs/hib004. Versión del ejecutable e integridad de 859 archivos del inventario verificadas. Pasó --self-test. Mac M1 instalado en ~/Applications/WirePulse-Hibiki-004.app, ZIP en ~/hib001/Hibiki004.zip. Verificados build-info, firma local, --self-test, --kaito-self-test y --scene-self-test. Pruebas de pulsos con reloj sintético de 120 BPM. Sin medidas nuevas de rendimiento ni prueba física Intel.
- Respaldos en %LOCALAPPDATA%/WirePulseBackups/Hibiki004 y ~/hib001/backup004. Cerrar la versión activa antes de cambiar de aplicación. Comparten preferencias. Ambos ZIP pasaron legal-check con revisiones manuales pendientes de derechos, SDK, muestras, permisos y componentes WebView2 y Windows SDK. Ninguna autorización de distribución.

## Hibiki Prototype 002

16 de diciembre de 2026. Candidatas locales 6.0.0-exp.2, código 6e67ba25f84896909116fec3feca87a8841a7318, checkpoint hibiki-002-local. Rama development/hibiki-6.0.0. Sin publicación ni Actions. Exclusivamente Windows x64 y Mac ARM64.

- Windows instalado en %LOCALAPPDATA%/Programs/WirePulse-Hibiki-002/WirePulse.exe. ZIP en outputs/hib002. Mac en ~/Applications/WirePulse-Hibiki-002.app, paquete ~/hib001/Hibiki002.zip. Verificadas identidades y controles de integridad. Se mantienen 001 y Kaito en paralelo, cerrar una versión antes de abrir otra porque comparten datos.
- Cambios y pruebas en los documentos de arquitectura, rendimiento y regresiones. Sin modificación del decodificador de vídeo ni de la calibración musical.
- Prioridad posterior: añadir funciones antes de otra ronda de optimización. Validar visualmente varias fotos 4K y copias desfasadas de un GIF, alternar pausa y volver al editor. No se ha hecho prueba humana. La información siguiente corresponde a checkpoints anteriores.

# WirePulse 6.0.0 — Hibiki Prototype 001 · 16 diciembre 2026

Rama local development/hibiki-6.0.0. Kaito 5.3.8 de referencia 918bba97b477c308bd583bf3138393af7ded6ffd, incluidos los cambios de macOS posteriores a la etiqueta. Sin cambios rastreados pendientes al partir. Se preservó outputs/ local. Código instalado 34e0ed3f700709d07bbf5b1ee5c17348de52c4a0, versión 6.0.0-exp.1. El checkpoint documental y del laboratorio se resuelve con `git rev-parse hibiki-001-local^{commit}`. Sin publicación ni Actions.

- Windows x64 instalado en %LOCALAPPDATA%/Programs/WirePulse-Hibiki-001/WirePulse.exe. ZIP y EXE Inno en outputs/hib001. Se comprobó el contenido instalado contra el SBOM y la versión en Assets/build-info.json.
- Mac M1 instalado en ~/Applications/WirePulse-Hibiki-001.app. ZIP y SBOM posterior a firma en ~/hib001. Firma ad hoc y versión verificadas. Comprobación cruzada x86_64 sin Syphon, sin prueba física ni instalación Intel. Linux en pausa.
- Las sesiones normales de Kaito siguen en uso. El prototipo se ejecutó en modo de autoprueba. Salir de Kaito antes de abrir Hibiki, comparten perfil. Copias y checklist en HIBIKI-REGRESSIONS.md.
- HIBIKI-PERFORMANCE.md recoge resultados, costes y límites. HIBIKI-ARCHITECTURE.md cubre decisiones y compatibilidad. HIBIKI-ROADMAP.md contiene el plan y las referencias originales de Neko Rain.

Siguiente acción de 001 para validación humana: abrir cada candidata por separado y comparar el mismo diseño exportado, con música y OBS, midiendo presentación y respuesta del editor nativo. Verificar que la mejora del núcleo se conserva bajo carga. No iniciar 002 sin nueva autorización.


---

## Archivo anterior a Foundation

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
