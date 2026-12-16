# WirePulse — Directrices permanentes de desarrollo

Estas reglas sustituyen las directrices anteriores del proyecto. Se aplican a Windows, macOS y Linux, salvo excepciones explícitas por plataforma. Las instrucciones específicas de una tarea pueden concretar su alcance, pero no eludir la política de seguridad, aprobación y publicación. Este documento define el modo de trabajo; no autoriza por sí solo nuevas funcionalidades ni una publicación estable.

## Hibiki 6

En `development/hibiki-6.0.0`, consultar HIBIKI-STATUS.md y la hoja de ruta antes de retomar. Para 001 y 002 solo hay autorización local de compilación, laboratorio, pruebas e instalación en Windows y Mac. Sin push, CI, distribución ni claves estables. Detenerse entre prototipos. Conservar los dibujos originales de Neko Rain sin sustituirlos por arte generado.

## Pausa de Linux

Desde el 15 de diciembre de 2026, el propietario ha pausado el desarrollo de Linux. Conserva su comportamiento cuando trabajes en código compartido. Centra las nuevas funciones, compilaciones experimentales y pruebas locales en Windows y macOS salvo que el propietario indique que se retoma Linux.

## 1. Arquitectura y paridad

- Buscar máxima paridad funcional y visual, respetando las capacidades y convenciones nativas de cada sistema. No imponer tecnologías idénticas ni simular funcionalidades inexistentes. Documentar diferencias reales.
- Mantener la arquitectura existente: código compartido Windows/Linux en `desktop/`, implementación nativa macOS en `macos/`; conservar WinUI, SwiftUI/AppKit/Metal y los backends gráficos, multimedia y de escritorio existentes según plataforma. Preferir APIs nativas compatibles; no forzar migraciones de framework.
- En macOS, al crear un desplegable, hacer que tanto la flecha como el texto contiguo alternen el mismo estado de expansión. Comprobar ambos objetivos de clic y conservar el acceso mediante teclado y VoiceOver.
- Reutilizar motores, servicios y componentes existentes (incluidos audio, metadatos, LRCLIB, renderizado, editor, widgets, localización, diagnóstico y actualizador cuando estén presentes). Definir contratos comunes y adaptadores nativos para nuevas fuentes y capacidades; evitar duplicación y reescrituras sin justificación.
- Mejorar progresivamente la legibilidad y separación de responsabilidades en el código tocado; evitar reformateos masivos o refactorizaciones ajenas al objetivo.
- Investigar y preparar prototipos mínimos para funcionalidades inciertas antes de construirlas por completo. Limitar la investigación improductiva; documentar bloqueos y continuar con otras tareas independientes. No afirmar que una capacidad existe sin evidencia.

## 2. Rendimiento y compatibilidad

- Minimizar CPU, GPU, RAM, E/S y consumo energético; conservar compatibilidad con equipos antiguos dentro de los requisitos soportados. Las funciones opcionales desactivadas deben tener un coste residual mínimo.
- Preferir eventos nativos a polling; usar comprobaciones periódicas de respaldo solo cuando sean necesarias, con intervalos razonables.
- Preservar la calibración del espectro y la respuesta del pulso salvo solicitud expresa del propietario. No cambiar su comportamiento como efecto secundario de una optimización.
- No aceptar optimizaciones como mejoras demostradas sin mediciones comparables. Preparar benchmarks y medir en la fase de validación autorizada; identificar claramente estimaciones y cambios pendientes de medir. Revertir o corregir regresiones antes de publicar estable.
- Añadir dependencias solo con justificación de necesidad, seguridad, licencia, mantenimiento y compatibilidad; preferir las existentes y las APIs nativas.

## 3. Seguridad, privacidad y recuperación

