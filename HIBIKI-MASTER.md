# WIREPULSE 6.0.0 HIBIKI
## MASTER DEVELOPMENT PROMPT

Continúa el desarrollo de WirePulse 6.0.0 Hibiki siguiendo las especificaciones de este documento y las directrices permanentes establecidas en AGENTS.md.

Hibiki debe representar una evolución importante de WirePulse 5 Kaito, ampliando considerablemente las posibilidades creativas, la personalización, la integración musical, la seguridad, la privacidad y la calidad de la experiencia de usuario.

Este documento constituye el roadmap maestro de desarrollo de Hibiki.

# 1. CONTINUIDAD DEL DESARROLLO

Antes de realizar cambios:

- Analiza el estado actual del proyecto.
- Revisa los últimos commits y cambios pendientes.
- Revisa AGENTS.md.
- Identifica las funcionalidades completadas, parcialmente implementadas y pendientes.
- Conserva el trabajo realizado durante los prototipos anteriores.
- No vuelvas a implementar funcionalidades que ya funcionan correctamente.
- No reviertas cambios válidos realizados anteriormente.
- No mezcles accidentalmente el desarrollo de Kaito, Hibiki y BluePulse.
- Evita operaciones destructivas de Git.
- Mantén un registro actualizado del progreso.
- Comprueba que las funcionalidades consideradas terminadas realmente funcionan.

Utiliza el código fuente actual como fuente de verdad sobre el estado de implementación.

Este documento establece los objetivos finales, no presupone que todas las funcionalidades estén pendientes.

# 2. FILOSOFÍA OBLIGATORIA DE DESARROLLO

**PRIMERO AÑADIR FUNCIONALIDADES, DESPUÉS OPTIMIZARLAS. NUNCA AL REVÉS.**

Esta es la filosofía principal de desarrollo de Hibiki.

Durante la primera fase:

- Prioriza la incorporación de funcionalidades.
- No desperdicies tiempo en optimizaciones prematuras.
- No realices reescrituras arquitectónicas innecesarias.
- Conserva todas las optimizaciones válidas heredadas de Kaito.
- Evita introducir regresiones graves de rendimiento.
- Diseña funcionalidades modulares y mantenibles.
- Facilita su posterior optimización.
- No recortes funcionalidades por preocupaciones de rendimiento que todavía no se han medido.

Una vez completadas las funcionalidades previstas, comienza una fase específica de optimización, estabilidad, seguridad y pulido.

La seguridad, la privacidad y la integridad de los datos deben respetarse desde el primer momento.

No confundas evitar optimizaciones prematuras con permitir código inseguro, pérdidas de información, fugas de memoria evidentes o implementaciones deliberadamente deficientes.

# 3. PLATAFORMAS ACTIVAS

## 3.1. Windows

Mantener una experiencia nativa mediante WinUI y los backends gráficos actuales.

Conservar:

- Integración nativa con Windows.
- Animaciones de interfaz.
- Gestión de ventanas.
- Aceleración gráfica.
- Captura de audio.
- Integración musical.
- Compatibilidad multipantalla.
- Salida Spout2.
- Integraciones existentes con OBS.

## 3.2. macOS

Mantener una experiencia nativa mediante SwiftUI, AppKit y Metal.

Incorporar obligatoriamente compatibilidad con procesadores Intel.

- Utilizar el mismo requisito mínimo de macOS para Intel y Apple Silicon.
- No imponer macOS Catalina como requisito específico.
- Revisar la compatibilidad de las dependencias.
- Preparar compilaciones compatibles con ambas arquitecturas.
- Verificar las diferencias de comportamiento entre Intel y Apple Silicon.
- Conservar las integraciones nativas.
- Conservar los gestos del trackpad y las interacciones hápticas existentes.
- Mantener la salida Syphon.
- Conservar las capacidades existentes de detección de audio AirPlay.

No simules tecnologías de Windows dentro de macOS cuando exista una alternativa nativa adecuada.

## 3.3. Linux

El desarrollo de Linux queda pausado hasta nuevo aviso.

- No implementar nuevas funcionalidades de Hibiki para Linux.
- No generar nuevos prototipos de Linux.
- No utilizar GitHub Actions para compilaciones de Linux durante esta etapa.
- Conservar su código fuente.
- No eliminar sus componentes ni infraestructura.
- No dificultar una futura reanudación del desarrollo.

Linux permanece en WirePulse 5.3.7 Kaito hasta que el desarrollador decida reactivar su desarrollo.

La pausa no implica el abandono definitivo de la plataforma.

## 3.4. Paridad

Windows y macOS deben mantener la mayor paridad funcional posible.

La interfaz debe respetar las convenciones nativas de cada sistema operativo.

No es necesario que ambas plataformas sean visualmente idénticas, pero sí que proporcionen funcionalidades y experiencias equivalentes.

# 4. FUNCIONALIDADES FUERA DEL ALCANCE

No implementar en Hibiki 6.0.0:

- BluePulse, aplazado a WirePulse 6.1.0.
- Receptor Bluetooth nativo para macOS.
- Minijuego secreto de ritmo, descartado.
- Rework completo del editor, ya realizado durante Kaito.
- Nuevas funcionalidades para Linux.

BluePulse debe permanecer separado del desarrollo principal de Hibiki.

No elimines funcionalidades existentes de Kaito por el hecho de que sus futuras ampliaciones estén fuera del alcance de Hibiki.

# 5. NUEVOS ELEMENTOS VISUALES

