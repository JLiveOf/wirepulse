# WirePulse 6 Hibiki (響)

## Plan de optimización aplazado

[Hibiki Optimization Pass completo](HIBIKI-OPTIMIZATION.md) · 27 apartados. Iniciar únicamente después de completar las funcionalidades obligatorias, incluidos los avatares 3D. Priorizar Windows y medir antes de modificar. Mantener macOS M1, verificar Intel y conservar Linux en pausa.

Inventario preliminar para evitar duplicidades, sin evaluar rendimiento todavía

- Cadencia y presentación (§12–16). Revisar primero `desktop/Rendering/FramePacer.cs` y los tres búferes de vértices en `macos/Sources/Renderer.swift`. No equivalen a VRR ni garantizan presentación efectiva.
- Gráficos y memoria (§4–9). Existen dispositivos Direct3D y superficies de vídeo en `desktop/Rendering/Native`, Metal en macOS, máscaras reutilizables de Neko Rain en `HibikiBackground.cs` y un atlas con mipmaps en Metal. Medir escenas de alta densidad con y sin colisiones.
- Visibilidad y audio (§10–11, §17). Revisar suspensión de superficies en `App.swift`, preferencias de pausa en `Settings.cs` y análisis existente en `Spectrum.cs` y `Audio.swift`. Preservar calibración.
- Exportación (§22). Revisar Spout2 y Syphon antes de plantear cambios en las transferencias. No asumir copia cero en toda la ruta.
- Faltan mediciones de referencia, comparativas por plataforma, validación térmica, pruebas multipantalla y cierre de los criterios de §26. Registrar descartes y sus motivos.

Numeración pública en GitHub: Beta 1, Beta 2 y sucesivas. Usar la rama beta/hibiki sin Actions.


[Plan maestro vigente](HIBIKI-MASTER.md) · [Evidencias por prototipo](HIBIKI-STATUS.md)

El plan maestro sustituye las previsiones anteriores en caso de discrepancia. Avatares 3D y macOS Intel son requisitos para la estable. Gaia requiere privacidad durante la emisión y al compartir. Mantener BluePulse fuera de 6.0 y Linux en pausa.

001, 002 y 004 tienen candidatas locales instaladas. 003 se conserva como checkpoint. Priorizar las funciones nuevas y optimizar después con cargas representativas. Mantener controles de regresión en cada bloque. Plan para Windows x64 y macOS 14.2+ ARM64, con Intel obligatorio al mismo nivel mínimo. Linux permanece en pausa. Ninguna investigación habilita distribución. Conservar las funciones de Kaito y Accuracy First. Los números corresponden al encargo original.

| Estado | Alcance |
|---|---|
| Aprobado para desarrollo futuro | Recursos, cadencias, análisis local, motor procedural, Estrellas, Aurora, Neko Rain, Gaia original, formato V2, biblioteca, TimePulse, exportación y Splash |
| Investigación autorizada | Cider v2, Music Understanding, Universal 2, recursos de avatares |
| Viabilidad técnica pendiente | BPM y eventos reales, disponibilidad de APIs por sistema, GPU, extensiones, avatares y sus animaciones |
| Condición legal previa | Recursos de terceros, formatos y SDK de avatares, redistribución, exportaciones y derechos sobre medios |

Los requisitos siguientes son objetivos futuros. La implementación comprobada figura en HIBIKI-STATUS.md.

## 11. NUEVO MOTOR DE GESTIÓN DE RECURSOS

Desarrollar progresivamente un sistema de gestión eficiente de recursos.

Objetivos:

- Carga bajo demanda.
- Cachés limitadas.
- Reutilización de texturas.
- Reutilización de búferes.
- Liberación de recursos no utilizados.
- Decodificación progresiva.
- Deduplicación de recursos idénticos.
- Presupuestos de memoria.
- Colas limitadas.
- Eliminación de copias innecesarias.
- Transferencias GPU-GPU cuando resulten viables.

Evitar que varios objetos que utilizan el mismo archivo multimedia mantengan copias innecesarias de sus recursos.

Conservar la independencia de reproducción cuando distintos objetos necesiten posiciones temporales diferentes.

Investigar decodificación acelerada por hardware.

No reducir la calidad de imágenes, vídeos o GIF para aparentar mejoras de rendimiento.

## 12. CADENCIAS DE RENDERIZADO INDEPENDIENTES

Desarrollar un sistema que actualice cada componente únicamente cuando resulte necesario.

Ejemplos:

