# MC Server Manager: línea de comandos

Scripts para crear, arrancar, parar y borrar servidores de Minecraft desde la consola, y para instalar Bore. Muestran sus textos en inglés.

1. [Funcionalidades](#1-funcionalidades)
2. [Comandos](#2-comandos)
3. [Crear un servidor](#3-crear-un-servidor)
4. [Arrancar, parar y borrar](#4-arrancar-parar-y-borrar)
5. [Lo que la CLI no hace](#5-lo-que-la-cli-no-hace)

---

## 1. Funcionalidades

### Crear servidores

- Servidores **Vanilla** o **Fabric**, en cualquier versión del catálogo (`versions.json`).
- Configuración: memoria RAM, máximo de jugadores, modo de juego, dificultad, puerto y modo online.
- **Modpacks** de Modrinth (`.mrpack`) en los servidores Fabric.
- Descarga automática de Java, del servidor y de los mods. Lo ya descargado se reutiliza.
- Barra de progreso de las descargas.
- Opción de arrancar el servidor al terminar.

### Arrancar servidores

- Elegir uno de los ya creados, por versión y nombre.
- El servidor se abre en una ventana nueva, donde se escriben sus comandos.

### Parar y borrar servidores

- Parar un servidor encendido, lo haya abierto la aplicación, un script o su `start.bat`.
- Borrar un servidor con su mundo. Si está encendido, hay que pararlo antes.
- **Solo puede haber un servidor encendido a la vez.**

### Instalar Bore

- Comprueba si [Bore](https://github.com/ekzhang/bore) está instalado y, si no, lo descarga en `bore/`. Es una herramienta de terceros para abrir un servidor a internet.

### Forma de uso

- **Interactiva:** pregunta lo que falte. Las listas permiten buscar escribiendo.
- **Con parámetros:** lo que se indique no se pregunta.
- **Desatendida:** con `--unattended` no pregunta nada.

### Comprobaciones y registro

- Los parámetros se validan antes de descargar o crear nada, y los errores se muestran todos juntos.
- El nombre debe ser válido como carpeta y no repetirse dentro de su versión.
- Sin aceptar el [EULA de Minecraft](https://aka.ms/MinecraftEULA) no se crea nada.
- Cada ejecución deja un registro en `logs/`.

---

## 2. Comandos

Requisitos: Windows x64, SDK de .NET 10.0.300 o superior y conexión a internet.

| Comando | Qué hace |
|---|---|
| `dotnet run cli/create-server.cs` | Crea un servidor preguntando los datos |
| `dotnet run cli/start-server.cs` | Arranca un servidor preguntando cuál |
| `dotnet run cli/stop-server.cs` | Para un servidor encendido |
| `dotnet run cli/delete-server.cs` | Borra un servidor |
| `dotnet run cli/install-bore.cs` | Instala Bore si no lo está. No admite parámetros |

Los parámetros van después de `--`:

```powershell
# Crear indicando algunos datos; el resto se pregunta
dotnet run cli/create-server.cs -- --version 1.21.1 --name Survival --type fabric

# Crear y arrancar sin ninguna pregunta
dotnet run cli/create-server.cs -- --unattended --accept-eula --version 1.21.1 --name Survival --ram 4 --start true

# Arrancar sin ninguna pregunta
dotnet run cli/start-server.cs -- --unattended --version 1.21.1 --name Survival

# Parar
dotnet run cli/stop-server.cs -- --version 1.21.1 --name Survival

# Parar si hace falta y borrar, sin preguntas
dotnet run cli/delete-server.cs -- --unattended --stop --version 1.21.1 --name Survival
```

---

## 3. Crear un servidor

### Preguntas, en orden

| Pregunta | Respuesta por defecto | Cuándo aparece |
|---|---|---|
| Versión de Minecraft | | Si falta `--version` |
| Nombre del servidor | | Si falta `--name` |
| Tipo | Vanilla | Si falta `--type` y la versión admite Fabric |
| Añadir un modpack y cuál | No | Con Fabric, si hay algún `.mrpack` para la versión |
| Aceptar el EULA | No | Si falta `--accept-eula` |
| ¿Configurar el servidor? | No | Si no se ha indicado ningún parámetro de configuración |
| RAM, jugadores, modo de juego, dificultad, puerto y modo online | Los de la tabla siguiente | Si se responde que sí, o las que falten si ya se indicó alguna |
| ¿Arrancar ahora? | Sí | Si falta `--start` |

### Parámetros

| Parámetro | Valores | Por defecto |
|---|---|---|
| `--version` | Una versión del catálogo | |
| `--name` | Nombre del servidor | |
| `--type` | `vanilla`, `fabric` | `vanilla` |
| `--modpack` | Nombre del `.mrpack` sin extensión. Exige `--version` y `--type fabric` | Ninguno |
| `--accept-eula` | Sin valor | |
| `--ram` | 1 a 64 (GB) | 2 |
| `--max-players` | 1 a 1000 | 20 |
| `--gamemode` | `survival`, `creative`, `adventure`, `spectator` | `survival` |
| `--difficulty` | `peaceful`, `easy`, `normal`, `hard` | `easy` |
| `--port` | 1 a 65535 | 25565 |
| `--online-mode` | `true`, `false` | `true` |
| `--start` | `true`, `false` | `false` en modo desatendido |
| `--unattended` | Sin valor. Exige `--version`, `--name` y `--accept-eula` | |

La columna "Por defecto" es lo que se usa con `--unattended` o si no se configura el servidor.

### Modpacks

Solo se aplican a servidores Fabric.

1. Exporta el modpack en formato `.mrpack` desde la app de Modrinth.
2. Déjalo en `modpacks/<versión>/`.
3. Elígelo al crear el servidor.

No se comprueba que el modpack corresponda a la versión de la carpeta. Los `.mrpack` no se suben a Git.

Para añadir mods a mano, copia los `.jar` en la carpeta `mods/` del servidor. La mayoría necesitan también Fabric API.

### Resultado

El servidor queda en `servers/<versión>/<nombre>/`, con su `server.properties` y un `start.bat` con el comando de arranque. Los dos se pueden editar a mano.

---

## 4. Arrancar, parar y borrar

Los tres preguntan la versión y después el servidor, y admiten `--version`, `--name` y `--unattended` (que exige los otros dos).

### Arrancar

El servidor se abre en una ventana nueva. No arranca si ya hay otro encendido.

### Parar

Ofrece solo los servidores encendidos. Envía `stop`, así que el mundo se guarda, y espera hasta 90 segundos a que termine. A un servidor abierto por la aplicación se lo pide a ella; a los demás, lo escribe en su ventana.

### Borrar

| Situación | Modo interactivo | Con `--unattended` |
|---|---|---|
| Servidor apagado | Pide confirmación (por defecto, No) | Borra |
| Servidor encendido | Pregunta si pararlo y después pide confirmación (por defecto, No en ambas) | Solo si se añade `--stop` |

El borrado elimina la carpeta con el mundo y no se puede deshacer.

### Códigos de salida

| Código | Significado |
|---|---|
| 0 | Todo correcto, se canceló o no había nada que parar |
| 1 | Error en los parámetros o durante la ejecución, no hay servidores, o hay otro encendido al arrancar |

---

## 5. Lo que la CLI no hace

Estas funciones solo están en la [aplicación](app.md):

- Ver la consola dentro del programa o enviar comandos.
- Listar los servidores y su estado, o editar su configuración.
- Gestionar jugadores.
- Copiar la dirección del servidor.

La CLI usa siempre la carpeta `servers/` del proyecto. Si en la aplicación se elige otra carpeta de servidores, la CLI no ve los que estén allí.
