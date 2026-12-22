## Instalación única de Hibiki

Cada nueva versión de Hibiki debe sustituir a la anterior. Cerrar la instancia anterior y conservar los ajustes, diseños y recursos privados. En Windows mantener el AppId de la 014 y reutilizar la carpeta instalada (por defecto %LOCALAPPDATA%\Programs\WirePulse-Hibiki), sin sufijos de versión. En macOS sustituir /Applications/WirePulse.app mediante SSH. Comprobar la versión en ejecución, los accesos directos y el inicio de sesión para evitar que se abra una copia antigua.

## Hibiki · Beta 8

TimePulse en el lienzo, exportación con selección de capas y personaje opcional, reacciones según la aplicación y dirección de Gaia. Pendiente revisión humana de animaciones, capturas, compatibilidad y rendimiento. El host de Windows aún utiliza Avalonia. [Revisión y recuperación](HIBIKI-TESTING.es.md).

## Hibiki · Beta 7

Revisión experimental de TimePulse, exportación de la escena activa y rutas de Gaia. El historial local del editor sustituye a la biblioteca. Las copias se crean al guardar cambios, con cinco versiones por perfil. Exportar y TimePulse en Windows usan WinUI 3. Sigue pendiente retirar Avalonia del proceso principal de Windows sin perder el motor de escenas, editor y servicios. Ver [revisión y recuperación](HIBIKI-TESTING.es.md).

## Hibiki · Beta 6

Entrega acumulada de formato V2, biblioteca, TimePulse y exportación. La revisión humana sigue pendiente. Consultar [informe, límites y recuperación](HIBIKI-TESTING.es.md). El descanso de Momotaro aplica una nueva orientación rígida con respiración localizada. Comprobar otras proporciones y ángulos. La optimización general y la deduplicación de recursos entre versiones siguen pendientes.

## Hibiki · Continuidad del editor y apoyos

El editor toma prestada la escena de cada pantalla y la devuelve al salir. Tutorial y lienzo limpio mantienen vistas independientes. Verificar manualmente guardar y cancelar con Gaia, Neko Rain, Avatar 3D y vídeo. Probar también el traslado entre pantallas, el Dock lateral y el ajuste con Alt/Opción. La guía usa el área de trabajo previa si el editor oculta el Dock. El Sol recorre una órbita independiente de la cámara. Los ángulos de descanso se aplican al modelo completo en el renderizador nativo, sin cambiar los datos privados ni el conversor.

## Hibiki · Controles de objetos y Gaia

- El ojo de la lista alterna la visibilidad guardada. Un objeto oculto queda fuera de la reproducción y pierde el marco del editor. La fila y sus ajustes siguen disponibles. Validar en ambos equipos ocultando un objeto, comprobando que los demás siguen animados, guardando el diseño y recuperando el objeto. Probar también deshacer y rehacer.
- El modo automático de Avatar 3D cambia de rutina cada 8 a 20 segundos de reproducción. Sortea entre las otras dos rutinas con la misma probabilidad. Sustituye el reparto por tema descrito más abajo. Las selecciones explícitas conservan su baile. El motor alinea el modelo proyectado con la base y deja dos píxeles de margen. Prueba local sobre 8.400 fotogramas de Momotaro a tres tamaños, sin contacto con los bordes.
- Gaia alterna destinos interiores con la Luna. El Sol se representa mediante un disco y una corona en el motor nativo. El director automático ignora los desplazamientos manuales sin alterar el diseño. Se comprobaron diez llegadas terrestres y cuatro lunares con la textura local y los desplazamientos extremos.
- Ubicación desactivada al abrir. Solo afecta a la vista orbital y escoge un destino interior cercano. La elección se conserva en memoria durante la sesión, fuera de los diseños. Antes de activar la ubicación y al abrir una aplicación de captura reconocida se ofrece desactivar, aproximar o continuar. Probar manualmente los permisos, la opción de ciudad, la denegación y la aparición de OBS antes y después. No se accedió a la ubicación del propietario durante el desarrollo. La detección por nombre no cubre todos los capturadores.
- Para recuperar la revisión anterior, cerrar WirePulse y usar la copia de WirePulseInstallBackups de la plataforma, con el instalador en BeforeFloor o el paquete en pre016-final. Los datos del avatar siguen fuera de la aplicación.

