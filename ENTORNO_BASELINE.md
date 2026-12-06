# Base local R5 de Plug & Play League Sandbox

Proyecto de Guayamose basado en League Sandbox. Este checkpoint conserva las modificaciones propias sin eliminar el historial ni los avisos originales. Aún no se ha creado ni publicado el fork de GitHub.

## Alcance fijado

LoL4.20: mapa11 CLASSIC, diez actores y quince campeones: Garen, Malphite, Darius, Amumu, Warwick, XinZhao, Annie, Brand, Veigar, Ezreal, Ashe, Tristana, Leona, Janna y Blitzcrank. Catálogo aceptado revisión2:74objetos. Maná, enfriamientos y súbditos activos, trampas desactivadas, paso50ms. Los kits y las reglas corresponden a sus versiones históricas; las incertidumbres están documentadas en las fichas del repositorio.

El entrenamiento utiliza el worker sin cliente gráfico. Los algoritmos, arquitecturas y recompensas se definirán en los experimentos; este checkpoint no incluye un modelo entrenado.

## Evidencia existente

La aceptación R5 documenta pruebas de los quince campeones, observaciones individuales filtradas por visión, acciones mediante los handlers del motor, una victoria legal por nexo y comprobaciones de repetición de semillas y aislamiento. La cápsula v2,9435archivos, fue restaurada y su runtime arrancó con catálogo estricto. Eso no es una prueba de compilación desde fuentes limpias ni de estabilidad indefinida.

Las pruebas completas se conservan localmente en el workspace de Codex, en work/league-sandbox/critical/final-r5, critical/integrated/r5-accepted-aggregate y outputs/entorno-420-capsula-v2. El resumen portable de identidad está en docs/baseline/runtime-r5.json. Los resultados pequeños incluidos junto a sus suites conservan su condición histórica; no sustituyen por sí solos a la aceptación integrada final.

## Estado del cierre

1. Este paso guarda las fuentes, pruebas, documentación y correcciones del submódulo Default en commits locales y una etiqueta.
2. Pendiente: reconstruir desde fuentes en una copia limpia, identificando dependencias y comprobando el comportamiento y las identidades resultantes.
3. Pendiente: entrada canónica de experimento que seleccione el runtime/perfil/catálogo aceptados y un envoltorio Python cómodo para reset/step/close. WorkerClient ya implementa el transporte; sus valores por defecto son de diagnóstico.
4. Pendiente: prueba breve de esa entrega y medición de pasos/s y memoria. No requiere ampliar campeones, objetos ni añadir algoritmos.

Las fuentes del lanzador nativo se archivan en tools/ManualPlay420/NativeLauncherSource; las rutas absolutas se conservan fielmente y todavía requieren trabajo de portabilidad. El cliente Riot,SDK,paquetes,binarios,cachés y partidas locales permanecen fuera del código versionado. La VM antigua y sus diagnósticos se conservan localmente como históricos.

## Extracción y submódulos

Content tiene una identidad por bytes. Consultar docs/validated-checkout-420.md antes de extraerlo: los saltos de línea forman parte de esa identidad. No ejecutar limpieza o reinicialización sobre el directorio de trabajo validado.

Default conserva las correcciones4252→4 y4311→1. Antes de publicar el fork principal, su nuevo commit debe estar disponible en un fork del submódulo y actualizarse la URL correspondiente; de otro modo un clon público no podría obtenerlo. LeaguePackets permanece en su commit original.

## Publicación prevista

Nombre visible: Plug & Play League Sandbox — by Guayamose. Repositorio sugerido: plug-and-play-league-sandbox, como fork público de LeagueSandbox/GameServer. Se mantendrán la procedencia y las licencias por componente. Antes del push se revisarán referencias de terceros y rutas locales del material a publicar. No se distribuye aquí el cliente gráfico de Riot.