Amplía las posibilidades creativas del editor mediante nuevos elementos visuales.

Todos deben integrarse, cuando corresponda, con:

- Sistema de objetos existente.
- Capas.
- Posicionamiento.
- Escalado.
- Rotación.
- Propiedades del editor.
- Colores y gradientes.
- Animaciones.
- Reacción al audio.
- Guardado de diseños.
- Exportación e importación.
- Configuración multipantalla.
- Deshacer y rehacer.
- TimePulse.
- Biblioteca de diseños.
- Spout2 y Syphon.

No reconstruyas innecesariamente el editor para incorporar estos elementos.

## 5.1. Estrellas

Incorporar un sistema de estrellas personalizable.

Permitir configurar:

- Cantidad.
- Tamaño.
- Distribución.
- Color.
- Opacidad.
- Brillo.
- Velocidad.
- Movimiento.
- Parpadeo.
- Profundidad visual.
- Reacción al audio.
- Intensidad de reacción musical.

El resultado debe permitir crear ambientes espaciales, nocturnos y abstractos.

## 5.2. Aurora

Incorporar un efecto visual inspirado en las auroras boreales.

Permitir personalizar:

- Colores.
- Gradientes.
- Intensidad.
- Velocidad.
- Movimiento.
- Ondulación.
- Transparencia.
- Reacción al audio.

El movimiento debe ser fluido, orgánico y visualmente agradable.

Evita que el efecto parezca una simple imagen estática desplazándose por la pantalla.

## 5.3. Caras de gato y Neko Rain

Continuar el desarrollo de los elementos visuales relacionados con gatos y Neko Rain.

- Revisa las implementaciones existentes antes de modificarlas.
- Conserva los recursos y animaciones que funcionan correctamente.
- Permite personalizar sus propiedades visuales.
- Integra su comportamiento con el editor.
- Respeta la procedencia y las licencias de los recursos utilizados.
- Documenta adecuadamente la atribución de recursos externos.
- No sustituyas innecesariamente implementaciones ya verificadas.

## 5.4. AVATARES 3D — FUNCIONALIDAD OBLIGATORIA

La incorporación de avatares 3D es una funcionalidad fundamental, necesaria y obligatoria de WirePulse 6.0.0 Hibiki.

No debe descartarse, aplazarse a una versión posterior ni limitarse a una investigación de viabilidad.

### Requisitos funcionales

- Importación de modelos 3D.
- Compatibilidad con formatos abiertos como VRM y glTF/GLB.
- Renderizado con fondo transparente.
- Posicionamiento desde el editor.
- Escalado.
- Rotación.
- Control de orientación.
- Control de perspectiva.
- Integración con el sistema de capas.
- Animaciones de reposo.
- Reproducción de animaciones compatibles con el modelo.
- Reacciones al audio.
- Reacciones al ritmo musical.
- Personalización de iluminación.
- Compatibilidad con múltiples avatares dentro de un mismo diseño.
- Integración con el formato .wirepulse V2.
- Integración con TimePulse.
- Integración con la biblioteca de diseños.
- Compatibilidad con configuraciones multipantalla.
- Compatibilidad con Spout2 y Syphon.
- Compatibilidad con las previsualizaciones generadas para compartir diseños.

### Requisitos técnicos

- Compatibilidad con Windows.
- Compatibilidad con macOS Apple Silicon.
- Compatibilidad con macOS Intel.
- Aprovechamiento de la aceleración gráfica disponible.
- Paridad funcional entre plataformas.
- Validación estricta de los modelos importados.
- Validación de texturas, materiales, animaciones y recursos asociados.
- Protección frente a archivos maliciosos.
- Prohibición de ejecutar scripts arbitrarios procedentes de modelos.
- Respeto de las licencias de los modelos.
- Gestión correcta de memoria.
- Liberación adecuada de recursos gráficos.
- Recuperación segura ante modelos dañados o incompatibles.

Evalúa tecnologías y bibliotecas existentes antes de introducir nuevas dependencias.

Prioriza soluciones mantenibles, con licencias compatibles y soporte real para las plataformas activas.

No implementes un motor 3D completo desde cero si existe una solución adecuada que pueda integrarse con seguridad.

### Filosofía de implementación

Primero consigue que los avatares 3D funcionen correctamente y estén completamente integrados en WirePulse.

Posteriormente, durante la fase de optimización, trabaja sobre:

- Consumo de memoria.
- Rendimiento gráfico.
- Animaciones.
- Utilización de GPU.
- Complejidad de modelos.
- Carga y reutilización de texturas.
- Rendimiento con múltiples avatares.

Si una tecnología presenta dificultades, investiga alternativas hasta encontrar una solución viable.

No utilices la complejidad técnica como motivo para descartar la funcionalidad.

**Hibiki 6.0.0 no podrá considerarse funcionalmente completo ni preparado para su lanzamiento estable hasta que los avatares 3D estén implementados y verificados en las plataformas activas.**

# 6. GAIA

Implementar Gaia como un sistema de elementos visuales y ambientales relacionados con el entorno del usuario.

Integrar:

- Hora local.
- Ciclos de día y noche.
- Amanecer y atardecer.
- Condiciones meteorológicas.
- Cambios ambientales.
- Adaptación de colores.
- Animaciones ambientales.
- Personalización de efectos.

Gaia debe poder funcionar sin acceso obligatorio a la ubicación precisa.

## 6.1. Privacidad

La ubicación debe estar desactivada por defecto.

Antes de acceder a ella:

- Explica por qué se solicita.
- Explica qué información se utiliza.
- Solicita consentimiento explícito.
- Permite rechazar el permiso.
- Ofrece ubicación aproximada.
- Ofrece selección manual de ciudad.
- Utiliza los mecanismos de permisos nativos del sistema operativo.

No solicites más información de la necesaria.

No almacenes historiales innecesarios de ubicación.

No envíes coordenadas precisas a servicios externos salvo que resulte imprescindible para una funcionalidad autorizada y se informe claramente al usuario.

Permite revocar el consentimiento desde los ajustes.

## 6.2. Protección durante retransmisiones

Gaia debe detectar localmente la presencia de aplicaciones de retransmisión o captura relevantes, incluyendo:

- OBS Studio.
- Streamlabs.
- XSplit.
- Otras aplicaciones equivalentes que puedan identificarse de forma fiable.

La detección debe respetar el principio de mínimo privilegio.

No inspecciones información privada de otras aplicaciones.

No asumas que tener OBS abierto significa necesariamente que el usuario está retransmitiendo.

Contempla dos situaciones:

1. El usuario intenta activar la ubicación mientras existe software de retransmisión abierto.
2. Gaia tiene acceso a la ubicación y posteriormente se abre software de retransmisión.

### Aviso aprobado

**Tu ubicación podría quedar expuesta**

WirePulse ha detectado una aplicación de retransmisión o captura de pantalla.

Al activar las funciones de ubicación de Gaia, algunos elementos de tu escritorio podrían revelar información sobre dónde te encuentras.

Si estás retransmitiendo, especialmente ante una audiencia numerosa, te recomendamos mantener la ubicación desactivada o utilizar una ubicación aproximada.

Botones:

- Mantener desactivada.
- Usar ubicación aproximada.
- Activar igualmente.

Adapta los botones cuando la ubicación ya esté activada.

La opción segura debe ser la predeterminada.

Evita mostrar el aviso repetidamente durante una misma situación si el usuario ya ha tomado una decisión informada.

## 6.3. Protección al compartir diseños

Los diseños compartidos no deben incluir:

- Coordenadas personales.
- Ubicación precisa del usuario.
- Credenciales.
- Tokens.
- Rutas personales innecesarias.
- Información privada de la configuración local.

Revisa también las capturas, GIF y vídeos generados para compartir, ya que podrían mostrar información de ubicación visualmente.

# 7. INTEGRACIÓN MUSICAL Y CIDER

## 7.1. Cider API V2

Revisa la integración existente con Cider y su API local.

Aprovecha los datos musicales disponibles cuando sean fiables:

- Título.
- Artista.
- Álbum.
- Portada.
- Estado de reproducción.
- Posición de reproducción.
- Duración.
- BPM.
- Tonalidad.
- Clave musical en formato Camelot.

Comprueba las respuestas reales de la API.

No inventes endpoints, propiedades ni datos.

Ten en cuenta que determinadas propiedades pueden estar disponibles en la API local antes de aparecer en su documentación oficial.

Mantén compatibilidad razonable con versiones anteriores de Cider.

## 7.2. BPM y sincronización musical

Utiliza los BPM proporcionados por Cider cuando estén disponibles y sean fiables.

Si no están disponibles, utiliza una estimación local únicamente cuando exista suficiente confianza.

Implementa o conserva la posibilidad de sincronizar elementos visuales con el tempo musical.

- La sincronización visual mediante BPM debe estar desactivada por defecto.
- Debe poder activarse desde los ajustes.
- No basta con generar pulsos periódicos basados únicamente en un número de BPM.
- Alinea los pulsos con los golpes reales de la música.
- Corrige progresivamente las desviaciones de fase.
- Evita saltos visuales innecesarios.
- Detén la sincronización cuando la reproducción esté pausada.
- Detén los pulsos artificiales cuando no exista audio suficiente.
- Gestiona correctamente los cambios de canción y tempo.

**No modifiques la calibración del espectro ni del pulso tradicional heredado de Kaito.**

El nuevo sistema debe coexistir con el comportamiento clásico.

## 7.3. Letras y transiciones adaptativas

Revisa los trabajos existentes relacionados con:

- Precisión de las letras sincronizadas.
- Posición real de reproducción.
- Transiciones adaptativas.
- Cambios de canción.
- Pausas.
- Saltos dentro de una canción.
- Reanudación de reproducción.
- Corrección de desfases.

Utiliza el tiempo real de reproducción como referencia cuando esté disponible.

Evita que las letras dependan exclusivamente de temporizadores acumulativos que puedan desviarse.

Conserva las mejoras ya realizadas y verifica su integración con Hibiki.

No introduzcas regresiones en la compatibilidad con proveedores de letras existentes.

# 8. FORMATO .WIREPULSE V2

Rediseñar el sistema de guardado y exportación de diseños mediante una nueva versión del formato .wirepulse.

El formato debe ser:

- Versionado.
- Documentado.
- Seguro.
- Validable.
- Portable.
- Extensible.
- Compatible con Windows y macOS.
- Preparado para futuras versiones.
- Compatible con todos los nuevos elementos visuales, incluidos los avatares 3D.

## 8.1. Seguridad del formato

No confíes en la extensión del archivo como prueba de autenticidad.

Valida estrictamente:

- Identificador del formato.
- Versión.
- Estructura.
- Manifiesto.
- Tipos de datos.
- Tamaños.
- Cantidad de objetos.
- Recursos incluidos.
- Rutas internas.
- Integridad de los recursos.
- Valores fuera de rango.
- Archivos dañados o incompletos.

