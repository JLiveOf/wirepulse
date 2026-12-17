# WIREPULSE 6.0.0 HIBIKI
## HIBIKI OPTIMIZATION PASS

Incorpora las siguientes tecnologías, técnicas y objetivos al roadmap de optimización de WirePulse 6.0.0 Hibiki.

Registra estas tareas en la documentación persistente del proyecto para que puedan recuperarse en futuras sesiones de desarrollo.

**No comiences todavía esta ronda de optimización.**

La filosofía de desarrollo de Hibiki sigue siendo:

**PRIMERO AÑADIR FUNCIONALIDADES, DESPUÉS OPTIMIZARLAS. NUNCA AL REVÉS.**

Una vez completadas las funcionalidades obligatorias de Hibiki, incluidos los avatares 3D, comienza esta fase.

# 1. PRIORIDAD DE PLATAFORMAS

Según las pruebas realizadas por el desarrollador, las últimas compilaciones de Hibiki funcionan satisfactoriamente en el MacBook Air M1.

Actualmente, Windows es la plataforma donde se observan mayores problemas de rendimiento.

Por tanto:

- Prioriza la investigación y optimización del rendimiento en Windows.
- Investiga por qué Windows presenta mayores dificultades que macOS.
- No presupongas que ambas plataformas tienen los mismos cuellos de botella.
- No traslades automáticamente soluciones de una plataforma a otra.
- Conserva el buen funcionamiento actual de macOS.
- Aplica optimizaciones en macOS cuando exista un beneficio medible.
- Verifica también la compatibilidad con macOS Intel.
- Mantén la paridad funcional entre plataformas.

Linux permanece pausado hasta nuevo aviso.

## Equipos de referencia

### Windows

- Intel Core i5-12400F.
- 6 núcleos físicos y 12 hilos.
- NVIDIA GeForce RTX 3050 de 6 GB.
- 16 GB de RAM.

### macOS

- MacBook Air M1.
- 8 núcleos de CPU.
- Arquitectura Apple Silicon.
- Memoria unificada.
- Refrigeración pasiva.

Estos equipos son referencias para las pruebas, no requisitos mínimos ni motivos para limitar la compatibilidad con otros fabricantes.

# 2. INVESTIGACIÓN PREVIA DEL RENDIMIENTO

Antes de implementar optimizaciones, realiza un análisis exhaustivo del rendimiento actual.

Identifica:

- Cuellos de botella de CPU.
- Cuellos de botella de GPU.
- Saturación del hilo principal.
- Saturación de hilos individuales.
- Esperas entre CPU y GPU.
- Bloqueos entre hilos.
- Asignaciones excesivas de memoria.
- Recolecciones de basura en Windows.
- Transferencias redundantes de recursos.
- Decodificación de imágenes, GIF y vídeos.
- Llamadas de renderizado excesivas.
- Problemas de sincronización vertical.
- Problemas de presentación de fotogramas.
- Problemas de composición del escritorio.
- Consumo energético.
- Comportamiento térmico.
- Microtirones.
- Problemas específicos de configuraciones multipantalla.

Utiliza herramientas de diagnóstico adecuadas, incluyendo cuando estén disponibles:

## Windows

- Windows Performance Recorder.
- Windows Performance Analyzer.
- GPUView.
- PresentMon.
- PIX.
- ETW.
- .NET Profiler.
- dotnet-trace.
- dotnet-counters.
- Herramientas de diagnóstico de Visual Studio.

## macOS

- Instruments.
- Time Profiler.
- Metal System Trace.
- Metal GPU Capture.
- Allocations.
- Energy Log.
- Herramientas de diagnóstico de Xcode.

No incorpores todas estas herramientas como dependencias de WirePulse. Utilízalas durante el desarrollo y diagnóstico cuando corresponda.

Establece una referencia de rendimiento antes de modificar el código.

# 3. PARALELIZACIÓN MULTINÚCLEO

Investiga cómo se distribuye actualmente el trabajo de WirePulse entre los núcleos disponibles.

La existencia de múltiples hilos no garantiza que la carga esté correctamente distribuida.

Identifica las tareas que pueden ejecutarse concurrentemente sin comprometer la estabilidad.

## Tareas candidatas

