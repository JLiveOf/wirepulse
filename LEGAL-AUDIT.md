# Kaito · Auditoría de mantenimiento · 13 de diciembre de 2026

Base 5.3.4 98d2d8bce1832c93e4221a9acf1de91d282d07b4. Se conserva acf8296 con los trabajos previos. Candidata local 231dc59. Este informe distingue hallazgos técnicos de decisiones jurídicas.

## Prioridad y evidencias

* **INCUMPLIMIENTO CONFIRMADO PENDIENTE DE CORRECCIÓN** del control documental interno. En 5.3.4 se entregaban ejecutables GPLv3 sin que hayamos podido demostrar acceso al fuente completo correspondiente. No se concluye infracción judicial. Véanse [medidas e identificación](FFMPEG.md) e [inventario histórico](docs/legal/releases.csv). Solicitar fuentes y suspender las descargas afectadas con autorización separada. Una versión nueva no subsana distribuciones anteriores.
* **CORREGIDO Y VERIFICADO** en la candidata. El empaquetado ya no descarga Gyan y rechaza residuos. El ZIP de Windows no lleva los ejecutables. La firma de UPDATE-MANIFEST de 5.3.4 se verificó con OpenSSL y la clave pública. No se han cambiado la raíz, el algoritmo de actualización ni los archivos publicados. Los cuatro WAV son idénticos a la base. [Inventario](docs/legal/assets.csv) y [declaración](ASSET-LICENSES.md). La demo histórica se conserva en Git y se excluye del flujo de publicación.
* **CORREGIDO PENDIENTE DE VALIDACIÓN**. Media Foundation y MOV externo en BackdropMedia, interruptores de entorno de letras y créditos, acceso a Legal desde ajustes, eliminación del título del estado de Windows/Linux y de los diagnósticos en enlaces de informes. Scripts de empaquetado y compilación macOS incluyen políticas, inventario y SBOM. Ver diferencias desde acf8296. Los registros locales pueden incluir rutas, estado y nombres de dispositivos. Revisarlos antes de compartir. No se ha demostrado ausencia absoluta de secretos.
* **RIESGO NO CONFIRMADO**. Revisar autoría y autorización de gráficos, vídeo, imágenes y material promocional, licencias nativas y permisos de las letras. Pendientes regresiones de audio Bluetooth en Windows e incidente del widget en Mint del trabajo previo. No atribuirlos a la intervención legal.
* **NO APLICABLE CON JUSTIFICACIÓN**. No se ha identificado uso directo de Spotify Web API en las rutas locales inspeccionadas. No se trasladan automáticamente sus términos de desarrollo a controles del sistema. Notarización excluida por encargo.

## Paquetes y pruebas

El inventario por plataforma y los CycloneDX locales están en docs/legal/{win-x64,linux-x64,osx-arm64}. Windows incluye ambos proyectos, MSIX y herramientas de shell. 63 filas de restauración y ejecución en Windows y 28 en Linux. Avalonia 12.2.1, NAudio.Core 2.2.1, Vortice.Direct3D11 3.8.3, SkiaSharp 3.119.4 y runtime .NET 10.0.15 declaran MIT. Inter conserva su archivo de licencia. Verificar los avisos integrados y el alcance de cada copia, en especial WebView2 1.0.4314.35 y 1.0.3179.45, Core y Projection, Windows App SDK 1.8.260921001, Windows SDK Ref y BuildTools. [Distribución WebView2](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution). El inventario no demuestra derechos para redistribuir todo el SDK.

Compilación local de Windows, WinUI, Linux x64 y Mac arm64. ZIP de Windows 923 archivos, TAR Linux 282, ZIP Mac 38. scripts/legal-check.py compara archivos, huellas y avisos. El instalador Inno compiló con once entradas Legal en el registro, sin extracción ni instalación limpia comprobada. En Mint se reconstruyó el DEB con dpkg-deb desde el árbol preparado, se extrajo y comparó opt/wirepulse íntegramente. DMG de validación con hdiutil, verificación, montaje de solo lectura y comparación de Legal. Firma ad hoc comprobada. El SBOM interno precede a la firma, signed.cdx.json registra la huella Mach-O posterior para esta compilación exclusivamente. Regenerar esta evidencia tras cada firma. Control de versiones, paridad y traducciones superados. No se midieron FPS, calidad MOV ni coste de CPU. Sin pruebas completas de GIF, audio, espectro, pulso, portadas, letras, editor, widgets, V1, multipantalla, instaladores, actualización y recuperación. Validar estos puntos en instalaciones aisladas antes de recomendar la estable.

## Datos y servicios