## Hibiki · Coreografías nativas

- Regla de aceptación para todas las animaciones de Momotaro. Comparar cada fotograma en las vistas disponibles, incluida la unión entre ciclos. Registrar las diferencias y mantener pendiente la validación visual hasta conseguir la coincidencia.
- El conversor privado import16 prepara dos bailes de 60 y 38 fotogramas, un giro de 50 y, cuando hay capacidad, el reposo sentado de 364 a 60 Hz. Las vistas de sentado empiezan ya en reposo. Se mantiene la entrada anterior. Las poses son reconstrucciones a partir de las referencias y quedan diferencias de silueta y profundidad.
- Una elección por tema identificado. Breakdance en bucle al 15 %, los dos bailes al 42,5 % cada uno. El lector conserva los clips anteriores. No distribuir los vídeos ni el conversor compilado ni los datos privados.
- DanceGeometry comprueba cadencia y cierre. En la prueba local con Momotaro se muestrearon 3.964 poses de ciclos e intensidades y 2.400 en secuencia con transiciones. Solo se detectó la unión esperada de cuello y cabeza. Se excluyeron las capas faciales superpuestas. No garantiza ausencia de deformación en otras proporciones.

### Comprobación de la beta de coreografías

- Windows y macOS ejecutan la compilación dd13617. El ajuste posterior de sentado se aplica mediante el conversor privado externo. Instalación sobre la beta anterior con copia de ajustes y aplicación o instalador en WirePulseInstallBackups. Para volver atrás, cerrar WirePulse y restaurar el paquete anterior y, si hace falta, los ajustes de esa copia. Windows sin firma Authenticode y macOS con firma ad hoc verificada.
- Comparación en Windows de 3.072 fotogramas con seis vistas por movimiento. Intersección sobre unión media de siluetas centradas y escaladas a tamaño común a 128 px, con fondo separado por color. Baile 1 0,776, baile 2 0,770, breakdance 0,619 y sentado 0,646. Métrica orientativa sensible al ángulo de cámara y al recorte. Pendiente igualar especialmente los apoyos y las piernas. No se ha comprobado visualmente en macOS.
- Prueba manual pendiente en ambos sistemas. Abrir Avatar 3D en el editor, desplegar Animación y probar los tres bailes y Sentado sin música. Comprobar manos, rodillas y apoyos desde el frente y los lados. Guardar y volver a abrir para confirmar la elección. En Automático, cambiar de canción y pausar para confirmar que se mantiene la elección durante el tema.

## Prototype 015 · Avatar 3D en desarrollo

- Breakdance opcional en automático y baile con respuesta musical. Sorteo del 15 % compartido por reproductor, artista y título al cambiar de tema. Una pausa no repite el sorteo. Sin título identificado no se dispara. Alrededor del sexto segundo de reproducción observada, bajar a las manos, tres giros de 50/60 s y volver de pie a velocidad normal. Requiere el conversor actualizado y un cuerpo articulado compatible. Comparar apoyo y barrido de piernas con el vídeo privado del propietario. No distribuir el vídeo ni los recursos de avatar.

- Revisión de reposo y piel. Se ajustaron hombros, codos, caderas, rodillas y tobillos. En Momotaro se muestrearon 1.225 poses desde de pie hasta dormido con el conversor privado de Windows y el motor nativo. Sin cruces detectados de las extremidades con superficies sólidas en esas muestras. Se omiten las capas de expresión y contorno nasal. La cabeza y el cuello mantienen su unión. El regreso recorre las mismas poses en sentido inverso.
- El color base de la frente y la nariz procede del mismo dato FFL que la cara. La unión de la frente comparte normales. Comprobar de frente y de perfil al sentarse y dormir, con y sin iluminación. No se han probado todos los modelos ni todas las combinaciones de rasgos.

