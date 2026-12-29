# Arquitectura de la aplicación

Aplicación de escritorio WinUI 3 (.NET 10, x64), sin empaquetar. Usa la misma librería que la [CLI](cli-architecture.md), `McServerManager.Core`: la aplicación pone la interfaz y la librería, la lógica.

No depende de los scripts ni los ejecuta. Lo compartido está en `shared/`.

## Estructura

```mermaid
flowchart TD
    subgraph app[app/]
        ui[Ventana, páginas y<br>panel de la bandeja]
        services[Services]
    end
    cli[CLI<br>scripts]
    core[shared/<br>McServerManager.Core]
    java[Proceso Java<br>del servidor]

    ui --> services
    services --> core
    cli --> core
    core <-->|consola redirigida| java
    cli -.->|pide parar<br>por el canal local| services
```

## La aplicación

| Pieza | Qué hace |
|---|---|
| `App` | Arranque, instancia única e icono de la bandeja |
| `MainWindow`, `MainView` | Ventana, navegación y tamaño según la página |
| `Pages/` | Mis servidores, crear, detalle y ajustes |
| `TrayWindow`, `TrayPanel` | Panel de la bandeja |
| `ServerService` | Estado de los servidores: el único punto por el que las páginas actúan sobre ellos |
| `SettingsService`, `StartupService`, `TrayIconService` | Ajustes, arranque con Windows e icono |

## Cómo fluye la información

`ServerService` avisa con un evento cuando algo cambia y las páginas se repintan. No hay framework de MVVM.

## Servidores propios y externos

| | Abierto por la aplicación | Abierto fuera |
|---|---|---|
| Proceso | `ServerProcess`, sin ventana y con la consola redirigida | Su propia ventana |
| Cómo se detecta | Lo tiene la aplicación | Se comprueba cada 3 segundos |
| Consola y jugadores | Sí | No |
| Parar | `stop` por su entrada | `ServerControl`, igual que la [CLI](cli-architecture.md#saber-si-está-encendido-y-pararlo) |

## Instalador

`cli/build-installer.cs` publica la aplicación con .NET incluido y la empaqueta con Inno Setup, según `installer/McServerManager.iss`.

- Se instala en `%LOCALAPPDATA%\Programs\MC Server Manager`, sin administrador, porque la aplicación escribe en su propia carpeta.
- Al actualizar o desinstalar se conservan los servidores, las descargas, los logs y los ajustes.
- No está firmado, así que Windows puede avisar al ejecutarlo.
- Instala junto a la aplicación los avisos de las librerías incluidas (`installer/THIRD-PARTY-NOTICES.txt`). Hay que actualizarlo si cambian los paquetes o la versión de .NET.

## Dependencias externas

Las descargas, los servicios de internet y los paquetes están en [Dependencias](dependencies.md).

## Datos

Los servidores y las descargas son los mismos de la [CLI](cli-architecture.md#datos-en-disco). La aplicación guarda además sus ajustes, entre ellos la carpeta de servidores.

Los textos están en `Strings.resx` (inglés y español) y las explicaciones de la configuración en `Assets/property-help.json`.
