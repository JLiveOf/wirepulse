# WirePulse 5.3.0 · Informe de desarrollo y pruebas

## Checkpoints

- [Experimental 001](https://github.com/JLiveOf/wirepulse/releases/tag/v5.3.0-exp.001), commit `4522f5dbb519f24bffffb9c4e5109f1460fe31b9`. Acciones de Ko-fi y reporte en la barra lateral, integración de supporters y workflows de activación manual.
- Experimental 002, commit `d504aaf1afda9d4791d884743d8759842e40107b`. Iconos propios de Ko-fi y GitHub, versión instalada abajo a la derecha y referencia actualizada en el tutorial. Está instalado en Windows con copia recuperable de la instalación anterior.
- Experimental 003. Fondo de marca en las páginas nativas de Inno Setup con compiladores 6.7 o posteriores y script para generar el DMG con una ventana real del Finder. Los binarios experimentales usan números semánticos sin relleno, como `5.3.0-exp.3`. La etiqueta usa tres dígitos, como `v5.3.0-exp.003`.

## Plataformas y verificación

- Windows x64 y Linux x64. Compilación y empaquetado local. Los checkpoints incluyen instalador y ZIP para Windows, y TAR.GZ portátil para Linux. El entorno Windows no dispone de un `dpkg-deb` funcional para generar el DEB.
- macOS. El Mac no respondió al SSH de los checkpoints. Quedan pendientes ZIP, DMG, revisión visual y compilación Intel/Catalina. El script de DMG necesita `create-dmg` y una sesión gráfica de Finder. Usa el binario existente, identifica la arquitectura y conserva el flujo ZIP del actualizador.
- Observación de rendimiento en el Windows del usuario. A 165 Hz y con perfil Automático sin pausa, se observaron valores de 30–35 actualizaciones/dibujos por segundo. El coste medido del dibujo fue de 0,12–0,20 ms. Los contadores actuales no miden el FPS presentado por DWM. La causa de la cadencia y la mejora siguen pendientes.
- GitHub Actions y pruebas funcionales formales quedan pendientes de la aprobación del commit exacto. Los cambios experimentales se entregan para pruebas humanas.

## Pruebas humanas recomendadas

1. Cambiar de categoría y desplazar Ajustes. Comprobar que Ko-fi y GitHub quedan fijos a la izquierda y la versión se ve abajo a la derecha.
2. En Inicio, abrir la lista de supporters. Comprobar que solo aparecen alias aprobados. GitHub debe abrir un borrador de informe.
3. En Windows, recorrer las páginas del instalador en español e inglés, a escala normal y alta. Comprobar la legibilidad del texto sobre el fondo, la instalación por usuario y los accesos directos.
4. Cuando esté disponible el Mac, abrir el DMG y arrastrar la app real a Applications. Verificar las posiciones y la legibilidad de nombres en Retina.
5. Con el escritorio visible, anotar FPS objetivo, FPS de dibujo, actividad del escritorio, perfil y frecuencia del monitor. Repetir con el mismo escenario antes y después de cualquier corrección de cadencia.

Para volver a la instalación anterior, cierra WirePulse y restaura la copia `WirePulse-backup-*` correspondiente en `%LOCALAPPDATA%\Programs`. Las preferencias siguen en su ubicación habitual.

## Experimentales 007 y 009

- La 007 añade animaciones de emoji recurrentes en Estadísticas técnicas para Windows, Linux y macOS. El emoji dormido queda reservado para la pausa manual o por una ventana maximizada o a pantalla completa. El desplegable de macOS responde desde el texto y desde la flecha.
- La 009 corrige la selección automática de Apple Music en macOS mediante el identificador de la app. Si faltan metadatos pero Core Audio identifica su salida, se conserva el nombre del proveedor.
- Windows x64 se actualizó a la 007 conservando una copia de la instalación anterior en la carpeta Programs de LocalAppData. El paquete Linux x64 de la 007 quedó disponible para pruebas.
- Para la revisión manual, dejar Estadísticas técnicas abierta más de 15 segundos, comprobar que el emoji vuelve a animarse y alternar entre pausa manual, pausa por ventana y renderizado activo. En macOS, probar también el texto del desplegable y reproducir una canción en Música con la fuente Automático. Comprobar la tarjeta y las letras si hay una letra disponible.
- La compilación no sustituye la revisión funcional. Los resultados visuales y la validación con reproducción real quedan pendientes.

- macOS ARM64 se actualizó a la 009, commit `33d90e8`. La 008 queda como checkpoint anterior con una discrepancia en la versión visible del paquete.

## Experimental 010 · Recuperación en macOS

- Commit e802ce619f44f4c68cf6e874e380b52c3639158f. ZIP ARM64 compilado, publicado e instalado en /Applications/WirePulse.app. La copia anterior queda en ~/Applications/WirePulse-backup-20261211-040340.app.
- Al iniciar después de un cierre no registrado, WirePulse ofrece reiniciar, abrir Ajustes en modo seguro o cerrar. Modo seguro omite el fondo y la captura de audio. El informe de GitHub se abre como borrador con datos básicos e idiomas, sin enviar un informe automáticamente ni adjuntar logs del sistema.
- Prueba manual con el editor cerrado y los cambios guardados. Forzar la salida desde Monitor de Actividad, volver a abrir y comprobar que aparecen las tres opciones y que se despliegan los detalles desde la flecha y su texto. Elegir Modo seguro, comprobar que solo se abren Ajustes, cerrar y abrir normalmente. Comprobar también que salir desde el menú de WirePulse y volver a abrir no muestra recuperación.
- La 009 fue confirmada visualmente por el usuario con Apple Music, portada y letras. La recuperación de la 010 queda pendiente de prueba funcional. Windows y Linux quedan para otro checkpoint.

## Experimental 011 · Recuperación multiplataforma

- Commit 1d2a770a228baefae588ef01f590eb28c07c6814. Prerelease con ZIP de Windows x64, ZIP de macOS ARM64, TAR.GZ de Linux x64 y SHA-256. Instalados y arrancados en Windows, Mac y la VM existente de Linux Mint.
- En la 010, la salida forzada seguida de reapertura mostró la recuperación en el Mac. Probados el desplegable, Modo seguro y el cierre normal posterior. La 011 corrige la codificación de la cara y de las etiquetas y la interpolación de los datos técnicos. En la 011 se volvió a verificar apertura, datos técnicos reales y reinicio mediante accesibilidad. La cara queda fuera del árbol de accesibilidad por ser decorativa.
- Windows y Linux Mint mostraron sus ventanas nativas WinUI y GTK después de forzar la salida. Se accionó Reiniciar y se verificó que el proceso siguió activo y registró una sesión nueva en ambos. El modo seguro y el borrador de GitHub quedan pendientes de prueba funcional en esos dos sistemas.
- Las pruebas usaron la instalación existente y conservaron los diseños. Se hizo copia de las instalaciones previas de Windows y Mac. Linux Mint conserva el binario anterior en su propia carpeta.

## Experimental 012 · Widgets y rendimiento en Mint

- Commit 1709367c6f47abf201147d443ab167007735408b. Prerelease empaquetada e instalada en Windows, Linux Mint y Mac. Se reutilizan las capturas de widgets HTML sin cambios. El diagnóstico local registra widgetSnapshotsReused. El lanzamiento del borrador de GitHub en GTK usa GIO y presenta los errores del escritorio.
- En la 011 se verificó Modo seguro en Windows y Mint. Windows abrió New issue en Firefox. En Mint, la 012 llegó a la pantalla de inicio de sesión de GitHub y permitió reiniciar WirePulse. No se envió ningún informe. Se verificó visualmente el carácter del código de macOS en una muestra renderizada con Apple Color Emoji. El escritorio del Mac no permitió capturar la ventana completa por SSH.
- Linux Mint con QEMU en Windows usa WHPX, virtio-vga y SDL con gl=off. Mesa informa llvmpipe y Accelerated: no. QEMU no lista dispositivos virtio con aceleración 3D. Con cero widgets se observaron 5,4 FPS de dibujo en 011 y 5,1 FPS en una lectura de 012. Estas lecturas no acreditan mejora ni miden los FPS presentados.

## Experimental 013 · Credenciales de Cider y presentación por X11

- En Linux, el token de Cider se almacena en Secret Service mediante la utilidad del sistema secret-tool (paquete libsecret-tools en Mint). La utilidad recibe el token por entrada estándar. Si una migración falla, se conserva la configuración anterior para reintentar. El restablecimiento completo limpia también las entradas de credenciales registradas.
- X11 habilita MIT-SHM para la presentación por software cuando el servidor admite la extensión. Se conserva la selección de renderizador y se actualizan las referencias de Avalonia a 12.2.1, incluida la versión usada por los proyectos de pruebas.
- La VM mantiene la configuración gráfica anterior por indicación del propietario. Las pruebas exploratorias anteriores al checkpoint registraron 102 frente a 121 dibujos en 18 segundos (aprox. 5,7 y 6,7 FPS). El reloj independiente se descartó al aumentar las actualizaciones sin una mejora comparable del dibujo. Estos números corresponden a prototipos locales y no acreditan el rendimiento de la 013 ni los FPS presentados.
- Revisión humana pendiente. En Linux, con un token de prueba existente, validar autenticación, reinicio, renovación, borrado y recuperación si el llavero está cerrado. Para comparar FPS, usar el mismo diseño, resolución y carga durante varias ventanas de medición. Anotar por separado FPS de dibujo, CPU y el backend gráfico, y registrar presentación solo si se mide externamente.
- Próximos bloques. Cachés compartidas, GIF y widgets, auditoría restante de seguridad y firma, recalibración de estadísticas, historial acumulado de novedades y recuperación. Sigue pendiente el plan multipantalla, selección de dispositivos de audio, reanudación, gestos, Bluetooth y macOS Intel/Catalina.

- La 013 se publicó con el commit 3bd74f254c39dbfc745a846b7c069c069a75c47a. Se instaló en Windows y macOS con copia de la instalación anterior. El paquete Linux quedó disponible en la prerelease. La VM estaba apagada al compilar y se dejó así. Se comprobó compilación, empaquetado e identidad de la instalación. Quedan pendientes las pruebas de comportamiento y la medición del checkpoint.

## Experimental 014 · Recursos de imagen compartidos

- En Windows y Linux, los objetos que apuntan al mismo archivo comparten decodificador y fotogramas conservados en caché. Las fotos comparten la textura de resolución completa y su cadena de mipmaps dentro del mismo contexto de Skia. Los contextos incompatibles tienen sus propias texturas. En macOS, las vistas comparten imágenes fijas en la caché acotada que ya se usaba para los fotogramas GIF.
- Cada objeto tiene su propio reloj, pausa y fotograma visible. Las transformaciones, la opacidad y el muestreo se aplican al dibujar. La caché se identifica por el archivo y sus metadatos de modificación. Dos importaciones guardadas como archivos distintos no se deduplican por contenido.
- Para la prueba humana, duplicar una foto y un GIF en el editor. Cambiar escala, rotación y opacidad de una copia. Añadir una copia del GIF después de que arranque la primera, ocultar solo una durante varios segundos y volver a mostrarla. Comprobar transparencia, nitidez y bucle. Eliminar una copia debe dejar el resto visible y animado.
- Preparada una regresión de comparación de píxeles para cursores desfasados, pausados y descartados en desktop/tests/GifPerformance/Program.cs. Quedan pendientes su ejecución, la comprobación visual y las mediciones de consumo de memoria.

- Publicado 73dc91ebcdf8e664662835fe758172c3bedfe0db con ZIP de Windows x64, ZIP de Mac ARM64, TAR.GZ de Linux x64 y sumas SHA-256. Instalado en Windows y Mac con copias recuperables de sus instalaciones anteriores. El paquete Linux queda disponible para revisión. Compilé la regresión sin ejecutarla.

## Experimental 015 · Calificación de fluidez

- Estadísticas técnicas distingue la fluidez sostenida del porcentaje de objetivo utilizado por pantalla. Los umbrales de dibujo para objetivos de 60 FPS o superiores son 60, 45, 30 y 20 FPS. Con un objetivo menor, se escalan al objetivo de esa pantalla. Ejemplo esperado: 90 FPS sostenidos con objetivo de 165 FPS deben indicar fluidez excelente y aproximadamente 55 % de aprovechamiento.
- Las muestras recientes muestran variación de cadencia y reducen cambios del emoji por fluctuaciones pequeñas. El estado distingue la recopilación inicial, el dibujo continuamente activo que cae a cero, los diseños sin visualizador medible y la pausa intencionada. Solo la pausa muestra el emoji dormido.
- Windows y Linux comparten el cálculo del proceso de renderizado. macOS lo aplica a las muestras de Metal, cuando hay un visualizador activo. El porcentaje usa FPS de dibujo, no FPS presentados. Quedan pendientes las métricas de presentación y GPU y las pruebas funcionales.
- Para la revisión humana, comparar varias pantallas u objetivos, dejar pasar al menos tres muestras, cambiar el objetivo y comprobar pausa y reanudación. Los campos de actualización y dibujo deben conservar su significado.

- Prerelease publicada en el commit 4e87081100b5a57a3943b9bdfcf92ac53e594296. Compilada e instalada en Windows, macOS ARM64 y la VM Mint acelerada, con copias de las instalaciones previas. En Mint se reutilizó la VM activa por SSH y se actualizaron sus lanzadores sin reiniciarla. Solo se verificaron los paquetes, la identidad de instalación y el arranque.

## Experimental 016 · Historial de novedades

- Fuente común en desktop/Assets/whats-new-history.json. Incluye las notas de las experimentales 015 a 001 obtenidas de GitHub Releases y contrastadas con el historial. Las pantallas nativas mantienen sus filas, iconos, música y acciones. En GTK solo se desplaza el historial para conservar el pie a mano.
- Prueba humana pendiente. Abrir la pantalla, recorrer hasta 001 y comprobar orden, etiquetas de versión, textos de plataforma, silencio y Continuar a escala del sistema.
- Decisión de alcance del propietario. macOS Intel se aplaza hasta WirePulse 6. WirePulse 5 continúa en Apple Silicon.

## Experimental 017 · Recepción de audio Bluetooth

- Windows usa AudioPlaybackConnection de WinRT para dispositivos emparejados. Con la conexión abierta, la captura del dispositivo de salida alimenta el espectro y conserva el flujo existente de pulso y BPM. WinRT no proporciona metadatos de canción a través de esta conexión. Sin otra fuente verificable, WirePulse muestra Audio Bluetooth.
- Linux consulta BlueZ por D-Bus y usa una fuente Bluetooth entrante expuesta por PipeWire o PulseAudio. Solicita el perfil A2DP del teléfono seleccionado y escucha esa fuente. Cuando BlueZ ofrece título, artista y duración, puede consultar LRCLIB. La recepción requiere que el sistema ya publique el perfil receptor y que el adaptador esté activo. No se editaron archivos de BlueZ ni de WirePlumber.
- La recepción queda apagada al arrancar. La selección y la desconexión son explícitas. Linux vuelve a detectar la fuente si el mismo teléfono la reanuda. Windows muestra la desconexión y permite reconectar desde el selector. La latencia extremo a extremo queda por medir con hardware.
- La 016 ya se había publicado con el historial acumulado cuando llegó el cambio de prioridad. La 017 conserva el historial y añade la 016. Intel/Catalina, Bluetooth en macOS y ampliaciones de AirPlay pasan a WirePulse 6.
- Para revisión humana, emparejar un teléfono en el sistema, abrir Conexiones de terceros, activar recepción, seleccionar el dispositivo y reproducir audio. Comprobar espectro, desconexión, reconexión y, en Linux, la aparición de metadatos cuando el teléfono los publique. La VM acelerada no enumera adaptadores Bluetooth.

- La 017 se publicó desde 84e7c0e1decf586cba10327116c171009f0082b8 y se instaló en Windows, macOS Apple Silicon y la VM Mint acelerada, conservando copias recuperables. El compilador de Windows señaló un parámetro de captura específico de Linux sin uso en ese destino. Se verificaron los paquetes y sus identidades. Las pruebas funcionales y GitHub Actions quedan pendientes.

## Experimental 018 · Metadatos de Bluetooth en Linux

- BlueZ MediaControl1.Player identifica el reproductor AVRCP del teléfono seleccionado. Si ese objeto falta, se busca un reproductor del mismo dispositivo y se prioriza el que está reproduciendo. El título puede mostrarse sin posición. Las letras sincronizadas requieren, además, artista, duración y una posición publicada por el teléfono.
- Publicada para Linux x64 e instalada en Mint con copia de la 017. Verifiqué el paquete y el proceso instalado. La VM no expone hardware Bluetooth, así que los metadatos quedan pendientes de prueba con un teléfono.
- Windows conserva Audio Bluetooth. AudioPlaybackConnection no entrega datos AVRCP asociados al teléfono. No se asignan las canciones de sesiones multimedia locales a la conexión entrante.

## Experimental 019 · Nombre del dispositivo Bluetooth

- Windows y Linux muestran Audio de seguido del nombre del dispositivo conectado si no hay título. Los metadatos de canción disponibles conservan prioridad.
- Publicada desde 71b628d4c837570404f57936986148d41da3ab72. Instalación con copias recuperables en Windows, macOS Apple Silicon y Mint. Los paquetes se verificaron. Pendiente comprobar la tarjeta con un teléfono conectado.
- Para la revisión humana, conecte un teléfono en Conexiones de terceros y compruebe el nombre de la tarjeta mientras transmite audio. En Linux, si AVRCP aporta metadatos, la tarjeta debe pasar a mostrar el título.

## 5.3.0 · Cambio de modo de pantallas

- En Ajustes, el selector de pantalla elige dónde se abre el editor incluso con el diseño compartido. En ese modo, las demás pantallas muestran el borrador.
- Al separar las pantallas, el usuario puede copiar el diseño a todas o conservarlo en la principal y dejar las demás con el fondo del sistema. Al volver al modo compartido se usa el diseño de la pantalla seleccionada.
- Antes de cambiar de modo, se crean copias importables en la carpeta local de WirePulse, dentro de LayoutBackups. Cancelar el diálogo conserva los diseños actuales.
- Compilación local de escritorio y compilación por SSH en macOS completadas. La ejecución 48792778714 de GitHub Actions comprueba la compilación en las tres plataformas sin publicar.
- Pendiente de comprobación humana con dos monitores: abrir el editor en el secundario, comprobar el borrador en el otro monitor, cancelar el cambio de modo, elegir cada modalidad e importar una copia. La edición simultánea y el traslado de objetos de un monitor a otro siguen pendientes.

## 5.3.0 · Sesión de edición entre pantallas

- Los lienzos de varias pantallas se editan en una sesión. El modo compartido usa el mismo borrador. El modo independiente conserva un borrador por pantalla y comparte Deshacer, Rehacer, Guardar y Cancelar. El inspector completo está en el monitor desde el que se abrió la sesión.
- Con diseños independientes, el inspector permite mover o copiar un objeto desbloqueado a otra pantalla. Las operaciones quedan en los borradores hasta guardar. Probar mover, copiar, deshacer, rehacer y cancelar en una sesión, y después guardar y reabrir en otra.
- Compilé el código del editor en Windows y en el Mac por SSH. GitHub Actions comprueba las tres compilaciones en la ejecución 48850376886. Falta validar la interacción con dos monitores físicos, incluidas escalas distintas, conexión y desconexión. No se preparó todavía una candidata.

## 5.3.0 · Sidecar y firma del actualizador

- En el Mac real se abrió el editor con la pantalla integrada a 1× y Sidecar en el iPad a 2×, con tamaños lógicos de 1440 × 900 y 1255 × 1000. El diagnóstico aislado verificó copiar, mover, arrastrar, deshacer y rehacer.
- El iPad se desconectó con cambios pendientes. El editor principal siguió abierto, el borrador de Sidecar se conservó y los dos diseños de prueba se guardaron. Se restauró el Mac a 1440/2880 y se confirmó 2×. La prueba usó perfiles en memoria.
- La raíz P-256 pública está en el repositorio y el secreto de Actions está configurado. El firmante aceptó un manifiesto de prueba original y OpenSSL rechazó una alteración. La copia de custodia local está protegida con DPAPI.
- La ejecución 48854116637 prepara los paquetes de la candidata 5.3.0-exp.20 desde ce69a3095154e22a5124e87834e5f1d4d23c6f11. Pendientes los resultados del empaquetado y la revisión humana de los binarios.

La candidata conserva 5.3.0 dentro de los binarios y usa la etiqueta de prerelease v5.3.0-rc.1. El SHA seleccionado es 820104803cfa0546a5445594ddb66455782fd425. La ejecución anterior de la experimental queda sustituida para que una eventual publicación estable pueda partir del mismo commit aprobado.

La prerelease v5.3.0-rc.1 se publicó desde 820104803cfa0546a5445594ddb66455782fd425. La ejecución 48854370121 terminó con éxito en Windows, Ubuntu, macOS y la validación del conjunto de paquetes. El Mac ejecuta el paquete publicado y conserva una copia recuperable. El instalador de Windows devolvió 1 con WirePulse en ejecución, por lo que conservó la versión anterior. Mint no aceptó la conexión SSH. No se ejecutó el flujo de publicación estable.

## 5.3.0 RC2 · Interacciones nativas de macOS

- En el editor, pellizca sobre un punto del lienzo para acercarte o alejarte. Con el lienzo ampliado, desplázate con dos dedos. Comprueba la inercia y la dirección que tienes configuradas en macOS. El zoom afecta solo a la vista del editor.
- Selecciona un objeto desbloqueado y gíralo con dos dedos. Deshaz el gesto una vez y verifica que vuelve al ángulo inicial. Comprueba también el tirador de giro con ratón.
- Con Magnetismo activado, acerca un objeto a una guía, al centro del lienzo y a una alineación con otra capa. Comprueba el pulso en el trackpad y la ausencia de repeticiones al mantener una guía. Prueba los extremos y el valor central de un deslizador. En un ratón que carezca de respuesta háptica, verifica que las acciones visuales funcionan.
- Usa el menú contextual del lienzo o ⌘+/⌘−/⌘0 para controlar el zoom. Usa la rueda para recorrer el lienzo ampliado y Mayús con una rueda vertical para el desplazamiento horizontal. Comprueba ⌘S, Esc, deshacer, rehacer y los cursores de edición.
- Activa Reducir movimiento y comprueba la apertura del inspector, el desplazamiento del tutorial y el desplegable del diálogo de recuperación.
- Las pruebas físicas de trackpad y Force Touch están pendientes de revisión por el propietario. La calibración de audio, la persistencia del diseño y el renderizado del escritorio provienen de RC1.

RC2 se compiló por SSH en el MacBook Air M1 e instaló en Aplicaciones. Se verificó el ejecutable en uso y el SHA c5e14f1ffad735778f4641d3fa1221528d4dc4b5. RC1 quedó respaldada. GitHub publicó v5.3.0-rc.2 con DMG, ZIP, identidad y sumas SHA-256. No hubo ejecuciones de GitHub Actions.

## 5.3.0 · Giro del trackpad, registro de sesión y zoom

- El informe de macOS mostraba un aborto de AppKit al medir el inspector. Mientras se gira con el trackpad, se actualiza el borrador visual y se aplaza la actualización del inspector. La lista nativa también aplaza su sincronización hasta que termine la pasada de SwiftUI.
- El editor ofrece Ctrl + rueda en Windows, Linux y macOS. Una malla independiente del audio avanza de arriba a la izquierda hacia abajo a la derecha. Solo cuando el fondo activo del diseño es malla se aplica una separación negra alrededor de la vista previa.
- El gestor de fallos permite abrir el registro local completo de WirePulse. En macOS enlaza también el informe nativo que coincide con el proceso de la sesión anterior, si existe. El borrador de GitHub no adjunta esos archivos automáticamente.
- Validación humana pendiente en macOS: abrir el inspector, seleccionar un objeto, girarlo varias veces con dos dedos y comprobar que Deshacer revierte un gesto entero. Probar Ctrl + rueda, y alternar el fondo entre malla y otros materiales para comprobar el degradado.

- El doble clic sobre un objeto desbloqueado activa la edición exclusiva (marco naranja). Ctrl + rueda y, en macOS, el pellizco redimensionan el objeto desde su centro. Otro doble clic sobre el mismo objeto sale del modo. Con selección azul, los mismos gestos controlan el zoom del lienzo.

## 5.3.0 · Transición del escritorio al editor

- Al abrir el editor, la vista parte a pantalla completa y se reduce al 90 % en unos 280 ms. Al guardar o cancelar, parte del zoom y desplazamiento vigentes y vuelve a llenar la pantalla antes de cerrar las ventanas del editor.
- Al cancelar se procesa la confirmación existente y se recupera la vista guardada antes de animar la salida. Los marcos de selección y los controles se ocultan durante la salida.
- macOS respeta Reducir movimiento. Windows consulta la preferencia del sistema para animaciones.
- Validación visual pendiente: abrir el editor, probar Guardar y Cancelar desde zoom reducido y ampliado, y repetir con Reducir movimiento en macOS.

- Sidecar (12/12): el informe nativo y el registro local confirman un aborto de AppKit en _nsis_frameInEngine al medir una coordenada minY no finita. La revisión rechaza deltas y anclas no finitos, protege el deslizador de rotación y fija el primer gesto válido (ampliación o giro) hasta que acaba el gesto. Se conserva un tiempo de inactividad para eventos Sidecar que no traen notificación de fin. Pendiente repetir la prueba física en el iPad.

- El segundo fallo observado en Sidecar seguía ocurriendo durante el ajuste de tamaño del inspector. La revisión b87f68f fija el tamaño de los hosts SwiftUI, evita propagar los eventos de los gestos por la cadena de respuesta y mantiene el refresco del inspector separado del giro. Repetir la prueba física en el iPad.
- Windows y Linux prefieren Vulkan con Skia para ajustes nuevos. Se conservan las elecciones explícitas y existen alternativas a Vulkan. macOS conserva Metal.

- En macOS, con un objeto en selección exclusiva (marco naranja), deslizar dos dedos lo mueve. El pellizco y Ctrl + rueda conservan el cambio de tamaño. Un gesto de movimiento genera un único paso de Deshacer y termina al levantar los dedos. Validación física pendiente con el commit e701edbf54ddc0820e40f0a4b129e8584f5c3834.

- El escritorio reducido se desplaza manteniendo Ctrl mientras se arrastra con el botón izquierdo en Windows y Linux, y con dos dedos en macOS. El desplazamiento es del lienzo con el marco azul. En selección exclusiva el gesto del trackpad mueve el objeto, con las guías magnéticas y la respuesta háptica del arrastre. Opción omite temporalmente las guías.
- Se puede arrastrar un objeto hacia el margen del editor y recuperarlo con un clic o un arrastre desde fuera del escritorio. Los contornos discontinuos marcan elementos fuera del lienzo. La transición de salida devuelve la vista a su encuadre normal.

## 12 de diciembre de 2026 · Giro de tarjeta y controles de ángulo

- En el MacBook Air M1 con el iPad como pantalla extendida, el giro de la tarjeta multimedia reprodujo un SIGABRT en el ajuste de tamaño de AppKit. La edición gira ahora el contenido en Core Animation, sin rotar el marco que mide SwiftUI. Se verificó el centro, el sentido de giro y la conservación del ángulo tras mover la tarjeta. El propietario confirmó que pudo girar y arrastrar la tarjeta con Sidecar.
- Se retiró el deslizador de rotación geométrica de los inspectores SwiftUI, WinUI, GTK y Avalonia. Se conservan el tirador, los gestos admitidos, los giros de 90 grados y los controles de animación y gradiente.
- Pasaron la prueba nativa de edición del Mac, las pruebas de edición de escritorio en inglés y español y la compilación WinUI. El archivo de GTK pasó el análisis de sintaxis.
- El gesto de desplazamiento funciona en Safari y en las propiedades de WirePulse en Sidecar. El lienzo sigue sin recibir del sistema eventos de rueda o toques directos durante el mismo gesto. No se validó una corrección para ese desplazamiento.
- Quedó abierta una compilación optimizada de prueba en el Mac. Se conservó una copia de la instalación previa y no se cambió la publicación estable.

La sesión medida fue de 05:18:11 a 05:38:12 CET e incluye los cierres, reinicios y cambios de compilación. Para la 5.3.1 se añadió el encuadre del 68 % y una prueba de arrastre desde el espacio vacío con un dedo o puntero. El encuadre usa puntos y proporciones del viewport. La sesión física usó un MacBook Air M1 e iPad, sin un MacBook Pro con pantalla XDR.

La captura de la ventana de prueba del editor se generó en el Mac con datos de prueba. Verifiqué el encuadre del 68 %, los contornos discontinuos del espectro, el reloj y el orbe, y la selección diferenciada de la tarjeta. El contorno de un objeto oculto se dibuja en el lienzo del editor. La transición de entrada y salida de macOS usa el enlace de actualización de la pantalla y mantiene Reducir movimiento. La compilación de prueba 5.3.1 quedó instalada y abierta en el Mac.

## Editor Kaito 5.3.8 experimental

- Windows y macOS incorporan el patrón EDITOR MODE dentro de la malla, instrucciones que se pueden ocultar y recuperar, y un pie fijo con Fondo y la versión de la app. En Windows, el clic derecho sobre el objeto seleccionado alterna el modo exclusivo. Un clic derecho sobre otro objeto lo selecciona y en vacío borra la selección.
- Linux queda en pausa por indicación del propietario desde el 15 de diciembre de 2026. El rework usa comprobaciones de plataforma para mantener la interfaz Linux existente. No se prepararon compilaciones ni pruebas de Linux.
- La 5.3.8-exp.2 del commit 475c449 se compiló e instaló en Windows x64 y en el MacBook Air M1. Se revisaron capturas reales en el monitor Windows 1920 × 1080 y en el panel Retina del Mac. WinUI pasó la prueba de propiedades, capas, deslizadores y descarte después de ajustar la expectativa de la capa Fondo al pie fijo. La entrada de clic derecho seleccionó los dos objetos previstos y deseleccionó en vacío.
- Una muestra de la vista experimental de macOS con el diseño base arrojó 21,9 % → 20,5 % de CPU del proceso y 128,0 → 125,2 MiB de memoria residente. Las muestras breves de Windows durante la apertura no son comparables. Los FPS presentados, la latencia de selección, GPU, Sidecar y condiciones de alta frecuencia siguen pendientes de una comparación controlada.
- La 5.3.8-exp.3 cambia solo los nombres de los espectros del diseño predeterminado y el comportamiento de la rueda en los deslizadores de Windows. El diseño activo en Windows se guardó con «Espectro izquierdo» y «Espectro derecho». Se compararon todos los demás campos de ese diseño con su copia anterior.
- La copia de recuperación de Windows incluye la instalación y los datos. En el Mac quedaron en WirePulse-Syphon-local/editor-backup-20261215-231000. Syphon, Spout2, Accuracy First y BluePulse se conservaron en su estado previo.

- Windows 5.3.8-exp.4 cancela el desplazamiento del lienzo si el botón principal o Ctrl se sueltan fuera de la ventana del editor. El gesto intencionado sigue siendo Ctrl + arrastrar. La prueba nativa de WinUI, incluida la comprobación del pie y el descarte de cambios, pasó con los binarios de esta candidata.