- Texto estático: cuando cambie.
- Reloj: según su precisión configurada.
- Portada: cuando cambie la canción.
- GIF: según sus fotogramas originales.
- Vídeo: según su cadencia.
- Orbe: según la frecuencia visual necesaria.
- Espectro: según su frecuencia visual necesaria.
- Widgets: según su actividad.
- Fondos procedurales: según su propia cadencia.
- Editor: según sus necesidades de interacción.

No obligar a todos los componentes a actualizarse a la máxima frecuencia de la pantalla.

Mantener la sincronización musical.

Respetar OBS Output y cualquier consumidor activo que necesite seguir recibiendo fotogramas.

Investigar un perfil opcional de ahorro de batería.

## 13. MOTOR AVANZADO DE ANÁLISIS MUSICAL

Investigar y desarrollar progresivamente:

- Detección BPM más estable.
- Detección de transitorios.
- Intensidad RMS.
- Energía de graves, medios y agudos.
- Balance estéreo.
- Centroide espectral.
- Detección de silencio.
- Confianza de las mediciones.
- Seguimiento de fase rítmica.
- Corrección de errores de tempo doble o mitad.
- FFT multirresolución.
- Optimización SIMD.
- Optimización del procesamiento estéreo de macOS.

Mantener el motor clásico como referencia hasta demostrar que cualquier sustitución conserva sus características.

No introducir análisis avanzado como requisito para utilizar el espectro tradicional.

## 14. CIDER API V2

Incorpora al roadmap una renovación de la integración con Cider.

El equipo de Cider ha confirmado al propietario que la información BPM está implementada en su nuevo protocolo v2, aunque todavía no está documentada completamente.

Investiga mediante una instalación autorizada:

- Campo real de BPM.
- Endpoints disponibles.
- Eventos de reproducción.
- Cambios de canción.
- Posición musical.
- Letras sincronizadas por palabra.
- Eventos de AutoMix.
- Crossfade.
- Gapless.
- Información de calidad de audio.
- Autorización local.
- Cola de reproducción.

No inventes endpoints, nombres de campos ni capacidades.

Utiliza las respuestas reales de la API y su documentación oficial.

Desarrolla posteriormente un sistema híbrido:

Cider proporciona información musical disponible.

WirePulse analiza la señal de audio real.

El motor híbrido utiliza ambos datos para mejorar la estabilidad del tempo y la sincronización de animaciones.

Conocer el BPM no equivale a conocer la fase exacta del ritmo.

Mantén compatibilidad con versiones anteriores de Cider cuando resulte viable.

Aplica esta integración en Windows y macOS.

## 15. MUSIC UNDERSTANDING DE APPLE

Investiga el framework Music Understanding disponible en macOS 27.

Evalúa sus capacidades reales para:

- Detección de tempo.
- Pulsos.
- Compases.
- Tonalidad.
- Actividad instrumental.
- Intensidad musical.
- Estructura musical.

Comprueba:

- Compatibilidad con flujos PCM.
- Latencia.
- Consumo de CPU.
- Consumo de RAM.
- Requisitos de hardware.
- Disponibilidad por arquitectura.
- Precisión con audio en directo.
- Condiciones de utilización.

Su adopción estará condicionada a resultados favorables.

No eleves la versión mínima de macOS por esta funcionalidad.

Mantén el motor existente como alternativa para sistemas anteriores.

No sustituyas la captura de metadatos actual por el framework Now Playing, ya que su finalidad principal es publicar sesiones multimedia propias.

## 16. NUEVO MOTOR PROCEDURAL

Desarrollar una infraestructura eficiente para fondos y elementos procedurales.

Investigar:

- Geometría persistente.
- GPU instancing.
- Renderizado por lotes.
- Shaders.
- Reutilización de materiales.
- Reutilización de texturas.
- Cálculos deterministas.
- Descarte de geometría no visible.
- Animaciones independientes.

No adoptar técnicas únicamente porque sean modernas.

Demostrar que aportan mejoras frente a los motores actuales.

## 17. ESTRELLAS RENOVADAS

Evolucionar el fondo de estrellas existente.

Características previstas:

- Movimiento individual.
- Densidad configurable.
- Tamaño configurable.
- Velocidad.
- Dirección.
- Profundidad.
- Opacidad.
- Rotación individual.
- Rotación aleatoria en ambos sentidos.
- Colores personalizados.
- Colores derivados de portadas.
- Reacción musical.

La rotación deberá estar desactivada por defecto para conservar la apariencia de diseños existentes.

Precalcular las propiedades constantes.

Evitar generar aleatoriedad innecesaria en cada fotograma.

