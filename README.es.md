# ReMinder

[English](README.md)

Aplicación ligera de recordatorios para escritorio Windows, inspirada en la app Reloj de Windows. Creada con C#, .NET 10 y WPF.

## Características
- **Cada hora** en un minuto concreto (p. ej. al minuto :39)
- **Diaria** a una hora fija
- **Intervalo** en horas y minutos
- **Semanal** o cada *N* semanas, en el día y la hora elegidos
- **Aviso único:** suena en la fecha que elijas y después se elimina (o cuando lo confirmes)
- **Fecha y hora de inicio opcionales** (`StartAt`); fijan el ciclo semanal
- **Confirmación manual:** el temporizador espera a que confirmes
- **Notificaciones Toast** con *Confirmar y reiniciar*, *Posponer 10 min*, imagen, sonido `.wav` y URI de lanzamiento
- **Bandeja del sistema:** al cerrar la ventana los recordatorios siguen activos
- **Silencio:** calla los avisos por un rato o hasta que los reactives; los temporizadores siguen
- **Ajustes:** inglés o español (se aplica al instante) y tema claro, oscuro o del sistema
- **Inicio con Windows**, instancia única y política para avisos perdidos con el equipo apagado
- **Copias de seguridad:** exporta recordatorios y preferencias a un archivo `.json` e impórtalos combinando o reemplazando

## Capturas de pantalla
![Panel principal con las tarjetas de recordatorios](docs/images/dashboard.png)

![Editor de recordatorios](docs/images/editor.png)

![Notificación de Windows](docs/images/toast-notification.png)

![Historial reciente de recordatorios](docs/images/history.png)

![Configuración y copias de seguridad](docs/images/settings-backup.png)

## Requisitos
- Windows 10 (versión 1809 o posterior) o Windows 11
- SDK de .NET 10 para compilar. Consulta Descargas para los requisitos de ejecución.

## Compilar y ejecutar
```powershell
git clone <url-del-repositorio>
cd <carpeta-del-repositorio>
dotnet run --project src/ReMinder/ReMinder.csproj
```

## Descargas
Cada release incluye dos archivos `.zip` para Windows x64, cada uno con `ReMinder.exe`. Extráelo donde quieras y ejecútalo:
- `self-contained`: más grande, funciona sin instalar .NET.
- `framework-dependent`: más pequeño, requiere .NET 10 Desktop Runtime (x64).

## Publicar
Autocontenido (para el que depende del framework, usa `--self-contained false` y quita `EnableCompressionInSingleFile`):
```powershell
dotnet publish src/ReMinder/ReMinder.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish
```

## Datos
Los recordatorios y su estado se guardan en `%LocalAppData%\ReMinder\`.

## Contribuir
Consulta [CONTRIBUTING.md](CONTRIBUTING.md) y [CHANGELOG.md](CHANGELOG.md).

## Licencia
[MIT](LICENSE)