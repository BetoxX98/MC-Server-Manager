# MC Server Manager

Aplicación de escritorio para preparar y manejar, en pocos segundos, un servidor de Minecraft en tu propio PC.

1. [Funcionalidades](#1-funcionalidades)
2. [Pantalla principal](#2-pantalla-principal)
3. [Crear un servidor](#3-crear-un-servidor)
4. [Gestionar un servidor](#4-gestionar-un-servidor)
5. [Panel inferior](#5-panel-inferior)

---

## 1. Funcionalidades

### Crear servidores

- Servidores **Vanilla** o **Fabric**, en cualquier versión del catálogo.
- Configuración al crearlos: memoria RAM, puerto, máximo de jugadores, modo online, modo de juego y dificultad.
- **Modpacks** de Modrinth (`.mrpack`) en los servidores Fabric.
- Descarga automática de todo lo necesario, incluido Java. No hay que instalar nada antes.

### Manejar servidores

- Arrancarlos y pararlos. Al pararlos se guarda el mundo.
- Copiar la dirección pública para que se conecten otras personas.
- Abrir su carpeta y, en Fabric, la de sus mods.
- Borrarlos.

### Controlar lo que ocurre dentro

- Ver la consola en directo y enviar comandos.
- Cambiar las propiedades del servidor y consultar qué hace cada una.
- Ver los jugadores y expulsarlos, banearlos o hacerlos operadores.

### Adaptar la aplicación

- Idioma español o inglés.
- Tema claro, oscuro o el de Windows.
- Carpeta donde se guardan los servidores.
- Arranque con Windows.
- Icono en la bandeja para tenerla en segundo plano.

### Reglas que se cumplen siempre

- **Solo puede haber un servidor encendido a la vez**, se haya abierto desde la aplicación o desde los [scripts](cli.md).
- **Lo que no se puede hacer no se muestra:** los botones que no aplican desaparecen.
- **Los botones que solo tienen un icono** explican qué hacen al pasar el ratón.
- **Se vuelve atrás** con el botón de la cabecera, con **Esc** o con **Alt + ←**.
- **Solo se abre una vez:** al lanzarla de nuevo se muestra la que ya estaba.

---

## 2. Pantalla principal

**Mis servidores** es el punto de partida: la lista de todos los servidores creados y, abajo, los **ajustes** y **Crear servidor**.

```
Mis servidores
├── Un servidor por fila: nombre, versión, tipo y estado
│     └── arrancar / parar / reiniciar · abrir carpeta · borrar
└── Ajustes · Crear servidor
```

El estado de cada servidor es **Apagado**, **Iniciando**, **Encendido** o **Deteniendo**.

Mientras está iniciando o deteniéndose aparece una barra de carga y no se puede actuar sobre él: se ocultan arrancar, parar, reiniciar, copiar la dirección y borrar, también en el panel inferior. La consola sigue disponible.

- **Reiniciar** para el servidor y lo vuelve a arrancar. Solo aparece con él encendido, en la lista y en el detalle. Los jugadores tienen que volver a entrar, y un servidor abierto fuera pasa a estar abierto desde la aplicación.
- Al pulsar sobre un servidor se entra a [gestionarlo](#4-gestionar-un-servidor).
- Borrar solo está disponible con el servidor apagado. Pide confirmación y elimina también su mundo.

### Ajustes de la aplicación

| Ajuste | Qué hace | Por defecto |
|---|---|---|
| Carpeta de servidores | Dónde se crean y se buscan los servidores. No se puede cambiar con uno encendido o creándose | `servers/` |
| Modpacks | Abre la carpeta `modpacks/`. Cada `.mrpack` va en la subcarpeta de su versión de Minecraft | |
| Tema | Claro, oscuro o el de Windows | Windows |
| Idioma | Español, inglés o el de Windows (si no es español, inglés). Se aplica al momento. No se puede cambiar mientras se crea un servidor | Windows |
| Icono en la bandeja | Activa el [panel inferior](#5-panel-inferior) y, con él, el funcionamiento en segundo plano | Activado |
| Arrancar con Windows | Abre la aplicación al iniciar sesión | Desactivado |

---

## 3. Crear un servidor

Un asistente de cuatro pasos. Se avanza y retrocede entre ellos, y todo viene relleno salvo el nombre.

| Paso | Qué se decide | Por defecto |
|---|---|---|
| 1. Básico | Versión, nombre, tipo y modpack | Primera versión del catálogo, Vanilla, sin modpack |
| 2. Servidor | RAM, puerto, máximo de jugadores y modo online | 2 GB, 25565, 20, activado |
| 3. Mundo | Modo de juego y dificultad | Supervivencia, fácil |
| 4. Resumen | Repaso de lo elegido, arrancar al terminar y EULA | Arrancar, activado; el EULA, sin aceptar |

- El nombre debe ser válido como nombre de carpeta y no repetirse dentro de la misma versión.
- **Fabric** solo aparece en las versiones que lo admiten.
- **Modpack** solo aparece con Fabric. Su botón de carpeta abre el sitio donde dejar los `.mrpack`; al volver, la lista ya los incluye.
- No se comprueba que el modpack corresponda a la versión de su carpeta.
- Para añadir mods a mano, copia los `.jar` en la carpeta de mods del servidor. La mayoría necesitan también Fabric API.
- Sin aceptar el [EULA de Minecraft](https://aka.ms/MinecraftEULA) no se puede crear: al pulsar **Crear** sin aceptarlo, sale un aviso.
- Arrancar al terminar no se ofrece si ya hay otro servidor encendido.

Al pulsar **Crear** se muestra el avance de las descargas. Se puede salir de esta pantalla sin interrumpirlas y volver desde **Crear servidor**. Si se ha pedido arrancarlo, al terminar se entra directamente a gestionarlo.

---

## 4. Gestionar un servidor

La ventana pasa a un formato apaisado, que se puede agrandar o maximizar. Arriba están el estado y las acciones; debajo, tres pestañas.

```
Nombre del servidor
├── Estado · arrancar / parar · carpeta · dirección · mods
└── Consola | Configuración | Jugadores
```

- **Dirección** copia la IP pública y el puerto. Solo con el servidor encendido. Para entrar desde fuera de tu red hay que abrir ese puerto en el router.
- **Mods** solo está en los servidores Fabric.

### Consola

Lo que escribe el servidor, en directo y con colores según el tipo de mensaje. Con el servidor encendido, debajo se escriben los comandos, sin la barra inicial, y se envían con **Intro**. Lo escrito se conserva hasta que se arranca otro servidor o se cierra la aplicación. Se pueden seleccionar varias líneas arrastrando y copiarlas con **Ctrl + C**; el botón de arriba a la derecha copia toda la consola.

### Configuración

Las propiedades del servidor (`server.properties`) en tarjetas, agrupadas en General, Juego, Mundo, Rendimiento, Red, Acceso remoto, Paquete de recursos y Otros.

- Se puede filtrar por nombre y por categoría.
- Cada propiedad tiene un botón que la explica: un resumen en una frase y después el detalle (valores, límites y efectos).
- Cada categoría se pliega y despliega. Al filtrar se muestra todo lo que coincide.
- **Imagen del servidor** (desde la versión 1.7): la que se ve en la lista de multijugador. Los servidores se crean con el icono de la aplicación. Está en la categoría General, con un botón que abre la carpeta; para cambiarla se sustituye `server-icon.png` por otro PNG de 64×64. Se aplica al arrancar y no genera aviso de reinicio.
- Nada se guarda hasta pulsar **Guardar**. Al haber cambios, aparece fijo abajo y, arriba a la derecha, cuántos ajustes se han modificado. Al salir del servidor sin guardar se descartan.
- Los cambios se aplican en el siguiente arranque. Si se guardan con el servidor encendido, se avisa de que hay que **reiniciarlo**. Los cambios hechos fuera de la aplicación no generan aviso.
- Antes del primer arranque solo hay unas pocas propiedades; el servidor completa el resto.

### Jugadores

Los jugadores conectados y los baneados, cada uno con su cara, nombre y estado. Con el servidor encendido se puede:

- **Expulsar** a quien esté conectado.
- **Banear** o **quitar el baneo**.
- **Hacer operador** o **quitar operador**.

La cara se obtiene de Mojang a partir del nombre; si no hay skin oficial, se muestra un icono genérico.

---

## 5. Panel inferior

Es el icono de la aplicación en la bandeja del sistema, junto al reloj de Windows.

| Acción sobre el icono | Resultado |
|---|---|
| Un clic | Abre el panel rápido |
| Doble clic | Abre la ventana |
| Clic derecho | Menú con **Abrir** y **Salir** |

El **panel rápido** aparece encima del ratón y sirve para lo urgente sin abrir la ventana:

- Si hay un servidor encendido, muestra solo ese, para pararlo, copiar su dirección o gestionarlo.
- Si no lo hay, muestra la lista para arrancar uno: se ven hasta tres y, con más, se desplaza.
- Al pulsar sobre el nombre o el estado de un servidor se abre la ventana para [gestionarlo](#4-gestionar-un-servidor), como en la pantalla principal.
- Sin ninguno encendido, abajo están **Crear servidor** y abrir la ventana.

Se cierra al hacer clic fuera.

### Segundo plano y salida

| | Icono activado | Icono desactivado |
|---|---|---|
| Cerrar la ventana | La oculta; la aplicación sigue abierta | Sale de la aplicación |
| Cómo salir | **Salir**, en el menú del icono o en los ajustes | Cerrando la ventana o con **Salir**, en los ajustes |
| Arrancar con Windows | Se abre en la bandeja | Se abre la ventana |

Al salir:

- Con un servidor encendido se pregunta: **Parar y salir** o **Cancelar**.
- Mientras se crea un servidor no se puede salir.

---

## Servidores abiertos fuera de la aplicación

Los que se abren con los [scripts](cli.md) o con su `start.bat` aparecen como encendidos y se pueden parar. Su consola está en su propia ventana, así que desde la aplicación no se ven sus jugadores ni se les envían comandos.

## Registros

Los de cada ejecución se guardan en `logs/`.