## 18. AURORA

Crear un nuevo fondo animado denominado Aurora.

Características:

- Ondas luminosas.
- Movimiento fluido.
- Colores personalizados.
- Colores derivados de portadas.
- Intensidad configurable.
- Ondulación configurable.
- Velocidad.
- Reacción musical opcional.
- Reacción a diferentes frecuencias.

Utilizar shaders procedurales eficientes.

Evitar simulaciones excesivamente costosas.

Permitir combinar Aurora con estrellas y otros fondos cuya compatibilidad haya sido validada.

## 19. NEKO RAIN

Crear un fondo procedural de caras de gatitos.

Utilizar los bocetos originales del propietario como referencia cuando estén disponibles.

Los gatitos estarán compuestos exclusivamente por caras.

No añadir:

- Cuerpos.
- Patas.
- Colas.

Investigar animaciones de ojos, orejas y expresiones.

Permitir personalización y reacción musical.

Reutilizar geometría y recursos compartidos.

Usar exclusivamente las cinco caras originales dibujadas por el propietario, conservando el trazo. No generar gatos nuevos. Mismo movimiento que Estrellas. El boceto de composición muestra las letras en el centro y espectros laterales. Originales locales fuera del paquete en `../Hibiki-Art/Neko-Rain/`.

- `faces.jpg` SHA-256 `62214a024b809882fa48942a526d26f4822c3b7eab09fa1baf5727e0c5053c44`
- `composition.jpg` SHA-256 `4f136f5b4e2f42325bbd4f3483d7b5100111ebac073038e00853c874b460f644`

## 20. GAIA

Crear un fondo tridimensional original denominado Gaia.

Inspiración conceptual: visualizador Gaia de PlayStation 3.

No utilizar código, texturas, modelos ni recursos propietarios de Sony.

Características aprobadas:

- Tierra tridimensional.
- Luna tridimensional.
- Campo estelar procedural.
- Rotación terrestre.
- Órbita lunar animada.
- Iluminación diurna y nocturna.
- Luces de ciudades.
- Atmósfera.
- Cámara cinematográfica.
- Distancia configurable.
- Velocidad de rotación configurable.
- Reacción musical opcional.

Utilizar texturas con licencias verificadas.

Permitir ubicación manual.

Cualquier utilización de ubicación deberá ser opcional, autorizada y procesada localmente.

No incluir información de ubicación en diseños compartidos ni registros públicos.

Reutilizar geometría esférica y componentes gráficos cuando resulte eficiente.

## 21. AVATARES 3D

Crear una futura categoría denominada «Avatares 3D».

La categoría permanecerá deshabilitada hasta que el usuario proporcione los recursos necesarios.

Investigar la compatibilidad técnica con archivos `FFLResHigh.dat` proporcionados manualmente por el usuario.

El archivo no deberá descargarse automáticamente.

No incluir recursos propietarios de Nintendo en:

- Repositorio.
- Instaladores.
- Archivos de prueba.
- Exportaciones.
- Diseños compartidos.

Validar el contenido real del archivo, no únicamente su nombre o extensión.

Investigar por separado la importación de datos individuales de avatares.

La disponibilidad del archivo de recursos no garantiza que contenga todos los datos necesarios para representar un avatar.

No crear avatares de sustitución ni placeholders.

La publicación de esta funcionalidad estará condicionada a una revisión jurídica y técnica favorable.

Utilizar animaciones y componentes originales o debidamente autorizados.

## 22. MOTOR DE ANIMACIONES DE AVATARES

Desarrollar posteriormente animaciones para:

- Baile.
- Respiración.
- Parpadeo.
- Reposo de pie.
- Reposo sentado.
- Dormir.
- Despertar.
- Estirarse.
- Saltos sincronizados con graves.
- Expresiones faciales.

Permitir transiciones suaves entre estados.

Investigar estados automáticos según actividad musical.

Permitir configuración manual de animaciones, velocidad, intensidad, tamaño y rotación.

Los tiempos exactos de transición deberán definirse mediante pruebas y decisiones posteriores.

No copiar directamente animaciones propietarias.

## 23. NUEVO FORMATO .WIREPULSE V2

Rediseñar el sistema de almacenamiento de diseños.

Objetivos:

- Validación estricta del formato.
- Integridad de recursos.
- Compatibilidad con versiones anteriores.
- Protección contra archivos malformados.
- Protección contra rutas inseguras.
- Límites de tamaño.
- Límites de recursos.
- Guardado atómico.
- Recuperación ante errores.
- Identificación fiable de versiones.

