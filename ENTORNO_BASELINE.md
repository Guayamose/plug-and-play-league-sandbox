# Base y entrega de Plug & Play League Sandbox

Proyecto de Guayamose basado en League Sandbox. Se conservan el historial, los créditos y las licencias originales. Los forks [Guayamose/plug-and-play-league-sandbox](https://github.com/Guayamose/plug-and-play-league-sandbox) y [Guayamose/plug-and-play-league-sandbox-data](https://github.com/Guayamose/plug-and-play-league-sandbox-data) son públicos. La entrega `v0.1.0` se ha verificado mediante clon recursivo, compilación desde fuentes y ejecución breve real.

## Alcance fijado

LoL 4.20: mapa 11 CLASSIC, diez actores y quince campeones: Garen, Malphite, Darius, Amumu, Warwick, XinZhao, Annie, Brand, Veigar, Ezreal, Ashe, Tristana, Leona, Janna y Blitzcrank. El catálogo aceptado es la revisión 2 de 74 objetos. Maná, enfriamientos y súbditos están activos; las trampas están desactivadas y el paso fijo es de 50 ms. Los kits y las reglas corresponden a sus versiones históricas; las incertidumbres están documentadas en las fichas del repositorio.

La API Python utiliza el worker sin cliente gráfico. No incluye un modelo entrenado, arquitectura, algoritmo de aprendizaje ni recompensa. El usuario define esos elementos en sus experimentos. Cada `reset` cierra el worker anterior y crea otro; `step` avanza explícitamente la simulación. Las observaciones de los diez actores conservan su propio filtro de visión.

## Evidencia histórica R5

La aceptación R5 documenta pruebas de los quince campeones, observaciones individuales filtradas por visión, acciones mediante los handlers del motor, una victoria legal por nexo y comprobaciones de repetición de semillas y aislamiento. La cápsula v2, de 9.435 archivos, fue restaurada y su runtime arrancó con catálogo estricto. Esa evidencia corresponde a los binarios e identidades históricos; no certifica por sí sola el runtime que se vuelva a compilar.

Las pruebas completas se conservan localmente en el workspace de Codex, en `work/league-sandbox/critical/final-r5`, `critical/integrated/r5-accepted-aggregate` y `outputs/entorno-420-capsula-v2`. El resumen portable de identidad está en [docs/baseline/runtime-r5.json](docs/baseline/runtime-r5.json). Sus rutas locales describen la procedencia de las pruebas y no son requisitos de instalación. Los resultados pequeños incluidos junto a sus suites conservan su condición histórica; no sustituyen por sí solos a la aceptación integrada final.

## Trabajo de la entrega nueva

1. Se ha compilado desde fuentes mediante `tools/Release/Build-TrainingRuntime.ps1`, con SDK 6.0.428, compilación determinista, fecha fija y manifiesto de hashes. Dos builds independientes produjeron hashes idénticos de motor, worker y catálogo. El builder comprueba la identidad de Content antes de compilar y conserva una copia del catálogo R5 original. El [registro de compilación](docs/baseline/source-build-420.json) identifica las primeras pruebas; el [clon público limpio](docs/baseline/public-clone-420.json) reprodujo los hashes del motor y worker y los 6.304 archivos de Content. Su catálogo derivado incorpora la nueva revisión de fuentes.
2. Se ha incorporado `tools.TrainingEnvironment.LocalEnvironment`, una API Python de biblioteca estándar con `reset`, `step`, `observe` y `close`. Verifica manifiesto, catálogo, hashes y la identidad declarada por el worker real; conserva perfiles y logs de cada episodio.
3. Se ha incorporado `tools/TrainingValidation/run_validation.py`, que usa esa API para seis episodios breves, ejecución con uno y dos workers, comparación de un prefijo de semilla y mediciones observadas de tiempo y memoria. Las pruebas de contrato de la API son independientes de esta ejecución del motor.
4. Pasaron 223 pruebas del núcleo, 23 de contrato de la API, seis pruebas unitarias del harness y la validación real de seis episodios de 30 segundos, con dos prefijos adicionales de semilla. El clon público pasó de nuevo los seis episodios y los dos prefijos, y cerró sus ocho motores con código 0. El [registro de entrega](docs/training-release-420.md#registro-de-resultados) enlaza los resúmenes nuevos y sus mediciones. Los avisos de hooks ausentes permanecen documentados; la aceptación R5 no se atribuye al binario nuevo.
5. Se publicaron ambos forks, con `main` como rama predeterminada y el commit corregido de Default accesible desde su URL pública. La etiqueta `v0.1.0` identifica la entrega; el registro del clon público indica la revisión exacta compilada antes de añadir la documentación final.

La guía reproducible de instalación, compilación y uso está en [docs/training-release-420.md](docs/training-release-420.md). Una compilación correcta prueba su vinculación a fuentes y Content; su manifiesto empieza con `built_content_bound_pending_validation`. La validación posterior establece únicamente el comportamiento que haya comprobado.

## Extracción y submódulos

Content tiene una identidad por bytes de 6.304 archivos, con fingerprint SHA-256 `ede06674083d8b4d2f62fae9977175a98b71a3050960ed02e1153d281a3ec101`. Consulta [docs/validated-checkout-420.md](docs/validated-checkout-420.md): los saltos de línea forman parte de esa identidad. Usa `core.autocrlf=true` y `core.longpaths=true` al clonar recursivamente y al volver a materializar los submódulos. No ejecutes una conversión masiva de finales de línea sobre Content.

Default conserva las correcciones 4252 → 4 y 4311 → 1. Su commit está publicado en el repositorio de datos y la URL del submódulo apunta a ese fork. LeaguePackets permanece en su commit original. La comprobación de una extracción limpia se realiza en otra carpeta, sin sobrescribir el Content de referencia.

## Procedencia y límites

Nombre visible: Plug & Play League Sandbox — by Guayamose. El fork mantiene la procedencia de LeagueSandbox/GameServer y las licencias por componente, incluida la [AGPL v3](LICENSE) de la raíz.

Las fuentes del lanzador nativo se archivan en `tools/ManualPlay420/NativeLauncherSource`; las rutas absolutas se conservan fielmente y todavía requieren trabajo de portabilidad. El cliente Riot, SDK, paquetes, binarios, cachés y partidas locales permanecen fuera del código versionado. La VM antigua y sus diagnósticos se conservan localmente como históricos.

Las mediciones breves no establecen capacidad de entrenamiento, estabilidad indefinida, compatibilidad con todos los campeones y objetos ni fidelidad completa al juego original. El cliente gráfico de Riot no se distribuye aquí.
