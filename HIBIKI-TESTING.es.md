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