- Mantener todo el cuerpo como geometría 3D nativa. El conversor privado import15 calcula hasta ocho intensidades mediante rotaciones de las articulaciones y suaviza la flexión en codos y rodillas. Mantener el conversor compilado y todos los datos del usuario fuera del repositorio y de los paquetes. El lector conserva compatibilidad con los clips antiguos de 122 fotogramas, sin la mejora de las poses intermedias en esos clips.
- Comprobación local de Momotaro con DAT y FFSD. En 2.433 muestras del ciclo y 2.250 de entrada, cambios y salida a 174 BPM no se detectaron cruces de las extremidades con las superficies sólidas del cuerpo. Se excluyó la capa de expresión facial y se mantuvo el solape del cuello con la cabeza. No se han comprobado todos los cuerpos, poses ni GLB.
- Pruebas independientes de C++17 en native/tests/DanceGeometry.cpp y DanceTempo.cpp. La 015 (aaa7bb4) sustituye a la 014 en Windows x64 y macOS arm64. Verificados procesos y versiones. Windows sin firma y Mac con firma ad hoc verificada. El conversor privado import15 está en ambos equipos.
- Pendiente de revisión visual humana. Comparar manos y mangas de frente y de perfil en las cuatro intensidades, al parar y al volver a bailar. Deben conservar el volumen sin atravesar el torso ni la cabeza. Recuperación con la copia de la 014 en WirePulseInstallBackups de cada equipo, cerrando antes la 015.

## Prototype 014 · Identidad visual

- Windows usa los PNG originales de 32, 64, 128 y 256 px del ICNS de Hibiki en el contenedor ICO de la aplicación, Ajustes e instalador. Bandeja de Windows con el PNG de 32 px.
- Nueve perfiles de luz de Avatar 3D con Switch por defecto. Son aproximaciones propias a las referencias de Jordi. El conversor privado import14 conserva la máscara de nariz. Mantener el conversor compilado y los recursos de usuario fuera del repositorio y de los paquetes.
- Conexiones de terceros permite deseleccionar por separado GLB, DAT y FFSD. El modelo alternativo sigue disponible cuando sus entradas siguen completas.

## Prototype 013 · Centurion y fondos

- Ventanas de flujo espectral de tres bandas y consenso por pista. Reloj local silencioso con corrección de fase y golpes reales independientes. Cider sigue siendo opcional. Sin identidad de pista, el análisis sigue adaptándose. El tempo fijo puede no representar canciones con cambios de velocidad.
- Degradado base independiente en Neko Rain, Estrellas, Malla y Aurora. Comprobar la animación en el escritorio y el editor de ambas plataformas.
- Cada fondo animado guarda su propia selección de ritmo. El selector apagado usa ataques reales. Encendido usa la rejilla silenciosa cuando hay BPM fiables y ataques reales mientras se espera. Cider tiene prioridad solo cuando se habilita. La selección de destellos y otros efectos es independiente.
- Gaia y Avatar 3D tienen vistas de escena nativas en Windows y macOS. El motor C++ calcula la geometría, iluminación y profundidad en CPU con una sola tarea por vista. Se mantienen los identificadores de diseños experimentales. Gaia conserva su posición de fondo.
- Avatar usa una conversión local al cargar el modelo. WebView2 o WebKit se cierran tras entregar los vértices y texturas. Los recursos de usuario, el rig y las dependencias privadas de conversión se mantienen fuera del instalador y del repositorio. La reproducción no usa el contenedor de widgets.
- Momotaro se sienta, cabecea y se recuesta de lado con la mano junto a la mejilla y los ojos cerrados. Verificados 106 fotogramas por formato a 256×448, 384×512 y 512×512 sin tocar los bordes. Pendiente evaluar en el escritorio otros avatares, encuadres extremos, rendimiento y fluidez al despertar. Los cuatro modos musicales comparten una secuencia y varían en intensidad.
- Comprobadas la conversión privada local en ambos sistemas y la reproducción de las poses en el motor nativo. Falta comparar la escena completa en hardware Intel. Quedan pendientes los permisos de ubicación, la detección local de capturadores y las pruebas de exportación sin coordenadas.
- Pendiente. Chroma de imágenes, gotero Windows, personalización completa del inicio, revisión de diálogos y textos, historial TimePulse de cinco cambios reales y distinción entre exportación pública y personal. Mantener validación y migración del formato versionado.
- Investigación posterior. Medir tiempos de audio, renderizado, animación y carga, bloqueos del hilo principal, cadencia, VRR y aceleración en Windows antes de optimizar. Conservar Kaito.
- Empaquetado local. Los recursos de autor se copian intactos antes de firmar. La referencia de Finder conserva solo posiciones y propiedades portables. Se reconstruyen los enlaces al TIFF en cada volumen WirePulse Hibiki. En Windows usar build-installer.ps1 con la versión de VERSION y la publicación limpia con avisos. En Mac usar build-dmg.sh con dmgbuild y la aplicación firmada. Verificación manual pendiente en ambos sistemas. Firma ad hoc en Mac y sin certificado Authenticode en Windows. Sin instalación, release ni Actions.
- Decisiones. macOS 14.2 para ambas arquitecturas, Intel pendiente de confirmar. Linux en Kaito 5.3.7, BluePulse para 6.1.0, minijuego descartado, editor heredado. Solo el propietario aprueba versiones estables.

