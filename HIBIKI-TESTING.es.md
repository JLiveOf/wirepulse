# Hibiki · Beta 8 · Revisión humana pendiente

Compilación experimental 58fe917 para Windows x64 y macOS Apple Silicon. El host de Windows sigue incluyendo Avalonia. Instalador sin Authenticode y DMG con firma ad hoc sin notarizar.

## Qué probar

1. Guarda varios cambios de diseño y entra en TimePulse. Comprueba el panel derecho, la malla amarilla y las capas traseras. Selecciona una revisión con música, vídeo y Mii. El frente debe animarse en vivo. Prueba volver sin guardar, restaurar, deshacer y guardar. Las tarjetas del fondo son capturas locales. El tiempo de espera del indicador es limitado.
2. En Exportar, desmarca Letras y compara la grabación, el archivo .wirepulse y el escritorio al terminar. Comprueba PNG, GIF y MP4, incluidos el indicador de carga y la cancelación. Las capas excluidas pueden desaparecer temporalmente del escritorio durante la grabación. Evita hacerlo durante una emisión. No compartas archivos sin revisar la previsualización y los posibles metadatos personales.
3. Prueba la opción del personaje .ffsd. Se incluye solo por selección expresa, separado del archivo de recursos .dat. Al importar puedes conservar el personaje actual. Comprueba el aviso al seleccionar un personaje sin haber elegido los datos.
4. Con el avatar automático alterna entre un navegador reproduciendo vídeo, una aplicación musical y silencio. Comprueba la postura de la tablet y los pulsos de Neko Rain. Desactiva «El avatar y los fondos reaccionan a lo que ves» en Audio para recuperar el comportamiento anterior. El reconocimiento depende de la fuente de reproducción identificada por el sistema.
5. En Gaia observa las rotaciones, horizontes y encuadres laterales durante varias vueltas. La luz usa la posición solar aproximada calculada a partir de UTC. El disco, el encuadre y la órbita lunar son recursos visuales y no representan efemérides precisas.

## Recuperación

Cierra WirePulse y conserva una copia de los diseños recientes. En Windows usa el instalador y preferencias de %LOCALAPPDATA%/WirePulseInstallBackups/Before023. En macOS usa previous.bundle-backup y las preferencias de la carpeta pre023 en ~/Library/Application Support/WirePulseInstallBackups.

---

# Hibiki · Beta 7 · Revisión humana pendiente

Compilación experimental 2c262bd para Windows x64 y macOS Apple Silicon. El paquete de Windows sigue incluyendo 24 DLL de Avalonia en el host, aunque el proceso WinUI 3 de ajustes, exportación y herramientas del editor no incluye ninguna. Queda migrar el host de escritorio, el lienzo, los diálogos auxiliares y sus dependencias. El instalador de Windows carece de firma Authenticode. En macOS la firma es ad hoc, sin notarización.

## Qué probar en cada equipo

1. En el editor cambia una posición, guarda y abre TimePulse. Prueba seis cambios y comprueba que quedan solo cinco estados anteriores. Recorre las tarjetas, restaura una y prueba Deshacer, Cancelar y Guardar. Comprueba también un segundo monitor. Las copias dependen de los recursos locales. Si no se captura la miniatura, la tarjeta indica cuántos objetos contiene.
2. En Ajustes pulsa Exportar. Usa «NekoRain With Mii» y comprueba que el selector propone `NekoRain-With-Mii.wirepulse`. Prueba uso personal y comunidad. En comunidad revisa PNG, GIF y MP4. Compara con el fondo real, incluido el Mii, el espectro y las letras. El vídeo es silencioso. En macOS puede hacer falta permiso de grabación de pantalla. No se incluyen los archivos privados del avatar en el paquete. La vista previa muestra toda la escena, incluida información personal si está visible. Revisa antes de compartir.
3. Activa los viajes de Gaia y observa varias vueltas. Comprueba España, Japón, el centrado al llegar a tierra y la rotación durante el trayecto lunar.

## Recuperación