[Privacidad](PRIVACY.es.md) y [condiciones](TERMS.es.md) son borradores. Inventariar responsable, contacto privado, plazos, transferencias y base efectiva de cada flujo. RGPD arts. 5, 6, 12–22, 25, 28, 32–34 y 44 ss., LOPDGDD y AEPD. No se ha identificado envío necesario de muestras de audio ni telemetría central en las rutas examinadas. Verificar tráfico de red aparte.

Windows usa sesiones multimedia y audio del sistema, Linux MPRIS y utilidades del sistema, macOS Core Audio y automatización. Los navegadores y dispositivos Bluetooth solo aportan información expuesta por el sistema. Cider usa API local. Solicitar solo reproducción y letras. Settings migra el token antiguo a DPAPI o Secret Service mediante secret-tool, Mac usa Llavero. Revisar copias antiguas y borrado en cada perfil, especialmente si falla el almacén. No copiar tokens al informe. Los hosts de carátulas pueden conocer la URL y la IP. Revisar conservación, derechos de visualización sincronizada y prohibiciones contractuales antes de promoción o exportación.

LRCLIB recibe consultas get y search. El identificador es opcional, respetar límites y respuestas de espera. Caché macOS en memoria hasta 64 entradas, escritorio conserva el resultado asociado a la pista. La licencia de servidor no autoriza reproducir las letras. Verificar las condiciones API específicas y permisos de titulares. Usar WIREPULSE_DISABLE_LRCLIB=1 para desactivar sin afectar a Cider. Ante reclamación conservar referencia mínima, contactar al proyecto por el repositorio indicado en sus términos y revisar el contenido afectado. Sin exportación masiva autorizada.

WebView2 filtra recursos y subframes, GTK usa contexto efímero y deniega permisos, WebKit usa almacenamiento no persistente. No equivalen a aislamiento demostrado. V1 serializa escena y recursos, no el objeto global de preferencias. La exportación puede copiar todo el árbol de un widget, incluidos archivos personales. Revisar los recursos y datos incrustados antes de compartir. Comprobar navegación, descargas y separación por origen sin datos reales.

[Ko-fi](support/kofi/approval.md) requiere verificación, participación separada, alias elegido, caducidad y aprobación. Prueba Node con SQLite en memoria correcta. Sin leer donantes ni desplegar. Ko-fi y pasarelas gestionan pagos. Evaluar responsables independientes, encargo de Cloudflare, subencargados, transferencias y registros antes de migrar. Ver [seguridad](SECURITY.md).

## PENDIENTE DE DECISIÓN DEL PROPIETARIO

Git shortlog identifica 138 commits de JLiveOf, 98 de Jordi y 5 de Codex en la base de trabajo. Los nombres no prueban titularidad ni cesión. No se encontró licencia general. Revisar contratos, aportaciones y procedencia por archivo. El acceso público de GitHub no sustituye la licencia. Las seis opciones conservan titularidad original y requieren facultades sobre aportaciones previas y respeto de las licencias independientes.

| Opción | Modificar, redistribuir y vender | Condiciones y compatibilidad | Abierta |
|---|---|---|---|
| MIT | Sí | Conservar copyright y permiso. Permisiva, sin relicenciar terceros | Sí |
| Apache 2.0 | Sí | Avisos, cambios, patentes y NOTICE cuando proceda. Revisar GPLv2 exclusiva | Sí |
| GPLv3 | Sí | Fuente correspondiente y copyleft en obras cubiertas. Revisar componentes propietarios | Sí |
| MPL 2.0 | Sí | Fuente de archivos cubiertos y avisos. Permite combinar archivos separados | Sí |
| Gratuita propia | Según texto | Precisar uso, atribución, modificaciones y comercio respetando terceros | No si restringe libertades |
| Código visible restringido | Según texto | Limitar redistribución solo en obra propia y definir crédito | No si restringe redistribución |

No se selecciona licencia. Aprobar también contacto, muestras, gráficos, base de publicación de créditos, revisión histórica y financiación.

## REQUIERE ASESORAMIENTO PROFESIONAL

Marcas. Búsqueda indexada preliminar de WirePulse, Wire Pulse, Kaito, Hibiki y TimePulse sin fichas verificables. No da disponibilidad. Completar en OEPM, EUIPO, TMview y OMPI con búsqueda figurativa del icono y variantes fonéticas en España, UE y territorios de comercialización. Comparar clases 9 y 42, titulares, estado, fechas y similitud de servicios y signos. No se han determinado titulares o conflictos.

