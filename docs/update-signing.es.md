# Firma del actualizador estable

El formato de actualización estable a partir de 5.3.0 utiliza `UPDATE-MANIFEST.json` y `UPDATE-MANIFEST.sig`. El manifiesto vincula la etiqueta, el commit y el SHA-256 y tamaño de cada archivo. La firma usa ECDSA P-256 con SHA-256 y codificación DER. Los clientes verifican el manifiesto con la clave pública incluida en su compilación. El actualizador hereda las reglas anteriores para versiones anteriores a 5.3.0.

## Aprovisionamiento

1. El custodio de releases genera una clave ECDSA en la curva `prime256v1` fuera del repositorio. La clave privada debe quedar bajo custodia del responsable de releases.
2. Exportar únicamente la clave pública PEM y versionarla en `desktop/Assets/update-root.pem`. Distribuir el paquete inicial que contiene esa clave mediante un canal de confianza. Una clave descargada de la propia release no sirve como raíz.
3. Guardar la clave privada PEM en el secreto de GitHub Actions `WIREPULSE_UPDATE_SIGNING_KEY_PEM`. El workflow solo la entrega al paso de firma estable. Los paquetes experimentales se generan sin ella.
4. Tras la revisión humana, despachar el workflow multiplataforma sobre la etiqueta estable exacta con el SHA autorizado por el propietario en `approved_commit`. El workflow verifica la clave pública, la identidad de todos los paquetes y la firma antes de completar la publicación.

La firma del manifiesto es independiente de Authenticode y de Developer ID/notarización. No reutilizar claves privadas de esos sistemas. La clave pública debe estar presente antes de compilar el candidato definitivo. La publicación falla cuando falta la clave o el secreto, o si no se corresponden.

## Validación formal pendiente

Verificar con una clave de prueba separada la firma válida y el rechazo de manifiestos alterados, firmas inválidas, etiquetas incompatibles, archivos truncados, identidades antiguas y discrepancias de tamaño o SHA-256. Confirmar que las compilaciones experimentales no se ofrecen por el actualizador estable y que un fallo en cualquiera de las plataformas impide publicar.

La raíz pública P-256 está aprovisionada y el secreto de Actions existe. La copia local de custodia está cifrada con DPAPI para el usuario de Windows que preparó la clave. En una carpeta de prueba se ejecutó el firmante de producción con artefactos ficticios. OpenSSL aceptó el manifiesto original y rechazó el manifiesto después de modificarlo. La validación no publicó artefactos ni utilizó el secreto de GitHub Actions.