- Captura de audio.
- Procesamiento FFT.
- Análisis del espectro.
- Detección de BPM.
- Detección de golpes musicales.
- Procesamiento de metadatos.
- Sincronización de letras.
- Decodificación de imágenes.
- Decodificación de GIF.
- Decodificación de vídeos.
- Carga de modelos 3D.
- Preparación de animaciones.
- Simulación de partículas.
- Preparación de efectos procedurales.
- Generación de miniaturas.
- Guardado de diseños.
- TimePulse.
- Importación y exportación.
- Preparación de recursos gráficos.

## Windows

Aprovecha, cuando corresponda:

- .NET Task Parallel Library.
- ThreadPool.
- System.Threading.Channels.
- Operaciones asíncronas.
- Colas de trabajo acotadas.
- Procesamiento paralelo.
- SIMD mediante System.Numerics y hardware intrinsics.

## macOS

Aprovecha, cuando corresponda:

- Grand Central Dispatch.
- Swift Concurrency.
- Task Groups.
- Quality of Service.
- Accelerate.
- vDSP.
- SIMD.

## Reglas

- No crees un hilo independiente para cada objeto.
- No fuerces afinidad con núcleos físicos sin evidencia de beneficio.
- No utilices todos los núcleos indiscriminadamente.
- Evita la sobresuscripción de hilos.
- Evita bloqueos innecesarios.
- Evita condiciones de carrera.
- Evita esperas activas.
- Mantén las operaciones de interfaz en sus hilos correspondientes.
- Respeta los requisitos de sincronización de los backends gráficos.
- Prioriza la estabilidad de la captura de audio.
- No bloquees el hilo de renderizado con operaciones de disco.

La finalidad es distribuir mejor el trabajo, no aumentar artificialmente el porcentaje de CPU utilizado.

# 4. ACELERACIÓN MEDIANTE HARDWARE

Aprovecha los componentes especializados del hardware disponibles en cada plataforma.

## Windows

Investiga e implementa cuando exista un beneficio demostrado:

- Direct3D.
- DirectCompute.
- Compute Shaders.
- DXGI.
- Media Foundation.
- Decodificación de vídeo mediante hardware.
- Codificación de vídeo mediante hardware.
- SSE.
- AVX2.
- SIMD.
- Recursos gráficos compartidos.
- Gestión eficiente de VRAM.

## macOS

Investiga e implementa cuando corresponda:

- Metal.
- Metal Compute.
- Accelerate.
- vDSP.
- NEON en Apple Silicon.
- SIMD compatible con Intel.
- VideoToolbox.
- Core Video.
- IOSurface.
- Memoria unificada en Apple Silicon.
- Decodificación y codificación de vídeo mediante hardware.

Prioriza tecnologías independientes del fabricante cuando sea posible.

No conviertas CUDA, NVENC, NVDEC u otras tecnologías exclusivas de NVIDIA en requisitos obligatorios.

Aprovecha sus capacidades mediante interfaces compatibles con el sistema cuando resulte adecuado.

Mantén alternativas seguras para equipos que no dispongan de determinadas capacidades de hardware.

# 5. OPTIMIZACIÓN DEL MOTOR GRÁFICO

## 5.1. GPU Instancing

Investiga el uso de GPU Instancing para renderizar grandes cantidades de elementos similares.

Especialmente:

- Estrellas.
- Partículas.
- Neko Rain.
- Elementos repetitivos.
- Componentes procedurales.
- Objetos que compartan geometría y materiales.

Reduce llamadas de renderizado sin alterar el resultado visual.

## 5.2. Batch Rendering

Agrupa operaciones de renderizado compatibles.

Reduce:

- Draw calls.
- Cambios de shaders.
- Cambios de materiales.
- Cambios de texturas.
- Cambios de estado de la GPU.
- Operaciones redundantes.

Respeta el orden de las capas y la composición de transparencias.

## 5.3. Texture Atlas

Investiga la agrupación de texturas pequeñas en atlas.

Utilízala únicamente cuando reduzca operaciones y consumo de recursos.

Evita problemas de:

- Filtrado.
- Bordes.
- Transparencia.
- Resolución.
- Artefactos visuales.
- Contaminación entre texturas.

## 5.4. Compute Shaders

Traslada a la GPU los cálculos que puedan beneficiarse de procesamiento masivamente paralelo.

Candidatos:

- Simulación de partículas.
- Estrellas.
- Aurora.
- Efectos procedurales.
- Deformaciones visuales.
- Chroma Key.
- Determinados cálculos de avatares 3D.

No traslades cálculos pequeños a la GPU si el coste de transferencia y sincronización supera el beneficio.

## 5.5. Chroma Key mediante GPU

Optimiza la eliminación de fondos por color utilizando shaders.

