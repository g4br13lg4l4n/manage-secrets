; =============================================================================
;  Instalador de ManageSecrets  (Inno Setup 7, o 6.3 o superior)
;
;  La forma fácil:  powershell -ExecutionPolicy Bypass -File .\build\crear-instalador.ps1
;  Manual:          1) publica con el perfil Win-x64   2) abre este archivo en Inno Setup y pulsa Compilar
;  Resultado:       artifacts\installer\ManageSecrets-Setup-<versión>.exe
; =============================================================================

#define MyAppName "ManageSecrets"
#ifndef MyAppVersion
  #define MyAppVersion "0.1.0"
#endif
#define MyAppPublisher "ManageSecrets"
#define MyAppExeName "ManageSecrets.exe"
#define PublishDir "..\artifacts\publish\win-x64"

#if !FileExists(AddBackslash(SourcePath) + PublishDir + "\" + MyAppExeName)
  #error "No se encontró artifacts\publish\win-x64\ManageSecrets.exe. Ejecuta build\crear-instalador.ps1 o publica primero con el perfil Win-x64."
#endif

[Setup]
; El AppId identifica la app para actualizar/desinstalar. No lo cambies entre versiones.
AppId={{84B38246-135F-4804-BD89-E095D93D0B74}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
VersionInfoVersion={#MyAppVersion}
VersionInfoDescription=Instalador de {#MyAppName}

; Instalación por usuario y sin permisos de administrador:
; queda en %LOCALAPPDATA%\Programs\ManageSecrets. Se puede elegir "para todos los usuarios".
DefaultDirName={autopf}\{#MyAppName}
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
DisableProgramGroupPage=yes

ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0

; Si la app está abierta, el instalador pide cerrarla (mismo mutex que usa App.xaml.cs).
AppMutex=Local\ManageSecrets.SingleInstance
CloseApplications=yes

SetupIconFile=..\src\ManageSecrets.App\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
WizardStyle=modern

OutputDir=..\artifacts\installer
OutputBaseFilename={#MyAppName}-Setup-{#MyAppVersion}
Compression=lzma2/ultra64
SolidCompression=yes

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent

; Importante: tus bóvedas viven en %LOCALAPPDATA%\ManageSecrets y NO se borran al
; desinstalar ni al actualizar. Para eliminarlas, borra esa carpeta a mano.