# Avatar Mii y sueño

Windows y Mac. Conexiones de terceros → Avatares 3D. Seleccionar DAT y FFSD, comprobar el color de la camiseta y la cara en el editor. Tras 22 segundos de silencio comprobar ojos cerrados, rodillas dobladas y mano junto a la mejilla. Al volver la música debe despertar. Seleccionar GLB para volver al modo de modelo fijo sin expresiones. Requiere el visor privado body12, FFL.js y una plantilla corporal del propietario. Ningún modelo, dato Mii o plantilla se distribuye. Sin prueba humana. Para recuperar, abrir la instalación anterior.

# Conexiones de terceros · Avatares 3D

Probar en Windows y Mac la activación y la selección independiente de GLB, DAT y FFSD. Comprobar que al desactivar se conserva el diseño. Solo se representan modelos GLB con visor instalado. DAT y FFSD quedan vinculados para uso futuro, sin conversión. Sin pruebas humanas. Para recuperar, volver a la instalación previa.

# Hibiki · Animaciones del avatar

Checkpoint experimental sin pruebas humanas. Windows y Mac usan tools/avatar-viewer con Three.js r180 (MIT). Empaquetar main.js con esbuild --bundle como body10.js junto a body10.html en la carpeta privada del visor. No incluye modelos. Las versiones previas conservan su propio visor.

Comprobar manualmente que al reproducir música el torso y las extremidades bailan según el tempo. Silenciar 7 segundos para sentarse y 22 para tumbarse. Reanudar y comprobar que se incorpora. Verificar encuadre vertical y pausa del escritorio. Sin expresiones faciales ni clips originales. Para volver, cerrar y abrir la instalación anterior. Instalación paralela prevista en ambos equipos.

# Hibiki · Gaia y avatar de cuerpo completo