Conserva:

- Color personalizable.
- Tolerancia.
- Suavizado de bordes.
- Despill.
- Transparencias parciales.
- Canal alfa.
- Edición no destructiva.

Evita procesar individualmente todos los píxeles mediante CPU en cada fotograma.

## 5.6. Culling

Evita procesar o renderizar objetos que no contribuyan al resultado visible.

Investiga:

- Frustum Culling.
- Culling de objetos fuera de pantalla.
- Culling de objetos completamente transparentes.
- Culling de capas desactivadas.
- Occlusion Culling cuando sea seguro y beneficioso.

No descartes objetos que puedan contribuir indirectamente mediante sombras, reflejos, filtros, efectos o salidas de captura.

## 5.7. Caché de shaders y pipelines

Reutiliza shaders y pipelines gráficos compatibles.

Evita recompilaciones durante el renderizado.

Investiga Shader Prewarming para reducir tirones al utilizar un efecto por primera vez.

No aumentes excesivamente el tiempo de arranque preparando recursos que posiblemente nunca se utilicen.

# 6. OPTIMIZACIÓN DE AVATARES 3D

Los avatares 3D son una funcionalidad obligatoria de Hibiki.

Una vez implementados correctamente, optimiza su funcionamiento.

Investiga:

- GPU Skinning.
- Animación esquelética eficiente.
- Reutilización de geometría.
- Reutilización de materiales.
- Reutilización de texturas.
- GPU Instancing cuando sea compatible.
- Caché de modelos.
- Frustum Culling.
- Reducción de draw calls.
- Actualización eficiente de huesos.
- Procesamiento paralelo de animaciones.
- Carga asíncrona.
- Compresión de recursos.
- Gestión de memoria gráfica.
- Optimización de transparencias.

Evalúa técnicas de Level of Detail cuando puedan utilizarse sin modificar perceptiblemente la apariencia o mediante una opción autorizada por el usuario.

No reduzcas automáticamente la calidad de los modelos.

No elimines animaciones, materiales ni propiedades para obtener mejores resultados artificialmente.

Comprueba el comportamiento con múltiples avatares simultáneos.

# 7. OPTIMIZACIÓN DE IMÁGENES, GIF Y VÍDEOS

Esta es una de las áreas prioritarias debido a los problemas históricos de rendimiento de WirePulse con recursos de alta resolución.

Conserva todas las optimizaciones realizadas durante Kaito.

Investiga e implementa:

- Deduplicación de recursos mediante hash.
- Caché compartida de texturas.
- Reutilización de imágenes decodificadas.
- Carga bajo demanda.
- Decodificación asíncrona.
- Decodificación anticipada.
- Buffers reutilizables.
- Object pooling cuando esté justificado.
- Caché LRU.
- Límites de memoria de caché.
- Liberación de recursos no utilizados.
- Mipmaps cuando corresponda.
- Actualizaciones parciales de texturas.
- Decodificación de vídeo mediante hardware.
- Codificación de vídeo mediante hardware.
- Transferencias eficientes entre CPU y GPU.

Evita almacenar todos los fotogramas de GIF o vídeos de alta resolución simultáneamente cuando no sea necesario.

Utiliza buffers de fotogramas acotados y estrategias de decodificación progresiva.

Conserva:

- Resolución original.
- Calidad visual.
- Canal alfa.
- Velocidad de reproducción.
- Duración de fotogramas.
- Sincronización.
- Bucles de animación.

No conviertas automáticamente los recursos originales del usuario a formatos con pérdida.

# 8. ZERO-COPY Y TRANSFERENCIAS DE MEMORIA

Investiga la eliminación de copias redundantes entre:

- Memoria de CPU.
- Memoria de GPU.
- Decodificadores de vídeo.
- Motor gráfico.
- Compositor.
- Salidas de captura.
- Sistema de exportación.

## Windows

Investiga:

- DXGI Shared Resources.
- Texturas compartidas.
- Recursos reutilizables de Direct3D.
- Integración eficiente con Media Foundation.
- Transferencias directas compatibles con Spout2.

## macOS

Investiga:

- IOSurface.
- CVMetalTextureCache.
- Core Video.
- Metal.
- Integración con VideoToolbox.
- Transferencias compatibles con Syphon.
- Aprovechamiento de memoria unificada.

No presupongas que memoria unificada significa ausencia automática de copias o sincronizaciones.

Evita descargar recursos desde la GPU hacia la CPU para volver a subirlos inmediatamente cuando exista una alternativa segura.

