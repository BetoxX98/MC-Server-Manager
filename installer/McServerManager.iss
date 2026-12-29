; Instalador de MC Server Manager (Inno Setup 6). Lo genera cli/build-installer.cs.

; Carpeta con la aplicacion ya publicada.
#ifndef PublishDir
  #define PublishDir "..\artifacts\publish"
#endif

#define AppName "MC Server Manager"
#define AppExe "McServerManager.exe"
#define AppVersion GetVersionNumbersString(AddBackslash(PublishDir) + AppExe)

[Setup]
; Identifica la aplicacion al actualizar y desinstalar: no cambiarlo nunca.
AppId={{7C1B0F52-3E0A-4C9B-9E3D-5A2F6B8D4E17}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=BetoxX98
AppPublisherURL=https://github.com/BetoxX98

; En la carpeta del usuario y sin administrador: la aplicacion escribe en su propia carpeta
; (Java, .jar, servidores y logs). Por eso tampoco se deja elegir otra.
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\{#AppName}
DisableDirPage=yes
DisableProgramGroupPage=yes

ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041

; Hay que cerrar la aplicacion, tambien la de la bandeja, antes de instalar o desinstalar.
AppMutex=McServerManager.SingleInstance

; La licencia en texto plano: el asistente no interpreta Markdown. Mantenerla igual que LICENSE.md.
LicenseFile=license.txt
OutputDir=..\artifacts
OutputBaseFilename=MCServerManager-Setup-{#AppVersion}
SetupIconFile=..\app\Assets\AppIcon.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs
; El catalogo de versiones marca ademas la carpeta raiz de la aplicacion.
Source: "..\versions.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE.md"; DestDir: "{app}"; Flags: ignoreversion
; Avisos de las librerias incluidas. Actualizarlo si cambian los paquetes o la version de .NET.
Source: "THIRD-PARTY-NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; No se crea nada al instalar: solo se quita al desinstalar el arranque con Windows, si se activo.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "McServerManager"; Flags: dontcreatekey uninsdeletevalue

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
