# Dependencias

Servicios y software de terceros de los que dependen la [aplicación](app-architecture.md) y la [CLI](cli-architecture.md).

## Servicios en internet

| Servicio | Para qué | Cuándo | Si no está disponible |
|---|---|---|---|
| GitHub (`github.com/adoptium`) | Descargar Java (Temurin) | Al crear un servidor, si esa versión de Java no está descargada | No se puede crear |
| Mojang (`piston-data.mojang.com`, `launcher.mojang.com`) | Descargar el `server.jar` de Vanilla | Al crear, si no está descargado | No se puede crear |
| Fabric (`meta.fabricmc.net`) | Descargar el `.jar` del servidor Fabric | Al crear, si no está descargado | No se puede crear |
| Las direcciones que trae cada `.mrpack` | Descargar los mods del modpack | Al crear con modpack, los mods que no estén descargados | No se puede crear |
| ipify (`api.ipify.org`) | Saber la IP pública | Al copiar la dirección de un servidor | No se copia nada y se avisa |

Las direcciones de Java y de los servidores están en `versions.json`. Lo ya descargado se reutiliza (ver [Datos en disco](cli-architecture.md#datos-en-disco)).

Además, un servidor Fabric descarga por su cuenta el servidor Vanilla y sus librerías en su primer arranque.

## Paquetes

Se descargan de NuGet al compilar.

| Paquete | Versión | Usado por |
|---|---|---|
| Spectre.Console | 0.57.2 | CLI |
| Microsoft.WindowsAppSDK | 2.7.0 | Aplicación |
| CommunityToolkit.WinUI.Controls.SettingsControls | 8.2.251219 | Aplicación |
| H.NotifyIcon.WinUI | 2.4.1 | Aplicación |

## Requisitos del equipo

| | Necesita |
|---|---|
| Ejecutar la CLI | Windows x64 y SDK de .NET 10.0.300 o superior |
| Compilar la aplicación | Windows x64 y SDK de .NET 10 |
| Generar el instalador | Lo anterior e [Inno Setup 6](https://jrsoftware.org/isinfo.php) |
| Usar la aplicación instalada | Windows x64, versión 10 (2004) o posterior |

Java no hay que instalarlo: lo descarga la propia herramienta.
