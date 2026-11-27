# Diseño de seguridad de ManageSecrets

## Objetivo y modelo de amenazas

**Protege contra:**

- Robo o copia del archivo de la bóveda (equipo perdido, respaldo filtrado, malware que solo lee archivos). Sin la contraseña maestra, el atacante solo puede probar contraseñas, y cada intento cuesta una derivación Argon2id de 64 MiB.
- Manipulación del archivo: cualquier cambio en la cabecera o el contenido se detecta (AES-GCM autentica todo).
- Exposición accidental: portapapeles que se limpia solo y no entra al historial ni a la nube, bloqueo automático, contraseñas ocultas por defecto, opción de ocultar la ventana en capturas.

**No protege contra** (ningún gestor local puede hacerlo por completo):

- Malware con privilegios ejecutándose mientras la bóveda está desbloqueada (keyloggers, lectura de memoria).
- Una contraseña maestra débil o reutilizada. Por eso la app exige al menos 12 caracteres y fortaleza «Fuerte».

## Jerarquía de claves

```
contraseña maestra ──(NFKC + UTF-8)──► Argon2id(sal 256 bits, m=64 MiB, t=3, p=4) ──► KEK (256 bits, nunca se guarda)
                                                                                         │
                                                       AES-256-GCM(AAD = cabecera|"key") │
                                                                                         ▼
                                                    DEK aleatoria de 256 bits (RandomNumberGenerator)
                                                                                         │
                                                   AES-256-GCM(AAD = cabecera|"payload") │ nonce nuevo en cada guardado
                                                                                         ▼
                                                    JSON con todas las entradas y ajustes
```

- **Argon2id**: ganador de la Password Hashing Competition y estandarizado en RFC 9106. Se usa la segunda configuración recomendada por el RFC (t=3, 64 MiB, p=4), igual a los antiguos valores por defecto de Bitwarden y por encima del mínimo de OWASP (19 MiB, t=2, p=1). En un equipo de 2 núcleos tarda ~0.2 s: imperceptible al desbloquear y muy costoso para un ataque masivo. Los parámetros se guardan en la cabecera, así que se pueden subir en el futuro sin romper bóvedas existentes; al cambiar la contraseña maestra se aplican los valores vigentes.
- Las pruebas verifican la librería contra el **vector de prueba oficial de Argon2id** (RFC 9106, sección 5.3).
- **AES-256-GCM** (`System.Security.Cryptography.AesGcm`, implementado por CNG de Windows): cifrado autenticado con nonce aleatorio de 96 bits y etiqueta de 128 bits.
- **Contraseña incorrecta** = la etiqueta GCM de la clave envuelta no coincide. No se guarda ningún hash de la contraseña.
- **Dos niveles de clave** (como Bitwarden y 1Password): permiten cambiar la contraseña maestra sin depender de la anterior y rotar la DEK en ese momento.

## Formato del archivo (`.msvault`, JSON)

```json
{
  "format": "MSVAULT",
  "version": 1,
  "kdf": { "algorithm": "argon2id", "memoryKiB": 65536, "iterations": 3, "parallelism": 4, "salt": "…" },
  "wrappedKey": { "nonce": "…", "ciphertext": "…", "tag": "…" },
  "payload":    { "nonce": "…", "ciphertext": "…", "tag": "…" }
}
```

- La **cabecera autenticada** (AAD) incluye formato, versión, usuario normalizado, parámetros KDF y sal. Copiar la bóveda de un usuario al archivo de otro, o bajar los parámetros KDF, hace fallar el descifrado.
- El nombre del archivo es un **hash del usuario**: no revela el nombre de usuario ni el contenido.
- Los **parámetros KDF se validan** antes de usarse (8 MiB–4 GiB, 1–100 iteraciones, 1–16 hilos), para que un archivo malicioso no provoque un consumo absurdo de memoria.
- **Escritura atómica**: archivo temporal con write-through y luego `File.Replace`, conservando `.bak` (también cifrado). Un corte de luz no deja la bóveda a medias.
- **Cambio de contraseña maestra**: nueva sal, nueva DEK y parámetros vigentes; el estado en memoria solo cambia si el archivo se escribió bien. Luego el `.bak` se sobrescribe con ceros y se borra (en SSD el sistema puede conservar bloques antiguos; es un esfuerzo razonable, no una garantía).

## Memoria

- La DEK vive en un arreglo *pinned* (el recolector de basura no lo copia) y se **sobrescribe con ceros** al bloquear.
- La KEK, los bytes de la contraseña y el JSON descifrado se borran en cuanto dejan de usarse.
- **Limitación conocida de .NET**: las cadenas (`string`) son inmutables y no se pueden borrar. Las contraseñas mostradas en la UI existen como cadenas mientras la bóveda está abierta. Al bloquear se sueltan todas las referencias y se fuerza una recolección para acortar su vida en memoria. Es el mismo compromiso que asumen la mayoría de gestores en .NET o Electron.

## Interfaz

- **Portapapeles**: los datos copiados se marcan con los formatos documentados por Microsoft (`ExcludeClipboardContentFromMonitorProcessing`, `CanIncludeInClipboardHistory = 0`, `CanUploadToCloudClipboard = 0`) para quedar fuera del historial (Win+V) y de la sincronización en la nube. Se borran solos tras 20 s por defecto (configurable), solo si el portapapeles aún contiene lo que copió la app, y también al bloquear o cerrar.
- **Bloqueo automático**: por inactividad del sistema (`GetLastInputInfo`), al bloquear Windows o cambiar de usuario, al suspender y, opcionalmente, al minimizar. Ante un error inesperado, la app también se bloquea.
- **Intentos fallidos**: tras 3 intentos, retraso progresivo de 2, 4, 8, 16 y 30 s. Es una capa de conveniencia; la defensa real ante ataques sin conexión es Argon2id.
- **Capturas de pantalla**: opción para usar `SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE)`.
- **Enlaces**: «Abrir sitio web» solo acepta `http`/`https`, para que una URL guardada no pueda lanzar programas ni otros esquemas.
- **Una sola instancia**: evita que dos ventanas sobrescriban la misma bóveda.
- La app corre **sin privilegios de administrador** y solo escribe en `%LOCALAPPDATA%\ManageSecrets`, una carpeta que Windows ya restringe al usuario actual.

## Fortaleza de contraseñas

El estimador local parte de la entropía teórica (longitud × log2 del alfabeto) y la reduce por patrones que los atacantes prueban primero: contraseñas comunes (lista global y en español) y sus variantes con adornos («Password123!»), palabras comunes, años, secuencias («abc», «123»), repeticiones y filas del teclado. Es deliberadamente conservador. Para contraseñas generadas se muestra la entropía exacta del generador.

El generador usa `RandomNumberGenerator.GetInt32` (CSPRNG del sistema, sin sesgo de módulo), garantiza los mínimos por tipo de carácter y mezcla el resultado con Fisher–Yates.

## Referencias

- RFC 9106 — Argon2 Memory-Hard Function for Password Hashing and Proof-of-Work Applications.
- OWASP Password Storage Cheat Sheet (parámetros mínimos de Argon2id).
- NIST SP 800-63B — Digital Identity Guidelines (normalización Unicode, longitud mínima, listas de contraseñas comunes).
- Microsoft Learn — Clipboard formats: *Cloud Clipboard and Clipboard History Formats*.
- Bitwarden Security Whitepaper y documentación de KDF; 1Password Watchtower (inspiración de la revisión de seguridad).