No considerar la extensión `.wirepulse` como prueba de autenticidad.

No considerar un hash de integridad como prueba de que un archivo es seguro.

Los diseños antiguos deberán poder importarse mediante una ruta segura de compatibilidad.

Mostrar una advertencia cuando se importe un formato anterior o un archivo de procedencia desconocida.

No ejecutar widgets de terceros automáticamente durante la importación.

No sobrescribir el archivo original durante una conversión.

## 24. BIBLIOTECA DE ESCRITORIOS

Crear una biblioteca de diseños guardados.

Características:

- Visualización de escritorios.
- Miniaturas.
- Nombre.
- Fecha de modificación.
- Selección.
- Apertura.
- Organización.
- Restauración.
- Exportación.

Cargar recursos bajo demanda.

Evitar mantener todos los escritorios simultáneamente en memoria.

La interfaz definitiva se diseñará posteriormente.

## 25. TIMEPULSE

Crear un sistema de historial de diseños inspirado conceptualmente en Time Machine.

Nombre: TimePulse.

Características:

- Máximo de cinco snapshots por escritorio.
- Creación de snapshots al guardar cambios persistentes reales.
- Comparación con el estado anterior.
- Descarte de snapshots idénticos.
- Eliminación del snapshot más antiguo al superar el límite.
- Fecha y hora.
- Miniaturas.
- Vista previa.
- Restauración.

Comparar:

- Posiciones.
- Dimensiones.
- Rotaciones.
- Colores.
- Propiedades.
- Capas.
- Objetos añadidos.
- Objetos eliminados.
- Cambios de recursos multimedia.

Ignorar movimientos generados exclusivamente por animaciones o música.

Investigar almacenamiento de recursos compartidos mediante hashes de contenido.

No duplicar innecesariamente imágenes y vídeos entre snapshots.

Eliminar recursos únicamente cuando no exista ninguna referencia válida a ellos.

## 26. EXPORTACIÓN Y COMUNIDAD

Al exportar un escritorio, preguntar si el diseño será:

- Para uso personal.
- Para compartir con la comunidad.

La exportación para compartir deberá permitir generar:

- Archivo `.wirepulse`.
- Captura del diseño.
- GIF animado o vídeo corto.
- Nombre.
- Descripción.
- Etiquetas.

Generar las previsualizaciones directamente desde el renderizador.

No capturar ventanas externas, notificaciones ni información privada.

Permitir revisar los archivos antes de compartirlos.

No incluir automáticamente contenido musical protegido, recursos propietarios ni credenciales.

Preparar la integración con el futuro servidor oficial de Discord de WirePulse.

No publicar archivos automáticamente.

No crear un servicio remoto innecesario.

## 27. PERSONALIZACIÓN DEL SPLASH SCREEN

Nueva funcionalidad aprobada para Hibiki.

Permitir al usuario personalizar la pantalla de inicio de WirePulse.

## Texto personalizado

Permitir modificar el texto mostrado durante el inicio.

Características:

- Texto introducido por el usuario.
- Compatibilidad con Unicode.
- Validación de longitud.
- Adaptación al espacio disponible.
- Conservación de la estética general.
- Restauración del texto original.

## Icono personalizado

Permitir seleccionar una imagen o icono personalizado.

Investigar compatibilidad con:

- PNG.
- JPEG.
- WebP.
- ICO, cuando resulte apropiado.

Conservar transparencia cuando el formato lo permita.

Mantener la relación de aspecto.

No deformar la imagen.

No modificar el icono real del ejecutable, del instalador ni la identidad del programa en el sistema operativo.

La personalización afectará únicamente al Splash Screen.

## Sonido personalizado

Permitir seleccionar un archivo de audio para reproducir durante el inicio.

Investigar formatos compatibles con los decodificadores existentes:

- WAV.
- MP3.
- AAC.
- FLAC.
- OGG.

No incorporar bibliotecas adicionales únicamente para ampliar esta lista.

Permitir:

- Escuchar una vista previa.
- Ajustar el volumen.
- Desactivar el sonido.
- Restaurar el sonido original.

No bloquear el inicio del programa esperando a que termine el sonido.

No retrasar la aparición de la aplicación debido a la reproducción de audio.

## Gestión de recursos

Guardar los recursos personalizados mediante el sistema de configuración local.

Evitar depender permanentemente de la ubicación original del archivo.

Validar formatos, tamaños, dimensiones y duración.

Aplicar límites razonables.

No ejecutar archivos ni interpretar contenido activo.

Si un recurso personalizado está dañado o no está disponible, utilizar el recurso original correspondiente.