Windows usa WindowsSceneBuffer para pasar fotogramas WebGL por memoria compartida, con lectura GPU y copia a la superficie. macOS conserva WebKit. Scene usa un visor privado de GLB de Mii Creator (https://mii.nxw.pw/app), Three.js r180 MIT. Sin modelos de usuario en Git. No hay clips de baile o sueño. El visor externo local requiere body.html y body.js en ~/.wirepulse-avatar, body.path en Windows o body.glb en Mac. Los demás widgets conservan la ruta anterior.

Entrega paralela para Windows x64 y macOS arm64. Verificar manualmente en Añadir → Avatar 3D que se vean los pies, que el fondo sea transparente y que el torso reaccione. Elegir Gaia y comprobar giro y fluidez simultáneos. Comprobar pausa y reanudación. Escritorio y OBS sin verificar. Para recuperar, cerrar y abrir la instalación anterior conservada.

# Hibiki · Desarrollo tras Beta 2

Beta 2 publicada. Siguiente entrega en preparación. Avatar 3D debe ser un objeto independiente del escritorio. Mantenerlo deshabilitado en Añadir hasta importar y validar datos Mii. No incluir avatares de sustitución ni arte generado. Prueba privada con visor externo y datos locales. Pendientes el selector de archivos, formatos adicionales y revisión de derechos. Gaia incorpora los modelos de NASA VTAD y NASA SVS/LRO sin geolocalización. Quedan pendientes los efectos ambientales. Neko Rain usa #005DFF por defecto. Se corrige el salto de Neko Rain usando un margen constante por tamaño que cubre el giro y el pulso máximo.

La optimización queda aplazada. Consultar [el inventario](HIBIKI-ROADMAP.md) y [las tareas completas](HIBIKI-OPTIMIZATION.md).

# WirePulse 6.0.0 — Hibiki Prototype 005

Revisión 005 BPM2 · 6aed9f37ede0e4989dfb8776cdde053ea7a2f797. Instalada junto a BPM en Windows y Mac M1. Consulta periódica de Cider sin peticiones extra. Conserva el tempo original ante valores vacíos de la misma canción y acepta correcciones. Autopruebas en ambos sistemas. Prueba local de la DLL de Windows con respuestas sucesivas nulo, 127, nulo, 128, nulo, cambio de ID a nulo, 190. Coincidieron los 190 BPM de Cider y Ajustes en reproducción real. Sin prueba de pérdida de metadatos inducida en Cider real.

Revisión 005 BPM · 9a240452dc843a8db068c4d240c223dc3946c44b. Instalación independiente WirePulse-Hibiki-005-BPM en Windows y Mac ARM64. Audio permite activar los golpes con BPM de Cider incluso sin estimación. La opción de estimación permite sincronizar cuando faltan datos. La tarjeta muestra el tempo del proveedor o ≈ para estimaciones fiables, independientemente de los efectos. Pruebas de audio Windows con pulsos sintéticos, autopruebas macOS y comprobación en Ajustes de Windows de ambas opciones y del aviso ante BPM nulos. Falta validar visualmente la tarjeta en ambos equipos. Los ZIP siguientes corresponden al 005 original.

16 de diciembre de 2026. Código b8a61cdfc3c23746acd29efd84ccdd9cefbb3112. Checkpoint hibiki-005-local. Plan maestro vigente. Sin publicación, CI o dependencias nuevas.

- Audio muestra RMS estéreo en dBFS, balance de amplitud, energía relativa de 20–250, 250–4000 y 4000–20000 Hz y centroide ponderado por magnitud. Reutiliza una de cada seis FFT, sin cambiar la calibración. Distingue BPM de Cider y estimación con confianza mínima 0,45. Solo se convierte una clave Camelot válida. Cider v2 real devolvió campos nulos en dos pistas y luego 190 BPM y 6A en dos lecturas. Comprobada conversión a Gm mediante pruebas, sin validación visual de la interfaz en reproducción.
- Editor de Windows y Mac con paletas independientes de Estrellas, Malla, Neko Rain y Aurora. Selector de fondo sólido. Preajuste Aurora al elegirla por primera vez, sin migrar la apariencia al cargar diseños. La separación histórica de colores de un diseño que guardaba una sola paleta no puede reconstruirse.
- Windows x64 y macOS M1 compilados e instalados junto a 004 en %LOCALAPPDATA%/Programs/WirePulse-Hibiki-005 y ~/Applications/WirePulse-Hibiki-005.app. Cerrar la versión activa antes de abrir otra. Respaldos en WirePulseBackups/Hibiki005 y ~/hib001/backup005. ZIP en outputs/hib005 y ~/hib001. Controles de inventario y firma local Mac superados. Pendientes revisiones manuales de derechos y SDK antes de distribuir.
- Autopruebas Windows y Mac, escena y Kaito en Mac, señal mono por cada canal de 1 kHz, Camelot, paletas y restauración de Aurora superadas. Exportación de prueba Windows → Mac con tres colores inactivos y degradado animado conservados. Falta prueba física Intel, revisión visual, cambios de velocidad, precisión de fase y corrección de medio/doble tempo. Neko Rain con alta densidad anotado en HIBIKI-PERFORMANCE.md. Sin cifras nuevas de rendimiento.

## Hibiki Prototype 004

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
