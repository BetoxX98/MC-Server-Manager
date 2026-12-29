# MC Server Manager

> **NOT AN OFFICIAL MINECRAFT PRODUCT. NOT APPROVED BY OR ASSOCIATED WITH MOJANG OR MICROSOFT.**
> Proyecto no oficial, sin aprobación ni relación con Mojang o Microsoft.

Crea y maneja servidores de Minecraft (Vanilla o Fabric) en tu propio PC, desde una aplicación de escritorio o desde la consola.

## Dos formas de usarlo

| | Aplicación de escritorio | Línea de comandos (CLI) |
|---|---|---|
| Para qué | Crear y gestionar: consola, configuración y jugadores | Crear, arrancar, parar y borrar; se puede automatizar |
| Dónde está | `app/` | `cli/` |
| Cómo funciona | [Funcionalidades](docs/app.md) | [Funcionalidades y comandos](docs/cli.md) |
| Cómo está hecha | [Arquitectura](docs/app-architecture.md) | [Arquitectura](docs/cli-architecture.md) |

Las dos usan la misma lógica (`shared/`) y los mismos servidores.

## Requisitos

- Windows x64.
- SDK de .NET 10.0.300 o superior.
- Conexión a internet para las descargas.

No hace falta tener Java instalado: se descarga el que necesita cada versión.

## Empezar

Aplicación:

```powershell
dotnet build app/McServerManager.App.csproj -p:Platform=x64
.\app\bin\x64\Debug\net10.0-windows10.0.26100.0\win-x64\McServerManager.exe
```

CLI:

```powershell
dotnet run cli/create-server.cs
```

## Instalador

Para instalar la aplicación en otro PC sin el código ni .NET. Requiere [Inno Setup 6](https://jrsoftware.org/isinfo.php) en el equipo que lo genera (`winget install JRSoftware.InnoSetup`).

```powershell
dotnet run cli/build-installer.cs
```

Crea `artifacts/MCServerManager-Setup-<versión>.exe`. La versión se cambia en `app/McServerManager.App.csproj`.

## A tener en cuenta

- En el primer arranque, un servidor Fabric descarga por su cuenta el servidor vanilla y sus librerías.
- Los servidores vanilla de la 1.7 a la 1.18 son vulnerables a Log4Shell (CVE-2021-44228). No los abras a internet sin aplicar la mitigación; ni la aplicación ni la CLI lo hacen.

## Licencia

[PolyForm Noncommercial 1.0.0](LICENSE.md): **prohibido el uso comercial** sin permiso del autor. Para cualquier otro fin se puede usar, modificar y compartir, conservando el aviso de autor.
