# Créditos opcionales · Procedimiento local sin desplegar

El webhook solo admite una donación pública con token de servidor e identificador válido. No registrar cuerpo, encabezados, token, correo, importe, mensaje ni el nombre recibido. Revisar acceso y retención en Cloudflare, registros de observabilidad, copias históricas, límites de solicitudes y acuerdo aplicable antes de producción. No usar acceso público a la base.

1. Preparar copia privada recuperable y validar primero en una D1 vacía o con datos ficticios. Aplicar optin.sql antes de actualizar el Worker. No habilita automáticamente registros anteriores. En una emergencia desactivar la lista, sin volver al código que publicaba con una sola aprobación.
2. Proporcionar una vía privada y verificar al donante con referencia del evento sin pedir credenciales. Solicitar por separado «Quiero que WirePulse muestre públicamente el alias que indico en la aplicación y su lista web durante un máximo de doce meses. Entiendo que puedo retirar mi autorización por el canal privado». Aportar la información de privacidad antes. La negativa no afecta al uso ni al pago.
3. Guardar evidencia mínima privada de la respuesta, fecha y versión del texto. Asociar solo una referencia opaca. Validar alias plano de hasta 80 caracteres, sin controles, URL ni datos de contacto. Usar sentencias parametrizadas en lote y revisar antes de aprobar.

~~~sql
INSERT INTO credit_optins(message_id,alias,evidence_ref,granted,expires)
SELECT message_id,?1,?2,unixepoch(),unixepoch()+31536000 FROM donations WHERE message_id=?3;
UPDATE donations SET approved=1 WHERE message_id=?1 AND EXISTS
(SELECT 1 FROM credit_optins c WHERE c.message_id=donations.message_id);
~~~

Para retirar, verificar el evento, desactivar primero la aprobación y eliminar su fila de credit_optins en un lote privado. Si hay varias aportaciones atender todas las solicitadas. Comprobar la lista sin caché y confirmar la retirada. Caduca la exposición automáticamente. Acordar y ejecutar por separado la purga de eventos sin autorización, datos históricos y pruebas caducadas, incluidas copias y excepciones legales. No confundir caducidad de visibilidad con borrado. No se ha aplicado ninguna migración real.