# 9. GESTIÓN DE MEMORIA

Investiga y optimiza:

- Asignaciones por fotograma.
- Reutilización de buffers.
- Pools de objetos.
- Recursos duplicados.
- Cachés sin límites.
- Fragmentación.
- Fugas de memoria.
- Liberación de texturas.
- Liberación de modelos 3D.
- Liberación de recursos al cambiar de diseño.
- Recursos retenidos por TimePulse.
- Recursos retenidos por la biblioteca de diseños.

## Windows

Presta especial atención a:

- Presión sobre el Garbage Collector.
- Large Object Heap.
- Asignaciones temporales.
- Pausas de recolección.
- Recursos nativos que requieren liberación explícita.
- Uso de ArrayPool y MemoryPool cuando esté justificado.

No fuerces recolecciones de basura periódicas como sustituto de una gestión correcta de memoria.

## macOS

Presta especial atención a:

- Retenciones innecesarias.
- Ciclos de referencias.
- Gestión de recursos Metal.
- Autorelease pools cuando corresponda.
- Presión de memoria.
- Memoria unificada.
- Liberación de recursos asociados a ventanas y pantallas.

Utiliza señales de presión de memoria del sistema para reducir cachés prescindibles de forma segura.

# 10. RENDERIZADO INTELIGENTE

La mejor optimización es evitar trabajo que no necesita realizarse.

## 10.1. Dirty Flags

Identifica qué propiedades, objetos y capas han cambiado.

Evita recalcular elementos cuyo estado permanece idéntico.

## 10.2. Static Layer Caching

Almacena resultados de capas estáticas cuando resulte beneficioso.

Reutilízalos hasta que se produzca un cambio relevante.

## 10.3. Renderizado bajo demanda

Cuando un diseño sea completamente estático, evita renderizar continuamente fotogramas idénticos.

Reanuda el renderizado cuando cambie:

- El diseño.
- Una propiedad.
- La resolución.
- Una pantalla.
- Una animación.
- La reproducción musical.
- Una salida de captura.
- Cualquier elemento que afecte al resultado visible.

## 10.4. Detección de inactividad musical

Reduce cálculos relacionados con el audio cuando no exista actividad suficiente.

No suspendas la captura de manera que impida detectar la reanudación del sonido.

No modifiques la calibración del espectro ni del pulso heredados de Kaito.

## 10.5. Procesamiento basado en eventos

Sustituye consultas periódicas innecesarias por eventos nativos cuando estén disponibles.

Especialmente:

- Cambios de reproducción.
- Cambios de metadatos.
- Cambios de dispositivos de audio.
- Conexión y desconexión de pantallas.
- Cambios de resolución.
- Cambios de frecuencia de refresco.
- Cambios de configuración.
- Cambios de energía.
- Cambios de visibilidad.

Evita polling excesivo.

## 10.6. Lazy Loading

Carga funcionalidades y recursos únicamente cuando sean necesarios.

Evita inicializar todos los motores, bibliotecas y recursos durante el arranque si no van a utilizarse.

# 11. DETECCIÓN DE VISIBILIDAD DEL ESCRITORIO

Investiga mecanismos nativos para determinar cuándo el escritorio está cubierto, oculto o no resulta visible.

Permite reducir o suspender el renderizado cuando sea seguro.

Contempla:

- Ventanas maximizadas.
- Aplicaciones a pantalla completa.
- Videojuegos.
- Pantallas apagadas.
- Sesiones bloqueadas.
- Escritorios virtuales.
- Suspensión del sistema.
- Configuraciones multipantalla.

## Excepciones obligatorias

No suspendas el renderizado automáticamente cuando WirePulse esté siendo utilizado mediante:

- Spout2.
- Syphon.
- OBS.
- Captura de pantalla.
- Grabación.
- Exportación de GIF.
- Exportación de vídeo.
- Otras salidas que necesiten fotogramas actualizados.

La detección de software de captura abierto no demuestra necesariamente que exista una captura activa.

Cuando no pueda determinarse de forma fiable si una salida está siendo utilizada, adopta un comportamiento conservador.

# 12. FRAME PACING

No evalúes el rendimiento exclusivamente mediante FPS medios.

Prioriza la estabilidad temporal de los fotogramas.

Investiga:

- Frame pacing.
- Frame scheduling.
- Sincronización vertical.
- Presentación de fotogramas.
- Fotogramas perdidos.
- Fotogramas duplicados.
- Esperas de CPU.
- Esperas de GPU.
- Latencia de presentación.
- Microtirones.
- Colas de presentación.