Protege frente a:

- Path traversal.
- Zip bombs.
- Archivos comprimidos maliciosos.
- Descompresión descontrolada.
- Enlaces simbólicos peligrosos.
- Sobrescritura de archivos externos.
- Recursos excesivamente grandes.
- Referencias a rutas privadas.
- Ejecución arbitraria de código.
- Contenido que no corresponde al formato declarado.

Utiliza mecanismos de integridad apropiados.

Diferencia entre integridad y autenticidad: una suma de comprobación no demuestra por sí sola que un archivo proceda de una fuente fiable.

No introduzcas una falsa sensación de seguridad.

Valida el paquete completo antes de modificar el diseño activo.

Si la importación falla, conserva el estado anterior.

## 8.2. Retrocompatibilidad

Mantener la capacidad de importar diseños de versiones anteriores de WirePulse.

Cuando se importe un diseño antiguo:

- Informa de que pertenece a una versión anterior.
- Explica que puede necesitar una migración.
- Conserva el archivo original.
- Migra los datos de forma segura.
- Evita perder propiedades compatibles.
- Informa de incompatibilidades reales.

No sobrescribas automáticamente el archivo original.

Si el archivo pertenece a una versión futura incompatible, muestra un aviso claro y evita una importación que pueda destruir información.

## 8.3. Diseños procedentes de Internet

Antes de importar un diseño procedente de Internet o de una fuente externa no verificada, informa al usuario de los riesgos.

Utiliza los indicadores de procedencia disponibles en cada sistema cuando sean fiables.

Si no puede determinarse la procedencia, no presentes el archivo como seguro.

La validación de seguridad debe realizarse independientemente de que el usuario acepte el aviso.

Un archivo que no supere la validación debe rechazarse.

La confirmación del usuario no debe permitir saltarse las protecciones del formato.

# 9. BIBLIOTECA DE DISEÑOS

Incorporar una biblioteca local de diseños de WirePulse.

Debe facilitar:

- Guardar diseños.
- Consultar diseños guardados.
- Identificarlos visualmente.
- Renombrarlos.
- Cargarlos.
- Duplicarlos.
- Exportarlos.
- Eliminarlos mediante confirmación.
- Consultar información relevante sobre cada diseño.
- Acceder a su historial de TimePulse.

Utiliza miniaturas o previsualizaciones.

Evita cargar todos los recursos de alta resolución de la biblioteca simultáneamente.

Mantén una separación clara entre el diseño activo y los diseños almacenados.

No permitas que una operación sobre la biblioteca modifique accidentalmente el escritorio activo.

# 10. TIMEPULSE

Implementar TimePulse como un sistema de historial de diseños inspirado en Time Machine.

## 10.1. Snapshots

- Crear snapshots asociados a los diseños.
- Generar un snapshot al guardar cuando se cumpla el criterio de cambios aprobado.
- Mantener un máximo de cinco snapshots por diseño.
- Eliminar automáticamente el snapshot más antiguo cuando se supere el límite.
- Mostrar la fecha y hora de cada snapshot.
- Permitir consultar versiones anteriores.
- Permitir restaurarlas.
- Ofrecer una previsualización cuando sea viable.

## 10.2. Prevención de snapshots innecesarios

Antes de generar un snapshot, compara el diseño con el estado anterior.

La regla aprobada consiste en descartar snapshots cuando ninguna coordenada de los objetos ha cambiado.

Analiza cómo afecta esta regla a cambios de color, recursos, propiedades y otros parámetros.

Si existe un conflicto entre esta regla y la conservación de cambios relevantes, documenta el comportamiento.

No cambies silenciosamente el criterio aprobado.

## 10.3. Restauración

Antes de restaurar un snapshot:

- Identifica el diseño y la fecha seleccionada.
- Explica qué ocurrirá con el diseño actual.
- Solicita confirmación.
- Evita pérdidas accidentales.
- Conserva la integridad de los recursos asociados.

## 10.4. Eliminación del historial

Solicita confirmación antes de eliminar el historial de TimePulse.

La opción segura debe estar seleccionada por defecto.

Utiliza guardado atómico y mecanismos de recuperación frente a escrituras interrumpidas.

# 11. EXPORTACIÓN PERSONAL Y PARA COMPARTIR

Al exportar un diseño, pregunta al usuario cuál es su finalidad.

## 11.1. Uso personal

Generar un archivo .wirepulse adecuado para:

- Copias de seguridad.
- Transferencia entre dispositivos.
- Conservación de diseños.
- Uso personal.

## 11.2. Compartir con la comunidad

Generar un archivo .wirepulse preparado para compartir.

Ofrecer además la posibilidad de generar:

- Una captura de pantalla.
- Un GIF animado.
- Un vídeo corto.

La previsualización debe representar fielmente el diseño.

No debe incluir:

- La interfaz del editor.
- Decoraciones exclusivas del modo editor.
- Información privada.
- Notificaciones del sistema.
- Coordenadas personales.
- Credenciales.
- Información innecesaria sobre el dispositivo.

Informa al usuario de qué datos y recursos se incluirán antes de completar la exportación.

Revisa las restricciones de distribución y licencias de los recursos incorporados, especialmente en modelos 3D, texturas, imágenes y sonidos.

No publiques automáticamente archivos ni contenido en servicios externos.

# 12. COMUNIDAD DE DISCORD

Preparar WirePulse para una futura comunidad de Discord destinada a compartir diseños.