## Interfaz

Añadir posteriormente una sección de personalización del Splash Screen en Ajustes.

Incluir:

- Vista previa.
- Personalización del texto.
- Selección de icono.
- Selección de sonido.
- Volumen.
- Restauración individual.
- Restauración completa.

Mantener los recursos originales de WirePulse como configuración predeterminada.

Los sonidos originales creados por el propietario en Logic Pro deberán conservarse.

## Rendimiento

La personalización no deberá aumentar significativamente el tiempo de inicio.

No mantener recursos del Splash Screen en memoria una vez finalizado.

No utilizar servicios externos.

Esta configuración será personal y local.

No incluirla automáticamente en archivos `.wirepulse` destinados a compartir escritorios.

Implementar esta funcionalidad en Windows y macOS.

## 28. MACOS INTEL Y UNIVERSAL 2

Syphon queda limitado a Apple Silicon por decisión del propietario. En Intel omitir la integración y sus controles. Esta excepción prevalece sobre la paridad general.

Investigar la generación de binarios compatibles con:

- ARM64.
- x86_64.

Objetivo preferente: distribución Universal 2.

Mantener macOS 14.2 como versión mínima para ambas arquitecturas.

Investigar:

- Xcode.
- Swift.
- Metal.
- Accelerate.
- Dependencias.
- Extensiones de Finder.
- Firma.
- DMG.
- ZIP.
- Actualizador.

Comprueba que todas las dependencias necesarias admiten ambas arquitecturas.

No declares compatibilidad Intel únicamente porque el binario compile.

El MacBook Pro de 2012 del propietario no puede ejecutar oficialmente la versión mínima requerida.

Distingue compilación cruzada, inspección de binarios y validación física.

No contrates servicios de notarización ni certificados de pago.

Durante Prototype 001 realiza únicamente la investigación inicial y, si resulta viable, una compilación local de comprobación.

## 30. FUNCIONALIDADES DESCARTADAS

No desarrollar durante Hibiki:

- Minijuego secreto.
- Código Konami.
- Sistema de juego musical con mando.
- Avatares de sustitución.
- Compatibilidad con macOS Catalina.
- Liquid Glass como rediseño general.
- Receptor Bluetooth nuevo para macOS.
- Receptor AirPlay propio para macOS.
- Modelos de IA externos para análisis musical.
- Servicios de pago obligatorios.

Conservar las funcionalidades existentes que ya estén operativas.

## 31. SEGURIDAD Y CUMPLIMIENTO LEGAL

Aplica todas las directrices establecidas durante Kaito.

Especialmente:

- Mínimo privilegio.
- Aislamiento de widgets.
- Validación de archivos.
- Guardado atómico.
- Credenciales en almacenes nativos.
- Dependencias justificadas.
- Firmas de actualizaciones estables.
- Privacidad.
- Licencias.
- SBOM.
- THIRD-PARTY-NOTICES.
- Protección contra archivos maliciosos.

No reincorpores dependencias retiradas por problemas legales.

No distribuyas recursos propietarios de terceros sin autorización.

No eludas medidas de protección de contenido.

Mantén separadas las claves de firma de los checkpoints de desarrollo.

## 32. ROADMAP DE PROTOTIPOS

Utiliza inicialmente esta planificación, ajustándola cuando las dependencias técnicas lo justifiquen.

| Prototipo | Objetivo principal |
|---|---|
| 001 | Foundation, Performance Lab y optimizaciones iniciales |
| 002 | Gestión de memoria y multimedia |
| 003 | Fondos procedurales, Estrellas, Aurora y Neko Rain |
| 004 | Pulsos opcionales y velocidad de Cider v2 |
| 005 | Análisis de energía estéreo, clave Camelot de Cider, paletas independientes y preajuste de Aurora |
| 006 | Completar controles visuales y cadencias independientes |
| 007 | Infraestructura 3D |
| 008 | Gaia |
| 009 | Investigación técnica y legal de avatares |
| 010 | Avatares 3D obligatorios |
| 011 | Motor de animaciones |
| 012 | Formato .wirepulse V2 |
| 013 | Biblioteca de escritorios |
| 014 | TimePulse |
| 015 | Exportación y comunidad |
| 016 | Personalización del Splash Screen |
| 017 | Universal 2 y paridad |
| 018 | Optimización final y auditoría |

Esta numeración es orientativa.

No es obligatorio completar una funcionalidad en un único prototipo si su complejidad requiere varias entregas.

No avances automáticamente al siguiente prototipo.