Objetivos de referencia:

| Frecuencia | Presupuesto por fotograma |
|---|---:|
| 30 FPS | 33,33 ms |
| 60 FPS | 16,67 ms |
| 90 FPS | 11,11 ms |
| 120 FPS | 8,33 ms |
| 144 FPS | 6,94 ms |
| 165 FPS | 6,06 ms |
| 240 FPS | 4,17 ms |

No obligues a todos los dispositivos a alcanzar la frecuencia máxima de su pantalla.

Una frecuencia estable puede proporcionar una mejor experiencia que una frecuencia superior pero irregular.

# 13. DOUBLE BUFFERING Y TRIPLE BUFFERING

Investiga la estrategia actual de buffering de WirePulse.

Evalúa:

- Double buffering.
- Triple buffering.
- Buffers circulares.
- Múltiples fotogramas en vuelo.
- Sincronización mediante fences.
- Reutilización de recursos dinámicos.
- Solapamiento del trabajo de CPU y GPU.

Implementa la estrategia que ofrezca mejores resultados medidos.

No introduzcas triple buffering indiscriminadamente.

Controla especialmente la latencia añadida para evitar perjudicar:

- La sincronización musical.
- La respuesta del espectro.
- Los pulsos.
- Los BPM.
- Las letras sincronizadas.
- La interacción con el editor.

# 14. ADAPTIVE RENDERING

Incorpora un sistema de renderizado adaptativo integrado con Performance Lab.

El sistema debe ajustar el ritmo de renderizado según:

- Actividad del diseño.
- Frecuencia de refresco.
- Objetivo de FPS.
- Presencia de animaciones.
- Actividad musical.
- Visibilidad.
- Estado energético.
- Estado térmico.
- Capturas activas.
- Configuración del usuario.

Ejemplos orientativos:

| Situación | Comportamiento |
|---|---|
| Diseño estático | Renderizado bajo demanda |
| Animaciones ambientales suaves | Frecuencia reducida cuando esté autorizado |
| Reproducción musical | Frecuencia suficiente para mantener fluidez |
| Editor abierto | Priorizar respuesta e interacción |
| Modo máximo rendimiento | Aprovechar la frecuencia disponible |
| Batería baja | Reducir consumo según preferencias |
| Escritorio oculto | Reducir actividad si es seguro |
| Captura activa | Mantener la frecuencia requerida |

Estos comportamientos no deben imponerse sin tener en cuenta las preferencias del usuario.

Utiliza histéresis y transiciones controladas para evitar cambios constantes de frecuencia.

La velocidad de las animaciones debe depender del tiempo transcurrido, no del número de fotogramas renderizados.

# 15. VRR, ADAPTIVE-SYNC Y PROMOTION

Investiga la compatibilidad de WirePulse con tecnologías de frecuencia de refresco variable.

Incluye:

- VRR.
- Adaptive-Sync.
- NVIDIA G-SYNC.
- AMD FreeSync.
- Apple ProMotion.
- Pantallas con frecuencias de refresco dinámicas.

## Windows

Investiga:

- Capacidades de DXGI.
- Flip Model.
- Frame latency waitable objects.
- Modos de presentación.
- Compatibilidad con DWM.
- Detección de capacidades de pantalla.
- Compatibilidad con tearing cuando corresponda.
- Comportamiento del compositor con pantallas VRR.

No fuerces tearing ni modos de presentación exclusivos para un fondo de pantalla.

No modifiques la configuración global de G-SYNC o FreeSync.

No interfieras con el funcionamiento de VRR en videojuegos.

## macOS

Investiga:

- CAMetalDisplayLink.
- Display Link.
- preferredFrameRateRange.
- APIs compatibles con ProMotion.
- Detección de frecuencias de refresco disponibles.
- Sincronización con pantallas externas.
- Compatibilidad con Adaptive-Sync.

Comprueba la disponibilidad de las APIs según la versión de macOS.

Mantén alternativas compatibles con macOS Intel y con sistemas que no dispongan de las APIs más recientes.

## Limitaciones

WirePulse es un fondo de pantalla que convive con el compositor del sistema.

No presupongas que puede controlar directamente la frecuencia física del monitor.

Diferencia entre:

- Frecuencia de renderizado de WirePulse.
- Frecuencia de presentación.
- Frecuencia de refresco física.
- VRR soportado por el monitor.
- VRR realmente activo.

