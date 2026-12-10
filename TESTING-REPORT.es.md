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
