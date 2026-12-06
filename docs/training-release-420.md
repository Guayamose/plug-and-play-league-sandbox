# Instalación y entrega headless 4.20

Plug & Play League Sandbox — by Guayamose ofrece un runtime local de investigación para 15 campeones, diez actores y el catálogo aceptado de 74 objetos. Esta guía utiliza el motor real a través de una API Python síncrona. No requiere cliente gráfico, Gym ni bibliotecas de aprendizaje y no define modelo, política o recompensa.

## Instalar y obtener las fuentes en Windows

Instala estas herramientas y vuelve a abrir la terminal para que sus ejecutables estén en `PATH`:

- Git para Windows.
- .NET **SDK 6.0.428**, incluido su runtime. El repositorio fija esa versión con `global.json` y no permite sustituirla por un SDK posterior.
- Python **3.9 o posterior**, disponible como `python`.
- PowerShell **7**, disponible como `pwsh`. Ejecuta los comandos de esta guía dentro de esa terminal.

Clona en un directorio nuevo. Las opciones siguientes se aplican al comando y no cambian la configuración global de Git:

```powershell
git -c core.longpaths=true -c core.autocrlf=true clone --recurse-submodules https://github.com/Guayamose/plug-and-play-league-sandbox.git
Set-Location plug-and-play-league-sandbox
git submodule status
dotnet --version
python --version
pwsh --version
```

El checkout recursivo debe incluir `Content/LeagueSandbox-Default`, servido por el repositorio de datos de Guayamose, y `LeaguePackets`. Ambos repositorios están publicados; la etiqueta `v0.1.0` identifica esta entrega. Si se omitieron los submódulos al clonar, inicialízalos con:

```powershell
git -c core.longpaths=true -c core.autocrlf=true submodule update --init --recursive
```

El uso de `core.autocrlf=true` es necesario para reproducir los bytes históricos de Default, que no tiene atributos propios. No conviertas los finales de línea de Content. La identidad esperada es `content-path-sha256-v1`, 6.304 archivos, fingerprint SHA-256 `ede06674083d8b4d2f62fae9977175a98b71a3050960ed02e1153d281a3ec101`. Consulta la [política de extracción](validated-checkout-420.md).

`dotnet --version`, ejecutado en la raíz, debe devolver `6.0.428`. Si utilizas un SDK portable, pasa su ruta a `-DotnetPath` al compilar y a `dotnet=` en la API o `--dotnet` en los ejemplos. `pwsh` admite igualmente una ruta explícita mediante `pwsh=` o `--pwsh`. No hace falta copiar las rutas locales de la evidencia R5.

## Compilar un runtime ligado a las fuentes

Desde la raíz, en PowerShell 7:

```powershell
./tools/Release/Build-TrainingRuntime.ps1 -DotnetPath (Get-Command dotnet).Source
```

El resultado se escribe en `artifacts/training-runtime`. El destino debe ser nuevo: para conservar un resultado previo, selecciona otro con `-OutputDirectory artifacts/training-runtime-b`. El builder ejecuta `dotnet restore` y recompila el worker y sus referencias en Release. Necesita acceso a los paquetes NuGet o una caché que ya los contenga; `-PackageCache` permite seleccionar una caché existente. No se presupone una descarga sin caché ni funcionamiento sin conexión.

La compilación usa modo determinista, un mapa estable de rutas y la fecha fija `2026-12-06T00:00:00Z`. Comprueba Content, conserva `supported-catalog-420.source-r5.json` y crea un catálogo vinculado al hash del motor nuevo. `runtime-manifest.json` registra SDK, opciones, revisión Git, estado de cambios locales e identidades de los artefactos. Su estado inicial es `built_content_bound_pending_validation`: la evidencia R5 conservada sigue siendo histórica.

Para comprobar la reproducibilidad de los binarios, ejecuta dos builds sobre las mismas fuentes sin cambiarlas y compara los campos `engineSha256` y `workerSha256`:

```powershell
./tools/Release/Build-TrainingRuntime.ps1 -DotnetPath (Get-Command dotnet).Source -OutputDirectory artifacts/repro-a
./tools/Release/Build-TrainingRuntime.ps1 -DotnetPath (Get-Command dotnet).Source -OutputDirectory artifacts/repro-b
$buildA = Get-Content artifacts/repro-a/runtime-manifest.json -Raw | ConvertFrom-Json
$buildB = Get-Content artifacts/repro-b/runtime-manifest.json -Raw | ConvertFrom-Json
[pscustomobject]@{
    EngineMatches = $buildA.engineSha256 -eq $buildB.engineSha256
    WorkerMatches = $buildA.workerSha256 -eq $buildB.workerSha256
}
```

Ambos valores deben ser `True`. Esto compara los dos binarios, sin afirmar identidad de todos los archivos de salida o de toda la información del manifiesto. Más detalles en [tools/Release/README.md](../tools/Release/README.md).

## Usar reset, step y close desde Python

Guarda este código como `example.py` en la raíz y ejecuta `python example.py`:

```python
from tools.TrainingEnvironment import LocalEnvironment

env = LocalEnvironment(
    runtime_dir="artifacts/training-runtime",
    run_root="artifacts/training-runs",
)
try:
    response = env.reset(seed=420)
    print("Actores:", len(response["observations"]))
    for _ in range(10):
        if any(response[flag] for flag in ("terminated", "truncated", "invalid")):
            break
        response = env.step([
            {"clientId": 0, "type": "move", "position": {"x": 3500, "y": 3500}},
            {"clientId": 5, "type": "noop"},
        ], ticks=20)
        if response["type"] == "error":
            raise RuntimeError(f"{response['code']}: {response['message']}")
    print(response["status"])
finally:
    env.close()
```

La construcción de `LocalEnvironment` comprueba los artefactos sin iniciar un worker. `reset` genera el perfil, inicia un proceso nuevo y realiza las operaciones reales de inicialización y arranque. Otro `reset` cierra y recoge el proceso anterior; `close` es idempotente y actúa sobre el proceso que posee esa instancia. También se puede utilizar `with LocalEnvironment(...) as env:` para cerrar automáticamente.

El perfil predeterminado enfrenta Garen/Amumu/Annie/Ashe/Leona contra Malphite/Warwick/Brand/Ezreal/Janna. Se pueden pasar dos listas de cinco nombres mediante `blue_roster` y `purple_roster` en `reset`. Los 15 nombres aceptados y las restricciones de acciones se detallan en [la documentación de la API](../tools/TrainingEnvironment/README.md).

`step` acepta entre 1 y 200 ticks; cada tick equivale a 50 ms simulados. `observe` devuelve la observación actual sin avanzar. El límite predeterminado del episodio es de 3.600.000 ms, configurable entre 50 y 7.200.000 ms en múltiplos de 50. La velocidad de pared no controla el tiempo simulado. Maná, enfriamientos y súbditos están activos y las trampas desactivadas.

Las respuestas conservan diez vistas individuales filtradas por visión. No fusionan el conocimiento de los actores. `terminated` significa victoria o final del motor; `truncated`, límite de tiempo simulado; `invalid`, fallo que invalida el episodio. Una solicitud rechazada puede devolver `type="error"` sin invalidar el episodio. Los fallos de proceso, protocolo o timeout generan excepciones y recogen el proceso hijo.

El arranque exige verificar el manifiesto, hashes, catálogo estricto e identidad de Content. Las etiquetas históricas `mode="diagnostic"` y `contentValidated=false` del handshake se conservan; no sustituyen a la comprobación `ready["itemCatalog"]["runtimeIdentityVerified"]`, que debe ser verdadera. No uses un directorio antiguo de binarios sin manifiesto como alternativa.

## Prueba breve y lectura de los resultados

Primero puede comprobarse el transporte sin interfaz gráfica:

```powershell
python tools/TrainingEnvironment/run.py --runtime-dir artifacts/training-runtime --seed 420 --steps 10 --ticks 20
```

Para ejecutar la validación del motor a través de la API:

```powershell
python tools/TrainingValidation/run_validation.py --dotnet (Get-Command dotnet).Source --pwsh (Get-Command pwsh).Source --runtime-dir artifacts/training-runtime --run-root artifacts/training-validation/runs --output artifacts/training-validation/summary.json
```