Si el sistema no permite controlar o verificar VRR, informa de ello correctamente.

No presentes los FPS adaptativos como si fueran VRR físico.

La integración de VRR nativo debe considerarse experimental hasta verificar su utilidad real.

Prioriza Frame Pacing, Adaptive Rendering y compatibilidad con ProMotion.

# 16. OPTIMIZACIÓN MULTIPANTALLA

Investiga el comportamiento de WirePulse con pantallas que tengan:

- Diferentes resoluciones.
- Diferentes escalados.
- Diferentes frecuencias de refresco.
- Diferentes capacidades VRR.
- Diferentes orientaciones.
- Diferentes adaptadores gráficos.

Implementa sincronización independiente por pantalla cuando resulte beneficioso.

Evita que una pantalla lenta limite innecesariamente a otra más rápida.

## Pantallas duplicadas

Investiga Shared Scene Rendering.

Reutiliza, cuando sea posible:

- Resultados del renderizado.
- Texturas.
- Procesamiento de audio.
- Estados de animación.
- Modelos 3D.
- Recursos gráficos.

No renderices dos veces una escena idéntica si puede reutilizarse de forma segura.

Respeta las diferencias de resolución, escalado y composición.

## Pantallas independientes

Mantén la independencia de los diseños.

Comparte únicamente recursos que puedan reutilizarse sin alterar su comportamiento.

# 17. OPTIMIZACIÓN DEL AUDIO

Investiga el uso de instrucciones SIMD y bibliotecas aceleradas por hardware.

## Windows

- SSE.
- AVX2.
- System.Numerics.
- Hardware intrinsics.
- Procesamiento vectorizado.

## macOS

- Accelerate.
- vDSP.
- NEON.
- SIMD compatible con Intel.

Evalúa:

- FFT.
- Filtrado.
- Análisis de frecuencias.
- Detección de picos.
- Detección de BPM.
- Procesamiento de muestras.
- Análisis de amplitud.
- Reutilización de resultados entre pantallas.

Evita realizar varias veces el mismo análisis de audio para objetos que puedan compartir resultados.

Utiliza buffers adecuados para procesamiento en tiempo real.

Evita asignaciones, operaciones de disco y bloqueos innecesarios dentro de callbacks de audio.

**No alteres la calibración del espectro ni del pulso de Kaito.**

Compara los resultados de las implementaciones optimizadas con las referencias anteriores.

# 18. GESTIÓN ENERGÉTICA Y TÉRMICA

Incorpora mecanismos de Thermal Awareness y Energy Awareness.

## macOS

Investiga:

- Estado térmico del sistema.
- Quality of Service.
- Estado de batería.
- Modo de bajo consumo.
- Presión de memoria.
- Notificaciones nativas de energía.

Presta especial atención al MacBook Air M1 por su refrigeración pasiva.

## Windows

Investiga:

- Estado de alimentación.
- Estado de batería.
- Modo de ahorro energético.
- Power Throttling.
- EcoQoS para tareas de fondo compatibles.
- Notificaciones nativas de energía.

No modifiques automáticamente los planes globales de energía del usuario.

No desactives protecciones térmicas.

No realices overclocking.

No aumentes prioridades de procesos indiscriminadamente.

Permite reducir trabajo prescindible cuando el sistema esté bajo presión térmica o energética.

No reduzcas silenciosamente la calidad visual.

# 19. PERFILES DE RENDIMIENTO

Incorpora perfiles configurables dentro de Performance Lab.

## Eco

Prioriza:

- Consumo reducido.
- Autonomía.
- Temperatura.
- Menor actividad de CPU y GPU.

Objetivo orientativo: 30 FPS cuando resulte adecuado.

## Equilibrado

Prioriza:

- Fluidez.
- Estabilidad.
- Consumo razonable.

Objetivo orientativo: 60 FPS cuando el dispositivo pueda mantenerlos.

## Rendimiento

Prioriza:

- Fluidez máxima.
- Frecuencia de refresco disponible.
- Respuesta visual.

No fuerces frecuencias superiores a las necesarias o compatibles.

## Personalizado

Permite configurar individualmente:

- Límite de FPS.
- FPS adaptativos.
- Comportamiento con batería.
- Comportamiento con escritorio oculto.
- Comportamiento durante videojuegos.
- Renderizado bajo demanda.
- Comportamiento de capturas.
- Adaptación térmica.

Los perfiles no deben cambiar silenciosamente la resolución de imágenes, la calidad de modelos ni la estética del diseño.