La comunidad debe poder utilizar los archivos .wirepulse y las previsualizaciones generadas por el sistema de exportación.

Cuando exista una dirección oficial confirmada:

- Incorporar un acceso a la comunidad.
- Localizar correctamente sus textos.
- Integrarlo con la experiencia de compartir diseños.

No inventes invitaciones de Discord.

No implementes publicación automática, autenticación ni bots sin autorización específica.

# 13. SPLASH SCREEN PERSONALIZABLE

Permitir que el usuario personalice la pantalla de inicio de WirePulse.

Los elementos personalizables deben incluir:

- Texto.
- Icono o imagen.
- Sonido.

Conservar la pantalla de inicio oficial de Hibiki como configuración predeterminada.

Permitir restaurar los elementos originales individualmente o en conjunto.

Incorporar una previsualización para que el usuario pueda comprobar el resultado sin reiniciar constantemente la aplicación.

## 13.1. Seguridad y comportamiento

- Validar los formatos importados.
- Limitar tamaños y duraciones razonablemente.
- Gestionar correctamente archivos inexistentes o dañados.
- Evitar bloquear el arranque por un recurso personalizado.
- Utilizar la configuración predeterminada como recuperación segura.
- No ejecutar código procedente de recursos importados.
- Respetar las preferencias de audio del usuario.
- Permitir desactivar el sonido.
- Conservar una experiencia de arranque coherente entre plataformas.

Si un recurso personalizado no es compatible, informa al usuario mediante el sistema unificado de avisos.

# 14. SISTEMA UNIFICADO DE AVISOS

Realiza una auditoría exhaustiva de todas las ventanas emergentes, confirmaciones, mensajes informativos, avisos de privacidad y diálogos de error existentes.

No limites la búsqueda a ContentDialog, NSAlert o ShowDialog.

Revisa también ventanas personalizadas, servicios de diálogos, componentes reutilizables, instaladores, bienvenida inicial, actualizador y crash handler.

## 14.1. Avisos existentes que deben revisarse

- Descartar cambios del diseño.
- Cambiar entre pantallas independientes y duplicadas.
- Restablecimiento completo de WirePulse.
- Restablecimiento de todos los ajustes.
- Restablecimiento de una categoría.
- Límite máximo de 256 objetos.
- Intentar importar o exportar con el editor abierto.
- Intentar cambiar el modo multipantalla con el editor abierto.
- Inicio automático de WirePulse.
- Nueva actualización disponible.
- Error durante una actualización.
- Errores al importar recursos.
- Errores al importar diseños.
- Errores al exportar diseños.
- Errores de inicialización.
- Errores del motor gráfico.
- Avisos del modo seguro.
- Avisos del crash handler.

Comprueba cuáles existen en cada plataforma y cuáles utilizan sistemas de presentación diferentes.

No dupliques avisos que ya funcionan correctamente.

## 14.2. Nuevos avisos obligatorios

Incorporar:

- Privacidad de Gaia.
- Exposición de ubicación durante retransmisiones.
- Permiso de ubicación denegado.
- Importación de diseños procedentes de Internet.
- Archivo .wirepulse dañado o manipulado.
- Importación de diseños de versiones anteriores.
- Importación de versiones futuras incompatibles.
- Restauración de snapshots de TimePulse.
- Eliminación del historial de TimePulse.
- Eliminación de diseños de la biblioteca.
- Información incluida al compartir diseños.
- Uso de efectos experimentales cuando corresponda.
- Recursos incompatibles del splash screen.
- Modelos 3D incompatibles.
- Modelos 3D que no superen la validación de seguridad.
- Recursos externos que no puedan distribuirse cuando exista información fiable sobre sus restricciones.

Los avisos deben aparecer únicamente cuando exista una razón real.

## 14.3. Identidad visual

Unificar los avisos mediante cinco categorías:

- ℹ️ Información.
- ⚠️ Advertencia.
- 🔒 Privacidad y seguridad.
- ❌ Error.
- 🗑️ Acción destructiva.

Mantén una identidad coherente sin sacrificar la experiencia nativa.

Utiliza WinUI en Windows y AppKit/SwiftUI en macOS.

Los iconos deben ser reconocibles y consistentes.

Conserva las particularidades visuales aprobadas del crash handler, incluido su emoji triste.

## 14.4. Comportamiento obligatorio

- Mantener paridad textual y funcional.
- Utilizar títulos claros.
- Explicar las consecuencias reales.
- Ofrecer botones comprensibles.
- Seleccionar la opción segura por defecto en acciones destructivas.
- Permitir cancelar cuando sea posible.
- Evitar avisos duplicados.
- Evitar cadenas de ventanas emergentes.
- Evitar interrupciones innecesarias.
- Respetar el idioma configurado.
- Gestionar correctamente el foco de teclado.
- Mantener compatibilidad con tecnologías de accesibilidad.
- Evitar que una ventana aparezca detrás de la aplicación.
- No bloquear innecesariamente el motor de renderizado.

Reutiliza un sistema común de gestión de diálogos cuando resulte adecuado.

No fuerces la misma implementación técnica en ambas plataformas si sus componentes nativos requieren soluciones diferentes.

# 15. AUDITORÍA INTEGRAL DE TEXTOS Y COMUNICACIÓN

Esta tarea es obligatoria y debe aplicarse a toda la aplicación.

WirePulse debe percibirse como un producto terminado dirigido al público general, no como una conversación entre Codex y el desarrollador.

## 15.1. Eliminar textos dirigidos al desarrollador