La carga predeterminada son seis episodios de 30 segundos simulados: tres composiciones con un worker y las mismas tres con dos procesos Python independientes, cada uno dueño de su worker. Las composiciones A/B, C/A y B/C cubren los 15 campeones en ambos equipos. Otro par de reinicios compara un prefijo de 20 ticks con la misma semilla. No se llega al nexo.

El resumen JSON guarda las versiones e identidades, acciones, ticks, estados, errores, PIDs y códigos de cierre. El código de salida 0 indica que pasaron las comprobaciones; 1 indica una comprobación fallida o un error de entorno. Conserva el resumen y los directorios de ejecución junto con el manifiesto del runtime que lo produjo.

La tasa por episodio excluye `reset` y `close`; la tasa del grupo incluye arranque, reinicio, pasos y cierre. La memoria es una muestra de la suma del working set de los procesos de motor activos en Windows y puede ser nula si no se pudo consultar. No representa memoria de GPU, del modelo o de todo el entrenamiento. No hay un umbral de rendimiento inventado; estos episodios breves tampoco establecen estabilidad en partidas largas. Véase [TrainingValidation](../tools/TrainingValidation/README.md).

Las comprobaciones de contrato se ejecutan por separado y no prueban la corrección del motor o de Content:

```powershell
python -m unittest discover -s tools/TrainingEnvironment/tests -v
python -m unittest discover -s tools/TrainingValidation/tests -v
```

## Registro de resultados

El resumen portable de la validación nueva se publica en [tools/TrainingValidation/release-validation-420.json](../tools/TrainingValidation/release-validation-420.json). En la ejecución de entrega pasaron los seis episodios de 30 segundos simulados y la comparación de los dos prefijos. También pasaron 223 pruebas del núcleo, 23 de contrato de la API y seis unitarias del harness. El [registro de compilación](baseline/source-build-420.json) confirma dos builds independientes con hashes idénticos de motor, worker y catálogo e identifica la revisión con sus cambios locales. Estos conjuntos tienen alcances distintos y se mantienen separados de la evidencia histórica R5.

La tasa observada del grupo, incluyendo el ciclo de vida de los procesos, fue de 3,90 veces el tiempo real con un worker y 6,55 veces en agregado con dos workers, una relación de 1,68. El máximo de las muestras del working set agregado de los motores fue de 196,6 MiB con uno y 387,1 MiB con dos. Ese muestreo comienza después del reset y puede omitir picos del arranque; el JSON conserva también los picos del sistema operativo por proceso. Son medidas de esa ejecución breve en su máquina, sin modelo ni entrenamiento; no se extrapolan a otras máquinas o a partidas largas.

Persistieron avisos de hooks no encontrados: 156 por episodio medido y 146 por prefijo, 1.228 en total incluyendo las líneas suprimidas por el límite del log. La ejecución breve pasó sus comprobaciones, con cero errores y excepciones del motor, pero esos avisos siguen siendo una limitación que debe conservarse en la lectura del resultado. La corrección posterior de los límites de ticks de la CLI pasó seis pruebas unitarias; esa primera medición usa los 50 ticks predeterminados.

La [verificación del clon público](baseline/public-clone-420.json) registra una segunda ejecución completa del harness después de la corrección. Se descargó la revisión `85f19f9c1d99e15172a0a2a5e2b8916d8eeaf155` y sus submódulos desde GitHub, sin cambios locales, y se compiló desde fuentes. Los hashes de motor y worker coinciden con los dos builds anteriores. Pasaron otros seis episodios y dos prefijos, con el mismo hash de observaciones del prefijo y ocho procesos cerrados con código 0. El commit posterior añade únicamente documentación y este registro. Las diferencias de rendimiento entre ambas ejecuciones reflejan también arranque y cachés; no son una mejora del motor.

La [base histórica R5](baseline/runtime-r5.json) conserva la evidencia anterior y sus identidades. Su aceptación no equivale a la de un runtime recién compilado. El [estado de la base](../ENTORNO_BASELINE.md) mantiene separados ambos conjuntos de evidencia.
