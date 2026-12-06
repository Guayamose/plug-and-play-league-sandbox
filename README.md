# Plug & Play League Sandbox

**by Guayamose**

Entorno de investigación de League of Legends 4.20 para experimentar con agentes de aprendizaje automático. Deriva de [LeagueSandbox/GameServer](https://github.com/LeagueSandbox/GameServer) y conserva su historial, créditos y licencias.

El alcance es de 15 campeones, diez actores y un catálogo aceptado de 74 objetos. La API Python ejecuta el motor real sin cliente gráfico y ofrece `reset`, `step`, `observe` y `close`, con observaciones individuales filtradas por la visión de cada actor. Cada reinicio crea un proceso independiente. No incluye modelo, algoritmo de aprendizaje ni función de recompensa.

La entrega `v0.1.0` incorpora una compilación desde fuentes con SDK fijado, un manifiesto de identidades y una validación breve del runtime. Un clon público recursivo se ha compilado y ha pasado seis episodios breves y dos prefijos de repetición. Los [resultados nuevos](docs/training-release-420.md#registro-de-resultados) y la [evidencia histórica R5](ENTORNO_BASELINE.md) se identifican por separado. No se afirma compatibilidad con todo el contenido de LoL ni estabilidad de partidas largas a partir de las pruebas breves.

## Inicio rápido en Windows

Instala Git, **.NET SDK 6.0.428**, **Python 3.9 o posterior** y **PowerShell 7**. Abre `pwsh` y ejecuta:

```powershell
git -c core.longpaths=true -c core.autocrlf=true clone --recurse-submodules https://github.com/Guayamose/plug-and-play-league-sandbox.git
Set-Location plug-and-play-league-sandbox
dotnet --version
python --version
./tools/Release/Build-TrainingRuntime.ps1 -DotnetPath (Get-Command dotnet).Source
python tools/TrainingEnvironment/run.py --runtime-dir artifacts/training-runtime --seed 420 --steps 10 --ticks 20
```

`dotnet --version` debe mostrar `6.0.428`; `global.json` fija esa selección. El clon recursivo obtiene también los datos de [Guayamose/plug-and-play-league-sandbox-data](https://github.com/Guayamose/plug-and-play-league-sandbox-data) y LeaguePackets. Las opciones de Git conservan los bytes de Content y admiten sus rutas largas sin cambiar la configuración global. La compilación restaura paquetes NuGet y exige un directorio de salida nuevo; necesita acceso a los paquetes o una caché que ya los contenga.

Desde la raíz del repositorio, guarda este ejemplo como `example.py` y ejecuta `python example.py`:

```python
from tools.TrainingEnvironment import LocalEnvironment

env = LocalEnvironment(runtime_dir="artifacts/training-runtime")
try:
    response = env.reset(seed=420)
    response = env.step([
        {"clientId": 0, "type": "move", "position": {"x": 3500, "y": 3500}},
        {"clientId": 5, "type": "noop"},
    ], ticks=20)
    print(response["status"])
finally:
    env.close()
```

La simulación avanza solamente con `step`: cada tick representa 50 ms y cada llamada admite entre 1 y 200 ticks. El límite predeterminado es de 60 minutos simulados. `terminated`, `truncated` e `invalid` son señales separadas; compruébalas antes de continuar un episodio. No se calcula una recompensa implícita.

Para validar brevemente el runtime compilado:

```powershell
python tools/TrainingValidation/run_validation.py --dotnet (Get-Command dotnet).Source --pwsh (Get-Command pwsh).Source --runtime-dir artifacts/training-runtime --run-root artifacts/training-validation/runs --output artifacts/training-validation/summary.json
```

La prueba ejecuta seis episodios de 30 segundos simulados, compara un prefijo con la misma semilla y registra rendimiento, memoria observada y cierre de procesos. Un código de salida 0 indica que pasaron sus comprobaciones. No ejecuta una partida hasta el nexo. Consulta [la guía de entrega](docs/training-release-420.md) para instalación, comparación de dos builds y lectura de los resultados.

## Documentación del fork

- [Alcance, versiones y estado de la base](ENTORNO_BASELINE.md)
- [API del entorno](docs/ENVIRONMENT_API.md)
- [Cliente manual nativo](docs/manual-native-420.md)
- [Extracción con los bytes de Content validados](docs/validated-checkout-420.md)
- [Compilación del runtime](tools/Release/README.md)
- [API Python headless](tools/TrainingEnvironment/README.md)
- [Validación breve y mediciones](tools/TrainingValidation/README.md)

El código conserva la [licencia AGPL v3](LICENSE) del proyecto original y los avisos y licencias de sus componentes. La opción de cliente manual nativo sigue documentada como herramienta adicional de inspección; el cliente gráfico de Riot no se distribuye en este repositorio.

## Documentación original de League Sandbox
# League Sandbox Game Server

**This repository is now closed to further contributions**

Message from [@MythicManiac](https://github.com/MythicManiac)

[(You can find the old readme here)](README-old.md)

## What happened?

On August 9th 2022, **Riot Games issued a cease & desist** to me personally,
demanding that this GitHub repository and the associated Discord server to be
taken down on the basis of them supposedly infringing Riot's copyright. I have
no reason to believe the repository is violating Riot's copyright rights, and
I’m not operating and haven’t operated a private League of Legends server. While
I'm glad to help protect Riot's copyright rights, it’s not clear to me what
rights they think have been violated and what they think my role might have been
in that regard. I’m also a huge advocate of Open Source and GitHub
collaboration. I informed them regarding all of this.

**Like any content creator, Riot has every right to enforce its copyrights.**
Even though their demand letter was vague, I think it was sent out in good
faith. It would be a different matter if Riot was sending out false claims and
abusing the legal system for their gain, but I don't believe that to be the case
here. In any event, it looks like they had a simple misconception about the
extent of my involvement with this project.

## What's next?

Legal allegations aside, this incident has had me re-think my involvement with
the project. Given that I haven't been an active participant since 2018,
it doesn't feel right for me to retain administrator permissions in the main
fork of the project.

Likewise it's in the spirit of open source for maintainers to change over time,
and I believe that's long overdue in this case. In fact you could say the
maintainer already changed in 2018, I just didn't transfer them my admin
credentials.

Based on these reasons, and in light of Riot's wishes, **I've decided the best
course of action is to archive this project**, closing it to further
contributions.

I believe archival to be a good solution as that ensures any prior contributors
can still use their contributions e.g. as a part of their portfolio (something
I know older contributors have done & continue to do) while still signaling the
end of my role in its entirety.

Finally, I suggest anyone who dislikes the way copyright laws work currently to
get more politically active in favor of creative freedom, and to support
organizations such as [the EFF](https://www.eff.org/).