España. Conservar justificantes, condiciones de aportación, contraprestaciones, frecuencia, organización, importes brutos, fechas, comisiones, devoluciones, actividad y gastos. Si hay liberalidad real estudiar ISD, residencia y administración competente. El [modelo 651](https://sede.agenciatributaria.gob.es/Sede/declaraciones-informativas-otros-impuestos-tasas/impuesto-sobre-sucesiones-donaciones/adquisiciones-inter-vivos-modelo-651/documentacion-aportar.html) no es universal. Con servicios, beneficios o actividad organizada revisar IRPF, IVA, alta y facturación con gestor. No presumir exención.

CRA. Evaluar actividad comercial, monetización y papel de fabricante. Ni gratuidad ni aportaciones resuelven por sí mismas el alcance. No presumir excepción de código libre sin licencia. [La Comisión](https://digital-strategy.ec.europa.eu/en/policies/cra-reporting) indica notificaciones desde 11/09/2026, aplicación general desde 11/12/2027 y régimen de organismos de evaluación desde 11/06/2026. Si procede preparar análisis de riesgos, soporte, vulnerabilidades, documentación y evaluación de conformidad. Sin marcado CE acreditado. Revisar también Directiva 2019/770 si existe contrato con consumidores por precio o datos fuera de sus excepciones.

## Fuentes de contraste y consultas pendientes

Los portales dinámicos, licencias concretas y textos contractuales no recuperados requieren comprobación adicional. No se presupone aceptación ni autorización.

- [eur-lex.europa.eu · oj](https://eur-lex.europa.eu/eli/reg/2016/679/oj)
- [www.boe.es · act.php?id=BOE-A-2018-16673](https://www.boe.es/buscar/act.php?id=BOE-A-2018-16673)
- [www.aepd.es · conoce-tus-derechos](https://www.aepd.es/derechos-y-deberes/conoce-tus-derechos)
- [eur-lex.europa.eu · oj](https://eur-lex.europa.eu/eli/reg/2024/2847/oj)
- [www.boe.es · act.php?id=BOE-A-1996-8930](https://www.boe.es/buscar/act.php?id=BOE-A-1996-8930)
- [lrclib.net · docs](https://lrclib.net/docs)
- [lrclib.net · terms](https://lrclib.net/terms)
- [lrclib.net · privacy](https://lrclib.net/privacy)
- [cider.sh · terms](https://cider.sh/legal/terms)
- [www.apple.com · terms.html](https://www.apple.com/legal/internet-services/itunes/es/terms.html)
- [www.spotify.com · consulta](https://www.spotify.com/es/legal/end-user-agreement/)
- [developer.spotify.com · policy](https://developer.spotify.com/policy)
- [more.ko-fi.com · terms](https://more.ko-fi.com/terms)
- [more.ko-fi.com · privacy](https://more.ko-fi.com/privacy)
- [www.cloudflare.com · consulta](https://www.cloudflare.com/cloudflare-customer-dpa/)
- [www.cloudflare.com · consulta](https://www.cloudflare.com/privacypolicy/)
- [docs.github.com · github-terms-of-service](https://docs.github.com/en/site-policy/github-terms/github-terms-of-service)
- [docs.github.com · github-general-privacy-statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement)
- [www.oepm.es · consulta](https://www.oepm.es/es/marcas-y-nombres-comerciales/)
- [www.tmdn.org · consulta](https://www.tmdn.org/tmview/)
- [www.euipo.europa.eu · search-ip](https://www.euipo.europa.eu/en/search-ip)
- [branddb.wipo.int · consulta](https://branddb.wipo.int/)
- [opensource.org · osd](https://opensource.org/osd)
- [opensource.org · mit](https://opensource.org/license/mit)
- [www.apache.org · LICENSE-2.0](https://www.apache.org/licenses/LICENSE-2.0)
- [www.mozilla.org · consulta](https://www.mozilla.org/MPL/2.0/)
- [sede.agenciatributaria.gob.es · impuesto-sobre-sucesiones-donaciones.html](https://sede.agenciatributaria.gob.es/Sede/impuesto-sobre-sucesiones-donaciones.html)
- [www.boe.es · act.php?id=BOE-A-2006-20764](https://www.boe.es/buscar/act.php?id=BOE-A-2006-20764)
- [www.boe.es · act.php?id=BOE-A-1992-28740](https://www.boe.es/buscar/act.php?id=BOE-A-1992-28740)
- [www.boe.es · act.php?id=BOE-A-1987-28141](https://www.boe.es/buscar/act.php?id=BOE-A-1987-28141)
- [eur-lex.europa.eu · oj](https://eur-lex.europa.eu/eli/dir/2019/770/oj)