La biblioteca ya no se muestra. Los paquetes anteriores siguen disponibles con Importar en la carpeta Designs de los datos de WirePulse. Guarda las carpetas Designs y TimePulse antes de revertir. Cierra la aplicación. En Windows usa la copia de %LOCALAPPDATA%/WirePulseInstallBackups/Before022. En macOS restaura previous.bundle-backup como /Applications/WirePulse.app desde la copia pre022 de ~/Library/Application Support/WirePulseInstallBackups.

---

## Informe histórico de la entrega anterior

# Hibiki · Beta 6 · Revisión humana pendiente

La entrega experimental ea35541 se ha instalado en Windows x64 y macOS Apple Silicon. Se verificaron los procesos, la versión, el paquete de Finder y las sumas SHA-256 de los dos archivos publicados. Windows sin firma Authenticode. Aplicación y DMG de macOS con firma ad hoc, sin notarización. Sin pruebas de aceptación, auditoría de seguridad ni validación Intel. No usar como versión estable.

## Qué probar en cada equipo

1. En el editor, coloca Avatar 3D sobre la guía inferior y elige Dormir. Comprueba el apoyo de talón, cadera y brazo en las transiciones y durante varios ciclos. Prueba los tamaños vertical y horizontal. La nueva orientación de Spatial.cpp está ajustada a la vista frontal de Momotaro. No hay un solucionador físico de contactos para todos los modelos y giros.
2. En Ajustes abre Biblioteca, escribe un nombre y pulsa Guardar y vincular. Usa el campo superior también para renombrar. Comprueba que duplicar y eliminar una copia no altera el escritorio. Las miniaturas son esquemas de distribución, no fotografías.
3. Mueve un objeto y guarda desde el editor. Repite seis veces. En TimePulse deben quedar las cinco versiones anteriores más recientes. Cambiar solo el color, el tamaño, el recurso o la rotación actualiza la copia sin crear una versión. El criterio compara identificador y coordenadas X e Y. Restaurar cambia la copia de la biblioteca y desconecta el vínculo. Pulsa Cargar para aplicarla. Cancelar el borrado del historial debe conservarlo.
4. Exporta una copia personal y ábrela en el otro equipo. Comprueba también un diseño antiguo de confianza. La migración no escribe en el original. Si falta un recurso o falla la verificación debe mantenerse la escena previa. Los widgets pueden contener código. La integridad no identifica al autor.
5. Prueba el modo comunitario con contenido de distribución autorizada. Revisa nombres, metadatos de los medios y las salidas PNG, GIF y vídeo breve (AVI en Windows, MP4 en Mac). Se excluyen widgets, textos y fondo del sistema. La vista previa también omite avatares, carátulas, tarjeta y letras. En macOS puede requerir permiso de captura de la ventana aislada. No hay envío automático ni invitación de Discord configurada.

## Formato y límites

LayoutPackage.cs y LayoutPackage.swift guardan un ZIP con layout.json (format wirepulse-layout, version 2), assets/ y un integrity.json que asocia cada ruta regular salvo el propio índice con su SHA-256 hexadecimal en minúsculas. Se admiten manifiestos V1 sin índice. Los límites son 256 objetos, 2048 entradas, 2 GiB de contenido y 2 MiB por manifiesto o índice. Mantén una copia original para las versiones antiguas.

DesignShelf conserva los paquetes en Designs dentro de los datos de WirePulse y actualiza el índice de cada diseño mediante sustitución atómica. Las revisiones son autocontenidas y pueden consumir mucho espacio. No se ha implementado deduplicación entre versiones. ShareDesign prepara las exportaciones. Los datos Mii y su conversor siguen siendo locales.

## Recuperación

Antes de volver a la versión anterior, guarda por separado los diseños nuevos y la carpeta Designs. Cierra la aplicación. En Windows usa la copia del instalador y los ajustes conservados en %LOCALAPPDATA%/WirePulseInstallBackups/Before021. En macOS conserva la aplicación actual aparte y restaura previous.bundle-backup como /Applications/WirePulse.app desde la copia pre021 de ~/Library/Application Support/WirePulseInstallBackups. Ahí se encuentran también las preferencias y los datos anteriores.
