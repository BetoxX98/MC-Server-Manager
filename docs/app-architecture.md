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

## Conexiones de Bore

`TunnelService` mantiene las conexiones mientras la aplicación está abierta. Cada una es un proceso `bore local` (`BoreTunnel`) y la dirección asignada se lee de su salida. Los procesos van en un *job* de Windows, así que se cierran también si la aplicación falla. Se guardan en `%APPDATA%\McServerManager\connections.json`.

## Datos

Los servidores y las descargas son los mismos de la [CLI](cli-architecture.md#datos-en-disco). La aplicación guarda además sus ajustes, entre ellos la carpeta de servidores.

Los textos están en `Strings.resx` (inglés y español) y las explicaciones de la configuración en `Assets/property-help.json`.
