# NativeProgress

Ventana WinForms para mostrar el arranque de una sesión nativa de LoL 4.20. No inicia ni termina procesos y no usa red, registro ni dependencias de terceros. La compilación requiere el SDK .NET 6 y la ejecución requiere el runtime Windows Desktop .NET 6 x64.

## Compilación aislada

Desde esta carpeta, en PowerShell:

```powershell
$env:DOTNET_CLI_HOME = 'C:\Users\Rafa Pradillo\Documents\Codex\2026-11-19\una\work\league-sandbox\dotnet-home'
$env:NUGET_PACKAGES = 'C:\Users\Rafa Pradillo\Documents\Codex\2026-11-19\una\work\league-sandbox\nuget'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
& 'C:\Users\Rafa Pradillo\Documents\Codex\2026-11-19\una\work\league-sandbox\dotnet-sdk\dotnet.exe' build .\NativeProgress.csproj --configuration Release --configfile .\NuGet.Config --nologo
```

Toda la salida queda bajo `artifacts`. El binario es `artifacts\bin\net6.0-windows\NativeProgress.dll`; el apphost `NativeProgress.exe` usa subsistema Windows y no crea consola. El runtime portátil se puede indicar mediante `DOTNET_ROOT`, sin instalarlo globalmente. Deben conservarse juntos los archivos de salida `.exe`, `.dll`, `.deps.json` y `.runtimeconfig.json`.

## Contrato del lanzador

Argumentos exclusivos: `--progress-file <ruta absoluta>` o `--notice <texto de hasta 500 caracteres>`. `--notice` muestra un aviso y termina al aceptarlo. El archivo debe tener esta estructura: `C:\...\ManualPlay-4.20\NativeSessions\<GUID formato D>\progress.json`. Se rechazan rutas de red o dispositivos, unidades no fijas, componentes alternativos y puntos de reanálisis. Los directorios deben existir antes de abrir la GUI; el archivo puede aparecer después.

El JSON UTF-8, con o sin BOM, contiene `stage` y un `message` opcional de hasta 500 caracteres. Se lee un máximo de 8192 bytes cada 250 ms. Se reintentan las lecturas parciales o temporalmente ocupadas; los datos que incumplen el contrato producen un error visible. El lanzador debería reemplazar el archivo de forma atómica.

- `copying`, `server` y `client`: muestran el mensaje y una barra indeterminada.
- `ready` y `closed`: cierran la ventana y devuelven 0.
- `error`: detiene el sondeo, muestra el mensaje completo con desplazamiento y espera a Cerrar o a la X; devuelve 0.
- La X siempre cierra únicamente la GUI con código 0. El lanzador decide si debe cancelar el arranque según el estado de su sesión.

El archivo abierto se valida antes de leer: se rechaza un archivo de reanálisis y se comprueba que su destino sea exactamente la ruta esperada. No se muestran rutas ni detalles internos de excepciones en los errores.

Compilación verificada con SDK 6.0.428, sin advertencias ni errores. No se ha abierto la GUI ni ejecutado una sesión de juego durante la verificación.
