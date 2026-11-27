<div align="center">

<img src="src/ManageSecrets.App/Assets/logo.png" width="96" alt="Logo de ManageSecrets" />

# ManageSecrets

**Administrador de contraseñas nativo para Windows, local y de código abierto.**

Guarda, organiza y genera contraseñas con especificaciones. Todo se cifra con AES-256-GCM y Argon2id y se queda **solo en tu equipo**: sin servidores, sin nube, sin telemetría.

![.NET 10](https://img.shields.io/badge/.NET-10%20LTS-512BD4)
![WPF](https://img.shields.io/badge/UI-WPF-0C54C2)
![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)
![Licencia MIT](https://img.shields.io/badge/licencia-MIT-green)

</div>

<p align="center">
  <img src="docs/screenshots/login.png" width="49%" alt="Pantalla de inicio de sesión" />
  <img src="docs/screenshots/boveda.png" width="49%" alt="Bóveda" />
</p>

> **English summary:** ManageSecrets is an open-source, offline password manager for Windows built with C#, WPF and .NET 10. Vaults are encrypted locally with Argon2id + AES-256-GCM and never leave your machine. The documentation is in Spanish; build steps work as-is (`dotnet run --project src/ManageSecrets.App`).

---

## Contenido

- [Características](#características)
- [Requisitos](#requisitos)
- [Ejecutar desde el código](#ejecutar-desde-el-código)
- [Versión portable (un solo .exe)](#versión-portable-un-solo-exe)
- [Instalador para Windows](#instalador-para-windows)
- [Publicar una versión en GitHub](#publicar-una-versión-en-github)
- [Seguridad](#seguridad)
- [Atajos de teclado](#atajos-de-teclado)
- [Estructura del proyecto](#estructura-del-proyecto)
- [Pruebas](#pruebas)
- [Contribuir](#contribuir)
- [Hoja de ruta](#hoja-de-ruta)
- [Licencia y créditos](#licencia-y-créditos)

## Características

| Área | Detalle |
|---|---|
| **Acceso** | Usuario + contraseña maestra, varias bóvedas por equipo, retraso progresivo tras intentos fallidos, aviso de Bloq Mayús y pantalla de bloqueo que recuerda al usuario |
| **Bóveda** | Diseño de 3 paneles (navegación · lista · detalle) inspirado en 1Password y Bitwarden; categorías, favoritos y búsqueda instantánea que ignora acentos y mayúsculas |
| **Entradas** | Título, usuario, contraseña, sitio web, notas, categoría, favorito e historial de las últimas 10 contraseñas |
| **Generador** | Longitud de 4 a 128, mayúsculas/minúsculas/números/símbolos, mínimos por tipo, símbolos permitidos, caracteres excluidos y opción de evitar caracteres ambiguos; muestra la entropía y colorea números y símbolos |
| **Revisión de seguridad** | Puntuación de salud y detección de contraseñas débiles, repetidas o con más de un año (estilo Watchtower), 100 % local |
| **Portapapeles** | Se limpia solo (20 s por defecto) y se excluye del historial de Windows (Win+V) y del portapapeles en la nube |
| **Bloqueo automático** | Por inactividad del sistema, al bloquear Windows o suspender el equipo y, opcionalmente, al minimizar |
| **Privacidad** | Opción para ocultar la ventana en capturas de pantalla y al compartir pantalla |

## Requisitos

| Para | Necesitas |
|---|---|
| **Usar** la app publicada | Windows 10 (2004+) u 11, x64. No hace falta instalar .NET |
| **Compilar** | Visual Studio 2026 con la carga de trabajo *Desarrollo de escritorio de .NET* (incluye el SDK de .NET 10), o solo el [SDK de .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0) |
| **Crear el instalador** | Además, [Inno Setup](https://jrsoftware.org/isinfo.php) 7 (o 6.3+), gratuito |

> Se usa .NET 10 porque es la versión LTS vigente (soporte hasta noviembre de 2028). .NET 8 y 9 dejaron de recibir parches de seguridad el 10 de noviembre de 2026.

## Ejecutar desde el código

```powershell
git clone https://github.com/g4br13lg4l4n/manage-secrets.git
cd manage-secrets
dotnet run --project src/ManageSecrets.App
```

O abre `ManageSecrets.sln` en Visual Studio y presiona **F5** (el proyecto de inicio es `ManageSecrets.App`).

La primera vez verás **Crea tu bóveda**: elige un usuario y una contraseña maestra de al menos 12 caracteres con fortaleza «Fuerte». Una frase de 4 o más palabras funciona muy bien.

## Versión portable (un solo .exe)

Genera un único `ManageSecrets.exe` **autocontenido**: incluye el runtime de .NET, así que funciona en cualquier Windows 10/11 x64 sin instalar nada. Puedes copiarlo a otra carpeta, a otro equipo o a una USB.

Elige **una** de estas tres formas:

**A. Script (recomendado)**

```powershell
powershell -ExecutionPolicy Bypass -File .\build\crear-instalador.ps1 -SoloExe
```

**B. Visual Studio**

Clic derecho en **ManageSecrets.App** › **Publicar** › perfil **Win-x64** › **Publicar**.

**C. Línea de comandos**

```powershell
dotnet publish src/ManageSecrets.App -c Release -r win-x64 --self-contained true -p:PublishProfile=Win-x64
```

**Resultado:** `artifacts\publish\win-x64\ManageSecrets.exe`

Detalles del perfil ([`Win-x64.pubxml`](src/ManageSecrets.App/Properties/PublishProfiles/Win-x64.pubxml)):

- Un solo archivo (`PublishSingleFile`) con las DLL nativas de WPF incluidas (`IncludeNativeLibrariesForSelfExtract`); se extraen a `%TEMP%\.net` la primera vez que se abre.
- Precompilado con ReadyToRun para que la ventana aparezca antes.
- Sin compresión interna, para arrancar más rápido. El archivo pesa bastante porque lleva todo .NET dentro.

> **¿Dónde quedan mis datos en modo portable?** El `.exe` es portable, pero las bóvedas se guardan en el perfil de Windows de cada equipo (`%LOCALAPPDATA%\ManageSecrets\vaults`), no junto al ejecutable. Para llevar tu bóveda a otro equipo, copia el archivo `.msvault` a esa misma carpeta. Sigue cifrado, así que puedes moverlo con seguridad.

## Instalador para Windows

Crea un `Setup.exe` clásico con [Inno Setup](https://jrsoftware.org/isinfo.php).

### 1. Instala Inno Setup (una sola vez)

```powershell
winget install JRSoftware.InnoSetup
```

También puedes descargarlo de [jrsoftware.org](https://jrsoftware.org/isdl.php) o usar `scoop install inno-setup`.

### 2. Genera el instalador

```powershell
powershell -ExecutionPolicy Bypass -File .\build\crear-instalador.ps1
```

El script [`build/crear-instalador.ps1`](build/crear-instalador.ps1) hace tres pasos:

1. Ejecuta las pruebas. Si alguna falla, se detiene; omítelas con `-SinPruebas`.
2. Publica el `.exe` portable.
3. Compila [`installer/ManageSecrets.iss`](installer/ManageSecrets.iss) con Inno Setup.

**Resultado:** `artifacts\installer\ManageSecrets-Setup-<versión>.exe`

<details>
<summary>Hacerlo a mano, sin el script</summary>

1. Publica el `.exe` con cualquiera de las formas de la sección anterior.
2. Abre `installer\ManageSecrets.iss` en Inno Setup y pulsa **Compilar**, o desde la terminal:

   ```powershell
   & "$env:ProgramFiles\Inno Setup 7\ISCC.exe" /DMyAppVersion=0.1.0 .\installer\ManageSecrets.iss
   ```

</details>

### Qué hace el instalador

- Instala **por usuario y sin pedir administrador** en `%LOCALAPPDATA%\Programs\ManageSecrets`. En el asistente se puede elegir instalar para todos los usuarios.
- Crea un acceso en el menú Inicio y, si lo marcas, en el escritorio.
- Registra el desinstalador en **Configuración › Aplicaciones**.
- Si ManageSecrets está abierto, pide cerrarlo antes de actualizar.
- **Nunca borra tus bóvedas** al desinstalar ni al actualizar.

Instalación desatendida (por ejemplo, para varios equipos):

```powershell
.\ManageSecrets-Setup-0.1.0.exe /VERYSILENT /SUPPRESSMSGBOXES
```

### Nuevas versiones

1. Cambia `<Version>` en [`Directory.Build.props`](Directory.Build.props).
2. Vuelve a ejecutar el script.

El nuevo instalador actualiza encima de la versión anterior. **No cambies el `AppId`** de `ManageSecrets.iss`: es lo que Windows usa para reconocer que es la misma aplicación.

### Aviso de SmartScreen

Los ejecutables no están firmados digitalmente, así que la primera vez Windows puede mostrar «Windows protegió tu PC». Pulsa **Más información › Ejecutar de todas formas**. Para distribuir a muchas personas conviene firmar el `.exe` y el instalador con un certificado de firma de código.

## Publicar una versión en GitHub

1. Genera el instalador con el script.
2. Calcula las huellas SHA-256 para que otros puedan verificar las descargas:

   ```powershell
   Get-FileHash .\artifacts\installer\*.exe, .\artifacts\publish\win-x64\ManageSecrets.exe -Algorithm SHA256
   ```

3. En GitHub: **Releases › Draft a new release**, crea la etiqueta `v0.1.0` y adjunta el instalador y el `.exe` portable, con las huellas en la descripción.

## Seguridad

```
contraseña maestra ─► Argon2id (64 MiB · 3 iteraciones · 4 hilos) ─► KEK (no se guarda)
                                                                    │ AES-256-GCM
                                                                    ▼
                                           clave de datos aleatoria de 256 bits (DEK)
                                                                    │ AES-256-GCM, nonce nuevo en cada guardado
                                                                    ▼
                                           toda la bóveda: entradas y ajustes
```

- **Argon2id** con la segunda configuración recomendada por RFC 9106, por encima del mínimo de OWASP. Las pruebas verifican la librería contra el vector oficial del RFC.
- **AES-256-GCM** autentica también la cabecera: formato, parámetros KDF, sal y usuario. Cualquier alteración del archivo, o copiarlo al usuario de otra persona, se detecta.
- Escritura atómica con respaldo `.bak` cifrado. Cambiar la contraseña maestra renueva la sal y la clave de datos y elimina el respaldo antiguo.
- La clave en memoria se borra al bloquear. Ver limitaciones en el documento de diseño.

**Diseño completo y modelo de amenazas:** [docs/SEGURIDAD.md](docs/SEGURIDAD.md)

**Dónde están tus datos:** `%LOCALAPPDATA%\ManageSecrets\vaults\*.msvault` (el nombre del archivo es un hash del usuario). `app.json` solo guarda el último usuario si marcas «Recordar mi usuario».

> ⚠️ Si olvidas tu contraseña maestra **no hay forma de recuperar la bóveda**. Haz copias del archivo `.msvault`; siguen cifradas.

¿Encontraste una vulnerabilidad? Repórtala de forma privada siguiendo [SECURITY.md](SECURITY.md).

## Atajos de teclado

| Atajo | Acción |
|---|---|
| `Ctrl+N` | Nueva entrada |
| `Ctrl+F` | Buscar (flecha abajo salta a los resultados) |
| `Ctrl+C` / `Ctrl+B` | Copiar contraseña / usuario de la entrada seleccionada |
| `Ctrl+U` | Abrir el sitio web |
| `Ctrl+E` / `Ctrl+S` | Editar / guardar |
| `Supr` | Eliminar (con confirmación) |
| `Ctrl+G` | Generador |
| `Ctrl+L` | Bloquear ahora |
| `Esc` | Cerrar diálogo, cancelar edición o limpiar la búsqueda |

## Estructura del proyecto

```
ManageSecrets.sln
Directory.Build.props        Versión y opciones comunes
build/crear-instalador.ps1   Pruebas + .exe portable + instalador en un paso
installer/ManageSecrets.iss  Script de Inno Setup
docs/                        Diseño de seguridad y capturas
src/
  ManageSecrets.Core/        Lógica sin interfaz (multiplataforma y probada)
    Crypto/                  Argon2id, AES-256-GCM y manejo de claves en memoria
    Vault/                   Formato de archivo, apertura/guardado y cambio de contraseña
    Passwords/               Generador, estimador de fortaleza, política maestra y revisión de seguridad
    Models/                  Entradas y ajustes
  ManageSecrets.App/         App WPF (MVVM sin dependencias externas)
    Themes/                  Paleta oscura y estilos de todos los controles
    Views/ ViewModels/       Acceso, bóveda, detalle, editor, generador y configuración
    Controls/                SecretBox, StrengthMeter, ColoredPasswordText, Spinner
    Services/                Portapapeles seguro, autobloqueo e interop con Windows
    Properties/PublishProfiles/Win-x64.pubxml
tests/
  ManageSecrets.Core.Tests/  Pruebas xUnit
```

## Pruebas

```powershell
dotnet test
```

49 pruebas cubren el cifrado (incluido el vector de prueba de Argon2id de RFC 9106), la detección de manipulaciones, el cambio de contraseña maestra, el generador, el estimador de fortaleza y la revisión de seguridad. En Visual Studio están en el **Explorador de pruebas**.

## Contribuir

¡Las contribuciones son bienvenidas!

1. Haz un fork y crea una rama: `git checkout -b mi-mejora`.
2. Asegúrate de que `dotnet test` pase y agrega pruebas para la lógica nueva en `ManageSecrets.Core`.
3. Abre un Pull Request explicando el cambio.

Reglas para cambios relacionados con cifrado:

- Usa solo primitivas estándar (`System.Security.Cryptography` o librerías auditadas).
- Nunca guardes secretos sin cifrar en disco.
- Documenta el cambio en [docs/SEGURIDAD.md](docs/SEGURIDAD.md).

## Hoja de ruta

- [ ] Desbloqueo con Windows Hello (clave protegida por TPM)
- [ ] Generador de frases de contraseña (lista diceware en español)
- [ ] Importar/exportar (CSV de Bitwarden/Chrome y respaldo cifrado)
- [ ] Códigos TOTP (2FA) por entrada
- [ ] Modo portable con la bóveda junto al `.exe` (para USB)
- [ ] Tema claro y seguimiento del tema de Windows
- [ ] Compilación y publicación automática con GitHub Actions

## Licencia y créditos

Distribuido bajo la licencia [MIT](LICENSE).

- Argon2id: [Konscious.Security.Cryptography](https://github.com/kmaragon/Konscious.Security.Cryptography) (MIT).
- Íconos: Segoe Fluent Icons / Segoe MDL2 Assets, incluidas en Windows.
- Ideas de usabilidad: 1Password, Bitwarden y KeePassXC.
