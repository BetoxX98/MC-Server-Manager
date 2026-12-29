# Arquitectura de la CLI

Scripts de C# (.NET 10) en `cli/`, que se ejecutan con `dotnet run`, sin proyecto propio. Localizan la raíz del proyecto subiendo hasta `versions.json`. La consola se dibuja con Spectre.Console y la lógica está en una librería, `McServerManager.Core`.

## Estructura

```mermaid
flowchart TD
    subgraph Scripts
        create[cli/create-server.cs]
        start[cli/start-server.cs]
        stop[cli/stop-server.cs]
        delete[cli/delete-server.cs]
        bore[cli/install-bore.cs]
    end
    common[cli/common.cs<br>parámetros y mensajes]
    core[shared/<br>McServerManager.Core]
    disk[(Disco)]
    web([Mojang · Fabric · Adoptium · Modrinth · Bore])

    Scripts --> common
    Scripts --> core
    core --> disk
    core --> web
```

| Capa | Qué hace | Regla |
|---|---|---|
| Scripts | Preguntan y muestran | Uno por acción |
| `cli/common.cs` | Lee parámetros y selecciona servidor | Se incluye en cada script con `#:include` |
| `shared/` | Descarga, crea, arranca, para y borra | No pregunta ni pinta nada |

## La librería

| Área | Clases principales |
|---|---|
| Catálogo y rutas | `VersionCatalog`, `AppPaths` |
| Creación | `ServerCreator`, `Downloader`, `JavaInstaller`, `ModpackInstaller`, `ServerBuilder` |
| Servidores creados | `ServerCatalog`, `ServerLauncher`, `ServerControl` |
| Herramientas de terceros | `BoreInstaller`, `BoreTunnel`, `BorePorts` |
| Comunes | `SessionLog`, `Validation`, `Strings` (textos en `.resx`) |

## Crear un servidor

```mermaid
flowchart LR
    A[Validar<br>parámetros] --> B[Preguntar<br>lo que falte] --> C[Descargar Java,<br>servidor y mods] --> D[Crear la<br>carpeta]
```

## Saber si está encendido y pararlo

No se guarda ningún estado: se pregunta a Windows qué proceso Java tiene abiertos el `.jar` o el mundo del servidor (`ServerControl`).

Para pararlo se envía `stop`:

1. Si quien lo abrió atiende el canal local (`AppChannel`, una tubería con nombre), se le pide a él.
2. Si no, se escribe en la ventana del servidor (`ProcessInterop`).

## Datos en disco

| Ruta | Contenido |
|---|---|
| `versions.json` | Versiones disponibles y sus descargas |
| `java/`, `jars/` | Caché compartida entre servidores |
| `bore/` | Bore, en la versión indicada en `versions.json` |
| `modpacks/<versión>/` | Modpacks `.mrpack` |
| `servers/<versión>/<nombre>/` | Un servidor: mundo, configuración y `start.bat` |
| `logs/` | Un fichero por ejecución |

`java/`, `jars/`, `bore/`, `servers/` y `logs/` se crean solas y no se suben a Git.

### Catálogo de versiones

```json
{
  "minecraft": "...",
  "java": { "version": 21, "url": "..." },
  "vanillaServer": { "url": "..." },
  "fabricServer": { "url": "..." }
}
```

`fabricServer` solo existe desde la 1.14. La versión más antigua disponible es la 1.2.5, porque Mojang no publica servidor para las anteriores.