Busca exhaustivamente cualquier texto visible para el usuario que parezca escrito por Codex mientras se dirigía al creador del proyecto.

Elimina o reescribe:

- Referencias a solicitudes del desarrollador.
- Referencias a conversaciones anteriores.
- Frases como «como solicitaste».
- Explicaciones sobre decisiones tomadas durante el desarrollo.
- Justificaciones internas de implementación.
- Comentarios técnicos innecesarios.
- Referencias a tareas pendientes de Codex.
- Textos provisionales.
- Placeholders.
- Mensajes de depuración visibles accidentalmente.
- Explicaciones que asuman que el usuario conoce el código fuente.

No elimines documentación técnica interna útil simplemente porque esté dirigida al desarrollador.

El objetivo principal son los textos que forman parte de la experiencia pública del producto.

## 15.2. Reescritura orientada al público

Todos los textos deben:

- Ser naturales.
- Ser claros.
- Ser explicativos.
- Ser comprensibles para personas sin conocimientos de programación.
- Mantener un tono profesional y cercano.
- Utilizar terminología consistente.
- Explicar para qué sirve cada función.
- Evitar tecnicismos innecesarios.
- Evitar explicaciones excesivamente largas.
- Evitar afirmaciones ambiguas.
- Evitar promesas que la aplicación no pueda cumplir.

Ejemplos ilustrativos:

Incorrecto:

«Como solicitaste, hemos añadido una opción para sincronizar los pulsos con el BPM».

Correcto:

«Sincroniza los efectos visuales con el ritmo de la música».

Incorrecto:

«Esta implementación utiliza un mecanismo de fallback».

Correcto:

«Si no se detecta el tempo, WirePulse intentará estimarlo».

Incorrecto:

«Hemos corregido el problema que teníamos con las pantallas».

Correcto:

«Se ha mejorado la compatibilidad con múltiples pantallas».

Estos ejemplos no implican que los textos existan literalmente en el código actual.

## 15.3. Alcance de la auditoría

Revisa:

- Pantalla de bienvenida.
- Ajustes.
- Inicio.
- Editor.
- Nombres de categorías.
- Propiedades de objetos.
- Botones.
- Descripciones.
- Tooltips.
- Tutoriales.
- Avisos.
- Confirmaciones.
- Mensajes de error.
- Notificaciones.
- Biblioteca de diseños.
- TimePulse.
- Gaia.
- Avatares 3D.
- Performance Lab.
- Estadísticas técnicas.
- Actualizador.
- Crash handler.
- Modo seguro.
- Instaladores.
- Textos de exportación.
- Textos de importación.
- Traducciones.
- Documentación pública incluida en la aplicación.

## 15.4. Mensajes de error

Siempre que sea posible, un mensaje de error debe explicar:

1. Qué ha sucedido.
2. Qué consecuencias tiene.
3. Qué puede hacer el usuario para solucionarlo.

No muestres excepciones sin procesar como explicación principal para el público general.

Conserva los detalles técnicos en registros, diagnósticos o secciones desplegables.

No expongas credenciales, tokens, rutas privadas innecesarias ni otros datos sensibles.

## 15.5. Traducciones

Revisa todos los idiomas disponibles.

- Evita traducciones literales poco naturales.
- Mantén la terminología consistente.
- Corrige caracteres dañados.
- Comprueba textos sin traducir.
- Comprueba claves de localización visibles accidentalmente.
- Comprueba plurales.
- Comprueba formatos de fechas y números.
- Mantén paridad entre plataformas.

No introduzcas textos nuevos directamente en la interfaz si deben pasar por el sistema de localización existente.

## 15.6. Verificación visual

Realiza comprobaciones visuales de los textos modificados.

Detecta:

- Desbordamientos.
- Truncamientos.
- Botones demasiado pequeños.
- Ventanas con dimensiones insuficientes.
- Problemas de escalado.
- Contraste insuficiente.
- Textos superpuestos.
- Problemas en diferentes idiomas.

No elimines información legal, de seguridad, privacidad o licencias necesaria.

No alteres el comportamiento de las funcionalidades únicamente para simplificar su descripción.

# 16. PERFORMANCE LAB

Incorporar Performance Lab como una herramienta de diagnóstico y evaluación del rendimiento de WirePulse.

Debe permitir comprender cómo afectan los diseños y sus elementos al funcionamiento de la aplicación.

Incluir, cuando puedan medirse de manera fiable:

- FPS.
- Tiempo de renderizado por fotograma.
- Consumo de CPU.
- Consumo de GPU.
- Uso de memoria RAM.
- Uso de memoria gráfica.
- Backend gráfico activo.
- Número de pantallas.
- Resolución de las pantallas.
- Frecuencia de refresco.
- Número de objetos activos.
- Recursos gráficos cargados.
- Imágenes.
- GIF.
- Vídeos.
- Avatares 3D.
- Complejidad del diseño.
- Estado de captura de audio.
- Estado de las salidas Spout2 o Syphon.

No inventes métricas que el sistema no pueda proporcionar.

Indica claramente cuándo una medición no está disponible.

## 16.1. Evaluación del rendimiento

El sistema debe tener en cuenta:

- Frecuencia de refresco de la pantalla.
- Objetivo de FPS configurado.
- Estabilidad de los fotogramas.
- Complejidad del diseño.
- Capacidades del dispositivo.

No utilices exclusivamente una clasificación fija basada en 60 FPS para todos los dispositivos.

Conserva las estadísticas técnicas existentes y sus animaciones de estado.