- Aplicar seguridad y privacidad desde el diseño, mínimo privilegio y minimización de datos. No desactivar SIP, Gatekeeper, protecciones de Windows/Linux ni otras medidas del sistema para hacer funcionar WirePulse.
- Tratar widgets HTML y diseños de terceros como contenido no confiable. Aislar orígenes, almacenamiento y acceso a archivos; bloquear permisos sensibles, navegación, descargas y conexiones no autorizadas. Solicitar consentimiento específico para ejecutar contenido activo o permitir red cuando corresponda.
- Almacenar credenciales en mecanismos nativos seguros (DPAPI/Credential Manager, Keychain, Secret Service u opción equivalente). No guardar tokens en texto plano como alternativa silenciosa; migrar credenciales existentes sin exponerlas.
- Validar estrictamente archivos importados y paquetes: rutas, enlaces, tamaños, cantidades, datos malformados y límites de recursos. Proteger configuraciones con escritura atómica y recuperación; conservar diseños, widgets y preferencias.
- Mantener diagnósticos útiles y privados; excluir secretos y redactar datos personales, rutas e identificadores sensibles cuando se exporten. No publicar información local privada en GitHub.
- Verificar procedencia, integridad y autenticidad de actualizaciones estables mediante hashes y firmas criptográficas con una raíz de confianza independiente. Mantener claves privadas fuera del repositorio, de las compilaciones experimentales y de sus credenciales. Si la firma aún no está implementada, documentar el bloqueo y no presentar una publicación como firmada.
- Preparar auditorías de seguridad proporcionales al cambio y pruebas de penetración específicas para superficies sensibles (actualizador, widgets, importación, credenciales, red, Bluetooth/AirPlay); usar datos ficticios y entornos propios autorizados. Ejecutarlas en la fase formal autorizada, nunca contra instalaciones o servicios ajenos.

## 4. Forma de trabajo y ahorro de créditos

- Trabajar autónomamente hasta completar el alcance solicitado, sin detenerse tras el plan ni pedir autorización para cambios rutinarios. Pedir intervención solo ante permisos, operaciones destructivas, decisiones incompatibles o bloqueos reales.
- Inspeccionar el estado actual y el código relevante antes de editar. Preservar cambios existentes y ajenos a la tarea; no revertirlos ni sobrescribirlos. Crear copias de seguridad antes de operaciones arriesgadas o instalaciones.
- Evitar lecturas, refactorizaciones, compilaciones y consultas repetidas. Durante el desarrollo compilar solo las plataformas afectadas; si cambia código compartido, considerar todas las afectadas. Preparar los artefactos de las tres plataformas al cerrar una entrega multiplataforma, según disponibilidad real.
- Distinguir compilación, instalación, validación humana y pruebas automatizadas. Una compilación exitosa no significa que el programa esté probado. No inventar resultados, capacidades, mediciones ni instalaciones; documentar limitaciones y excepciones.
- Mantener documentación breve y actualizada para evitar reconstruir el contexto en cada sesión.

## 5. Checkpoints y prereleases experimentales automáticas

- Trabajar en una rama de desarrollo separada de la estable. Crear commits coherentes y subir automáticamente los avances a GitHub al completar bloques significativos, sin esperar aprobación del propietario. No hacer force-push ni sobrescribir cambios ajenos.
- Crear checkpoints con compilaciones vírgenes, sin pruebas humanas previas ni suites de testing automatizado. Publicar automáticamente como GitHub prereleases experimentales, nunca como releases estables. Las comprobaciones indispensables del compilador/empaquetado no equivalen a testing.
- Identificar cada checkpoint con versión experimental única, fecha y SHA del commit (p. ej. `v5.1.0-exp.001`); adjuntar resumen, artefactos disponibles, plataformas/arquitecturas, limitaciones y etiqueta inequívoca de «experimental / sin testing». No afirmar que se generaron artefactos que no existen; si una compilación falla, conservar el checkpoint del código y explicar qué falta.
- Compilar y empaquetar experimentalmente en entornos locales o remotos disponibles, fuera de GitHub Actions. No ejecutar GitHub Actions para checkpoints: ni por pushes, ni por tags, ni por prereleases. Adaptar los workflows y sus disparadores antes de utilizar esta política para impedir ejecuciones accidentales.
- Conservar checkpoints previos sin sobrescribirlos; excluir las prereleases experimentales de los canales de actualización estable (y no habilitar su distribución automática a otros usuarios sin autorización). No usar credenciales de firma estable para publicarlas.

## 6. Instalación y entrega para pruebas humanas

