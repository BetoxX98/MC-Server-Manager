# MC Server Manager

Scripts en C# para crear y arrancar servidores de Minecraft (Vanilla o Fabric) desde la consola.

## Requisitos

- Windows x64.
- SDK de .NET 10.0.300 o superior.
- Conexión a internet para las descargas.

No hace falta tener Java instalado: el script descarga el que necesita cada versión.

## Crear un servidor

```powershell
dotnet run create-server.cs
```

Pregunta versión, nombre, tipo (Vanilla o Fabric), modpack, EULA y configuración, y al final ofrece arrancarlo.

## Arrancar un servidor existente

```powershell
dotnet run start-server.cs
```

El servidor se abre en una ventana nueva. Para pararlo, escribe `stop` en ella.

## Parámetros

Van después de `--`. Lo que no se indique se pregunta.

```powershell
dotnet run create-server.cs -- --version 1.21.1 --name Survival --type fabric --accept-eula --ram 4
dotnet run start-server.cs -- --version 1.21.1 --name Survival
```

### `create-server.cs`

| Parámetro | Valores | Por defecto |
|---|---|---|
| `--version` | Una versión de `versions.json` | |
| `--name` | Nombre de carpeta válido, único dentro de su versión | |
| `--type` | `vanilla`, `fabric` | `vanilla` |
| `--modpack` | Nombre del `.mrpack`, sin extensión. Requiere `--version` y `--type fabric` | Ninguno |
| `--accept-eula` | Acepta el [EULA de Minecraft](https://aka.ms/MinecraftEULA) | |
| `--ram` | 1 a 64 (GB) | 2 |
| `--max-players` | 1 a 1000 | 20 |
| `--gamemode` | `survival`, `creative`, `adventure`, `spectator` | `survival` |
| `--difficulty` | `peaceful`, `easy`, `normal`, `hard` | `easy` |
| `--port` | 1 a 65535 | 25565 |
| `--online-mode` | `true`, `false` | `true` |
| `--start` | `true`, `false` | `false` |
| `--unattended` | No pregunta nada | |

La columna "Por defecto" es lo que se usa con `--unattended` o si no se configura el servidor.

`start-server.cs` admite `--version`, `--name` y `--unattended`.

Con `--unattended` son obligatorios `--version` y `--name`, y además `--accept-eula` al crear.

Los parámetros se validan antes de descargar o crear nada. Si hay errores, se muestran y el script termina con código 1.

## Estructura

```
create-server.cs         Crea servidores
start-server.cs          Arranca servidores
shared/common.cs         Código común: rutas, parámetros, logs y arranque
versions.json            Catálogo de versiones y enlaces de descarga
modpacks/<versión>/      Aquí se dejan los .mrpack
java/                    Java descargado (compartido)
jars/vanilla/<versión>/  Servidores vanilla descargados
jars/fabric/<versión>/   Servidores Fabric descargados
jars/mods/               Mods descargados de los modpacks
servers/<versión>/<nombre>/
logs/                    Un fichero por cada ejecución
```

`java/`, `jars/`, `servers/` y `logs/` se crean solas y no se suben a Git.

Cada servidor tiene su `server.properties` y un `start.bat` con el comando de arranque. Se pueden editar a mano.

## Modpacks y mods

Los modpacks solo se aplican a servidores Fabric.

1. Exporta el modpack en formato `.mrpack` desde la app de Modrinth.
2. Déjalo en `modpacks/<versión>/`.
3. Elígelo al crear el servidor.

No se comprueba que el modpack corresponda a la versión de la carpeta. Los `.mrpack` no se suben a Git.

Para añadir mods a mano, copia los `.jar` en la carpeta `mods/` del servidor. La mayoría necesitan también Fabric API.

## Catálogo de versiones

```json
{
  "minecraft": "...",
  "java": { "version": 21, "url": "..." },
  "vanillaServer": { "url": "..." },
  "fabricServer": { "url": "..." }
}
```

`fabricServer` solo existe desde la 1.14. La versión más antigua disponible es la 1.2.5, porque Mojang no publica servidor para las anteriores.

## A tener en cuenta

- En el primer arranque, un servidor Fabric descarga por su cuenta el servidor vanilla y sus librerías.
- Los servidores vanilla de la 1.7 a la 1.18 son vulnerables a Log4Shell (CVE-2021-44228). No los abras a internet sin aplicar la mitigación; el script no lo hace.