Performance Lab debe complementar esas estadísticas, no eliminarlas innecesariamente.

## 16.2. Diagnóstico

Permitir identificar qué tipos de recursos o elementos tienen mayor impacto sobre el rendimiento.

Ofrecer recomendaciones comprensibles para el usuario.

No reduzcas automáticamente la calidad visual ni modifiques diseños sin consentimiento.

No introduzcas una carga de diagnóstico que altere significativamente las propias mediciones.

# 17. CONSERVACIÓN DE LA EXPERIENCIA DE KAITO

Hibiki debe conservar las funcionalidades y mejoras válidas de Kaito.

Presta especial atención a:

- Calibración del espectro.
- Calibración del pulso.
- Optimización de imágenes.
- Optimización de GIF.
- Gestión de recursos gráficos.
- Configuración multipantalla.
- Editor nativo.
- Deshacer y rehacer.
- Gestos del trackpad.
- Interacciones hápticas.
- Captura de audio.
- Integración musical.
- Letras sincronizadas.
- Actualizador.
- Modo seguro.
- Crash handler.
- Spout2.
- Syphon.
- Estadísticas técnicas.
- Accesos a GitHub y Ko-fi.

Las decoraciones exclusivas del modo editor deben permanecer exclusivamente dentro del editor.

No deben aparecer en:

- El escritorio final.
- Los diseños exportados.
- Las capturas para compartir.
- Los GIF.
- Los vídeos.
- Las salidas Spout2.
- Las salidas Syphon.

No alteres la estética existente sin una razón funcional o una especificación aprobada.

# 18. SEGURIDAD GENERAL

Aplica seguridad desde el diseño.

## 18.1. Principios

- Mínimo privilegio.
- Validación estricta de entradas.
- Aislamiento de componentes.
- Dependencias justificadas.
- Gestión segura de credenciales.
- Guardado atómico.
- Recuperación ante fallos.
- Protección de información personal.
- Separación entre datos y código ejecutable.

## 18.2. Credenciales

Utiliza almacenes de credenciales nativos cuando corresponda.

No almacenes tokens sensibles en archivos exportables.

No incluyas credenciales en registros de errores.

No publiques secretos en GitHub.

## 18.3. Recursos externos

Valida imágenes, GIF, vídeos, sonidos, modelos 3D, texturas y otros recursos importados.

No permitas que un recurso externo:

- Ejecute código arbitrario.
- Acceda a archivos no autorizados.
- Sobrescriba información del usuario.
- Eluda las restricciones de seguridad.
- Bloquee permanentemente el arranque.
- Provoque una asignación de memoria descontrolada.

Mantén aislados los componentes de terceros cuando corresponda.

## 18.4. Dependencias

Antes de incorporar una dependencia:

- Comprueba su mantenimiento.
- Comprueba su licencia.
- Comprueba su compatibilidad.
- Revisa vulnerabilidades conocidas.
- Justifica su incorporación.
- Evita dependencias innecesariamente grandes.

No introduzcas servicios de telemetría ni recopilación de datos personales sin autorización.

# 19. FASE FINAL DE OPTIMIZACIÓN

Esta fase debe realizarse después de completar las funcionalidades obligatorias.

No la utilices como excusa para retrasar la implementación de nuevas características.

Realiza mediciones antes y después de cada optimización importante.

## 19.1. Áreas prioritarias

- Renderizado de imágenes.
- Imágenes de alta resolución.
- GIF animados.
- Vídeos.
- Avatares 3D.
- Texturas.
- Materiales.
- Animaciones.
- Efectos procedurales.
- Estrellas.
- Aurora.
- Neko Rain.
- Gaia.
- Captura de audio.
- Procesamiento FFT.
- Detección de BPM.
- Sincronización de letras.
- Configuraciones multipantalla.
- Consumo de memoria.
- Utilización de CPU y GPU.
- Arranque.
- Biblioteca de diseños.
- TimePulse.

## 19.2. Reglas de optimización

- No optimices sin medir.
- No alteres la calibración del espectro o del pulso.
- No reduzcas la calidad visual sin autorización.
- No elimines funcionalidades para mejorar artificialmente los resultados.
- Reutiliza recursos cuando sea seguro.
- Evita asignaciones innecesarias por fotograma.
- Evita procesamiento redundante.
- Evita polling innecesario cuando existan eventos nativos.
- Libera recursos que ya no se utilizan.
- Evita bloquear el hilo de interfaz.
- Evita bloquear el hilo de renderizado.
- Comprueba que las optimizaciones no introducen regresiones.

El objetivo es mejorar el rendimiento real manteniendo la experiencia visual.

# 20. TESTING Y VERIFICACIÓN

No consideres una funcionalidad completada únicamente porque compile.

## 20.1. Pruebas funcionales

Verifica:

- Creación de diseños.
- Guardado.
- Importación.
- Exportación.
- Retrocompatibilidad.
- Recuperación ante errores.
- Biblioteca de diseños.
- TimePulse.
- Gaia.
- Privacidad.
- Avatares 3D.
- Estrellas.
- Aurora.
- Neko Rain.
- Splash screen.
- Integración con Cider.
- BPM.
- Letras.
- Configuración multipantalla.
- Spout2.
- Syphon.
- Avisos.
- Traducciones.
- Performance Lab.

## 20.2. Pruebas de seguridad

Incluye pruebas con:

- Archivos dañados.
- Extensiones falsas.
- Manifiestos inválidos.
- Versiones incompatibles.
- Recursos inexistentes.
- Rutas maliciosas.
- Paquetes comprimidos peligrosos.
- Modelos 3D inválidos.
- Valores fuera de rango.
- Operaciones interrumpidas.
- Fallos durante el guardado.
- Intentos de importación con el editor abierto.

Comprueba que una operación fallida no destruya el diseño activo.

## 20.3. Pruebas visuales

Comprueba la aplicación mediante ejecución real y capturas cuando el entorno lo permita.

No te limites a revisar el código de la interfaz.

Verifica:

- Apariencia nativa.
- Animaciones.
- Escalado.
- Alineación.
- Contraste.
- Textos.
- Ventanas.
- Diferentes resoluciones.
- Diferentes idiomas.
- Múltiples pantallas.
- Comportamiento del editor.
- Fidelidad de las exportaciones.
- Fidelidad de las salidas de captura.

## 20.4. Plataformas y arquitecturas

Verifica Windows y macOS.

En macOS, comprueba Apple Silicon e Intel.

Si no existe hardware físico disponible para una arquitectura, diferencia claramente:

- Compilación verificada.
- Pruebas automatizadas verificadas.
- Ejecución real verificada.
- Pruebas físicas pendientes.

No presentes una compilación correcta como prueba de funcionamiento real.

# 21. PROTOTIPOS Y CHECKPOINTS

Continúa utilizando el sistema de prototipos numerados de Hibiki.

Antes de generar uno nuevo:

- Comprueba cuál es el último prototipo existente.
- Incrementa correctamente su numeración.
- Evita sobrescribir prototipos anteriores.
- Mantén identificadores claros.
- Actualiza la información de versión.
- Documenta los cambios incluidos.
- Indica las funcionalidades pendientes.

No conviertas cada prototipo en una versión estable.

Mantén checkpoints recuperables durante el desarrollo.

No utilices GitHub Actions innecesariamente para cada prototipo.

Prioriza compilaciones locales y verificaciones proporcionadas al alcance del cambio.

No utilices las claves de firma de versiones estables para checkpoints experimentales.

No publiques automáticamente una versión estable sin autorización expresa del desarrollador.

# 22. DOCUMENTACIÓN Y COMUNICACIÓN DE PROGRESO

Mantén actualizada la documentación relevante.

Registra:

- Funcionalidades completadas.
- Funcionalidades parcialmente completadas.
- Funcionalidades pendientes.
- Problemas detectados.
- Dependencias incorporadas.
- Decisiones técnicas importantes.
- Limitaciones verificadas.
- Pruebas realizadas.
- Pruebas pendientes.
- Regresiones detectadas.
- Resultados de rendimiento.

Diferencia claramente entre:

- Implementado.
- Compilado.
- Probado.
- Verificado.
- Pendiente de comprobación física.

No declares funcionalidades completadas sin evidencia.

Evita informes excesivamente largos que consuman recursos innecesariamente.

Mantén un resumen de progreso que permita retomar el trabajo después de una interrupción o agotamiento de cuota.

# 23. CRITERIOS DE FINALIZACIÓN DE HIBIKI 6.0.0

Hibiki no podrá considerarse preparado para su lanzamiento estable hasta que:

- Las funcionalidades obligatorias estén implementadas.
- Los avatares 3D funcionen correctamente.
- Gaia esté implementado con sus protecciones de privacidad.
- El formato .wirepulse V2 esté validado.
- Exista retrocompatibilidad con diseños anteriores.
- La biblioteca de diseños funcione.
- TimePulse funcione correctamente.
- La exportación personal y comunitaria esté disponible.
- El splash screen sea personalizable.
- La integración con Cider esté verificada.
- La sincronización mediante BPM funcione correctamente.
- Los nuevos elementos visuales estén integrados.
- Performance Lab esté disponible.
- Los avisos estén unificados.
- La auditoría integral de textos esté completada.
- Las traducciones estén revisadas.
- Windows y macOS mantengan paridad funcional.
- La compatibilidad con macOS Intel esté implementada y verificada.
- Las optimizaciones finales estén realizadas.
- No existan regresiones críticas respecto a Kaito.
- Las comprobaciones de seguridad estén completadas.
- Las pruebas visuales y funcionales estén realizadas.
- El desarrollador haya autorizado el lanzamiento estable.

# 24. DIRECTRIZ FINAL DE EJECUCIÓN

Trabaja de manera autónoma y organizada.

No solicites confirmaciones innecesarias para decisiones técnicas rutinarias que puedan resolverse siguiendo AGENTS.md y este documento.

No interrumpas constantemente el desarrollo para explicar cada pequeño cambio.

Si encuentras un problema:

1. Investiga su causa.
2. Evalúa soluciones.
3. Implementa la solución adecuada.
4. Verifica el resultado.
5. Documenta las decisiones importantes.
6. Continúa con el siguiente objetivo.

Si una tarea queda bloqueada por una limitación real, documenta el bloqueo y continúa con las demás funcionalidades independientes.

No inventes resultados ni ocultes errores.

No descartes funcionalidades obligatorias sin autorización.

No publiques una versión estable prematuramente.

Recuerda permanentemente la filosofía de Hibiki:

**PRIMERO AÑADIR FUNCIONALIDADES.**

**DESPUÉS OPTIMIZARLAS.**

**NUNCA AL REVÉS.**

El objetivo final es entregar una evolución completa, segura, creativa, nativa y cuidadosamente diseñada de WirePulse.

WIREPULSE 6.0.0 — HIBIKI