- Al finalizar un bloque o entrega que deba probar el propietario, instalar la compilación experimental en el Windows local y en el Mac mediante SSH cuando el acceso esté disponible. Preparar Linux con los entornos disponibles; no exigir instalación física si no existe acceso.
- Reutilizar conexiones SSH ya autorizadas, preservar configuraciones y permisos, cerrar únicamente las instancias necesarias de WirePulse y guardar una copia recuperable de la instalación anterior. No eludir permisos ni protecciones.
- Verificar identidad y ubicación de la compilación instalada (versión/SHA y, cuando proceda, proceso iniciado), sin ejecutar pruebas funcionales automáticas ni declarar que la aplicación ha sido validada. Si no se puede instalar o iniciar, informar del bloqueo real.
- Entregar un informe en español (`TESTING-REPORT.es.md` o el documento equivalente existente): novedades, cambios, correcciones, archivos relevantes, estado de instalación, capacidades por plataforma, limitaciones, instrucciones de recuperación y checklist de testing humano con pasos y resultados esperados. Marcar lo no probado.
- El propietario realiza las pruebas humanas. Si detecta fallos, corregir, recompilar, crear otro checkpoint experimental, reinstalar cuando sea posible y actualizar el informe. No declarar estable hasta recibir su aprobación explícita.

## 7. Validación formal y publicación estable

- Solo el propietario puede aprobar una versión estable. La aprobación debe identificar inequívocamente el commit probado; no inferirla de una solicitud de desarrollo, un checkpoint o una compilación correcta.
- Únicamente después del testing humano y visto bueno explícito, iniciar GitHub Actions para ese commit exacto. Ejecutar las comprobaciones obligatorias de Windows, macOS y Linux, las pruebas de regresión, benchmarks, testing visual selectivo de interfaces modificadas y verificaciones de seguridad pertinentes. Preparar cualquier prueba necesaria durante el desarrollo sin ejecutarla en la fase experimental.
- Distinguir resultados reales, simulados y pendientes de hardware; no tratar CI como equivalente a una prueba física. No publicar estable si falta una comprobación obligatoria, falla una prueba o no se satisfacen los requisitos de firma e integridad.
- Si hace falta cambiar el código aprobado, volver a la fase experimental: nuevo commit/checkpoint, instalación, testing humano y nueva aprobación. No publicar silenciosamente un commit diferente.
- Publicar una única release estable para Windows y macOS con versiones coherentes. Omitir Linux mientras dure la pausa. Si vuelve a activarse, incluir Linux en la misma release, notas, manifiesto firmado y hashes SHA-256, siguiendo el mecanismo del repositorio. No reemplazar silenciosamente artefactos de versiones estables anteriores; usar una nueva versión cuando corresponda.
- Ahorrar créditos durante GitHub Actions: evitar polling continuo y descargas de logs completos; consultar estados con intervalos crecientes o ceder el seguimiento al propietario, que puede ver GitHub directamente. Si no hay trabajo útil, finalizar el turno indicando el estado y cómo retomar; no prometer seguimiento en segundo plano. Al recibir noticia de un fallo, consultar solo los jobs y logs relevantes. No relanzar workflows sin identificar la causa. Confirmar el resultado final antes de publicar, o usar un flujo autorizado que publique exclusivamente si todas las validaciones del commit aprobado pasan.

## 8. Documentación persistente

- Mantener este `AGENTS.md` como fuente principal de directrices, con instrucciones locales por plataforma solo si aportan detalles y no contradicen estas reglas.
- Mantener o reutilizar documentación breve de arquitectura, capacidades por plataforma, objetivos pendientes, rendimiento, publicación e informes de pruebas (p. ej. `ARCHITECTURE.md`, `CAPABILITIES.md`, `ROADMAP.md`, `PERFORMANCE.md`, `CONTRIBUTING.md`, `TESTING-REPORT.es.md`). Evitar archivos duplicados; actualizar los existentes antes de crear equivalentes.
- Registrar decisiones técnicas, limitaciones y resultados relevantes cuando cambie el programa. Los documentos y workflows anteriores deben alinearse con esta política; nunca usar instrucciones obsoletas para activar testing prematuro o publicar una estable sin permiso.

## Cumplimiento permanente

Antes de redistribuir registrar origen, licencia, permisos, avisos y huellas de cada recurso o dependencia. Revisar privacidad, mínimos permisos y retención. No reintroducir decodificadores sin fuentes correspondientes acreditadas. Ejecutar scripts/legal-check.py con los paquetes, regenerar SBOM y contrastar el resultado tras la firma. Resolver errores, documentar revisiones y obtener aprobación expresa para licencias, publicación y cambios históricos. No subir secretos ni datos personales.