# 20. CONVIVENCIA CON VIDEOJUEGOS

WirePulse debe funcionar correctamente mientras el usuario juega.

Investiga mecanismos para reducir su impacto cuando se ejecuten aplicaciones gráficamente exigentes.

Evalúa:

- Contención de GPU.
- Consumo de VRAM.
- Consumo de CPU.
- Frecuencia de renderizado.
- Aplicaciones a pantalla completa.
- Aplicaciones sin bordes.
- Presión de memoria.
- Capturas activas.

Permite configurar si WirePulse debe:

- Continuar funcionando normalmente.
- Reducir sus FPS.
- Reducir trabajo prescindible.
- Suspender el renderizado cuando sea seguro.

No interfieras con:

- Sistemas antitrampas.
- G-SYNC.
- FreeSync.
- VRR.
- HDR.
- Configuración gráfica del videojuego.
- Prioridades de procesos externos.

No inyectes código en videojuegos ni inspecciones su memoria.

# 21. PERFORMANCE LAB AVANZADO

Amplía Performance Lab para que permita identificar problemas reales de rendimiento.

Incorpora métricas fiables de:

- FPS medios.
- FPS actuales.
- Frame time.
- Percentil P95 de frame time.
- Percentil P99 de frame time.
- 1% lows.
- Fotogramas perdidos.
- Fotogramas duplicados.
- Tiempo de CPU por fotograma.
- Tiempo de GPU por fotograma.
- Uso total de CPU.
- Uso de CPU del proceso.
- Uso de memoria RAM.
- Uso de memoria gráfica cuando esté disponible.
- Cantidad de texturas.
- Cantidad de recursos cargados.
- Draw calls cuando puedan medirse.
- Objetos activos.
- Avatares 3D activos.
- Backend gráfico.
- Frecuencia de refresco por pantalla.
- Objetivo de FPS.
- Estado de Adaptive Rendering.
- Estado térmico.
- Estado energético.
- Estado de las salidas Spout2 y Syphon.

Diferencia correctamente el porcentaje de CPU normalizado respecto al dispositivo completo y el porcentaje relativo a un núcleo.

Evita confusiones con el Monitor de Actividad de macOS.

No inventes métricas que no puedan medirse.

La instrumentación no debe introducir una carga significativa que distorsione los resultados.

Conserva la identidad visual y las animaciones de estado de Estadísticas técnicas.

# 22. OPTIMIZACIÓN DE EXPORTACIONES

Aprovecha la aceleración de hardware para generar:

- Capturas.
- GIF animados.
- Vídeos cortos.
- Previsualizaciones de diseños.

Investiga:

- Media Foundation en Windows.
- VideoToolbox en macOS.
- Codificación mediante hardware.
- Buffers compartidos.
- Renderizado fuera de pantalla.
- Procesamiento asíncrono.
- Reutilización de fotogramas.
- Exportación progresiva.

No bloquees el editor durante una exportación.

Permite cancelar operaciones largas.

No sacrifiques calidad ni transparencia sin informar al usuario.

Ten en cuenta que la aceleración de vídeo mediante hardware depende del formato y del dispositivo. No presupongas que también acelera la codificación de GIF.

# 23. BENCHMARKS REPRODUCIBLES

Crea escenarios de prueba representativos.

## Escenario A: diseño básico

- Espectro.
- Pulso.
- Portada musical.
- Información de reproducción.

## Escenario B: diseño con imágenes

- Múltiples imágenes.
- Recursos de alta resolución.
- Transparencias.
- Chroma Key.

## Escenario C: diseño animado

- GIF.
- Vídeos.
- Estrellas.
- Aurora.
- Neko Rain.

## Escenario D: diseño 3D

- Un avatar 3D.
- Múltiples avatares.
- Animaciones.
- Materiales y texturas.
- Reacción musical.

## Escenario E: multipantalla

- Pantallas duplicadas.
- Pantallas independientes.
- Diferentes resoluciones.
- Diferentes frecuencias.

## Escenario F: retransmisión

- Spout2 en Windows.
- Syphon en macOS.
- Captura mediante OBS.
- Escritorio oculto durante captura.

## Escenario G: estrés

- Diseños complejos.
- Cambios frecuentes de canción.
- Cambios de diseño.
- Importación de recursos.
- Sesiones prolongadas.
- Límite de objetos admitido.

Registra resultados antes y después de cada optimización importante.

Mantén condiciones comparables:

- Mismo diseño.
- Misma resolución.
- Mismos ajustes.
- Mismo audio de referencia.
- Misma frecuencia objetivo.
- Condiciones térmicas razonablemente equivalentes.

No utilices resultados de máquinas virtuales como sustituto de pruebas físicas de rendimiento.

# 24. ORDEN DE PRIORIDAD

## Prioridad 1 — Windows

- Investigar diferencias de rendimiento respecto a macOS.
- Identificar cuellos de botella reales.
- Analizar el hilo principal.
- Analizar la recolección de basura.
- Revisar la presentación mediante Direct3D y DXGI.
- Revisar transferencias CPU-GPU.
- Revisar gestión de imágenes, GIF y vídeos.
- Mejorar Frame Pacing.
- Eliminar trabajo redundante.

## Prioridad 2 — Arquitectura y recursos

- Paralelización multinúcleo.
- Reutilización de texturas.
- Deduplicación de recursos.
- Zero-copy.
- Gestión de memoria.
- Procesamiento basado en eventos.
- Renderizado inteligente.

## Prioridad 3 — GPU

- GPU Instancing.
- Batch Rendering.
- Compute Shaders.
- GPU Skinning.
- Chroma Key acelerado.
- Culling.
- Caché de shaders y pipelines.

## Prioridad 4 — Adaptación al hardware

- Adaptive Rendering.
- Perfiles de rendimiento.
- Gestión térmica.
- Gestión energética.
- Optimización multipantalla.
- Compatibilidad con ProMotion.
- Decodificación y codificación mediante hardware.

## Prioridad 5 — Tecnologías experimentales

- VRR nativo.
- Adaptive-Sync.
- G-SYNC.
- FreeSync.
- Técnicas avanzadas de presentación.
- Compresión de texturas cuando no comprometa la calidad.
- Estrategias avanzadas de buffering.

Este orden es orientativo y debe adaptarse a los cuellos de botella encontrados durante las mediciones.

# 25. REGLAS INNEGOCIABLES

Durante toda la ronda de optimización:

- No modificar la estética de WirePulse.
- No modificar la calibración del espectro.
- No modificar la calibración del pulso.
- No perjudicar la sincronización musical.
- No reducir silenciosamente la calidad visual.
- No eliminar funcionalidades.
- No introducir dependencias injustificadas.
- No reescribir todo el motor sin evidencia de necesidad.
- No abandonar tecnologías nativas.
- No optimizar sin medir.
- No presentar estimaciones como resultados reales.
- No considerar mayor consumo de CPU o GPU como una mejora por sí mismo.
- No sacrificar estabilidad por FPS.
- No introducir riesgos de seguridad.
- No romper la retrocompatibilidad.
- No perjudicar Spout2 ni Syphon.
- No deteriorar el buen rendimiento actual de macOS.
- No reactivar el desarrollo de Linux sin autorización.

Si una técnica no proporciona un beneficio medible, no la incorpores únicamente porque sea tecnológicamente avanzada.

Documenta las técnicas descartadas y el motivo.

# 26. CRITERIOS DE FINALIZACIÓN

Hibiki Optimization Pass se considerará completado cuando:

- Se hayan investigado los principales problemas de rendimiento de Windows.
- Se hayan identificado y corregido los cuellos de botella relevantes.
- Existan benchmarks comparativos.
- Se haya mejorado la estabilidad de los fotogramas.
- Se hayan reducido operaciones redundantes.
- Se haya optimizado el uso de memoria.
- Se aproveche adecuadamente el hardware disponible.
- Los avatares 3D funcionen de manera estable.
- Las configuraciones multipantalla estén verificadas.
- Performance Lab proporcione información fiable.
- Se conserve la calidad visual.
- Se conserve la calibración musical.
- macOS no presente regresiones significativas.
- Las optimizaciones estén verificadas mediante pruebas funcionales y visuales.

No establezcas objetivos porcentuales arbitrarios antes de obtener las mediciones iniciales.

# 27. INSTRUCCIÓN ACTUAL

Por ahora, registra todas estas tareas en el roadmap persistente de Hibiki.

Comprueba si alguna de estas tecnologías ya está implementada y evita duplicarla.

No comiences la ronda de optimización hasta que se complete la fase de funcionalidades.

Mantén este documento como referencia para futuras sesiones de desarrollo.

**PRIMERO FUNCIONALIDADES.**

**DESPUÉS OPTIMIZACIÓN.**

**WIREPULSE 6.0.0 — HIBIKI OPTIMIZATION PASS**