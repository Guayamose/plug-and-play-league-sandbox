# Entorno local acotado de League Sandbox 4.20

Entrega local acotada de quince campeones y **74 IDs aceptados**, catálogo revisión **2**, SHA-256 `a63f985f860cd50f6e4068ca5c4e2d57a745fe14e66906d8d86400aeee19e59d`. El runtime R5 y el Content final están fijados por hashes en el catálogo. La revisión1 de 67 IDs/D2c permanece como línea base en `tools/SharedContentTests/history/supported-catalog-420-v1-revision1-67.json`. La aceptación de objetos no decide por sí sola la preparación global para entrenamiento: ésta requiere el corpus integrado y el estado global del workspace. Un catálogo candidato no habilita el lanzador recomendado.

El punto de entrada es `tools/EnvironmentProfiles/Start-LocalEnvironment.ps1`. Crea un proceso de servidor por episodio, conserva las entradas exactas y utiliza exclusivamente el catálogo aceptado `tools/SharedContentTests/supported-catalog-420.json`. El lanzador exige que el hash del motor coincida con el de la aceptación del catálogo. La revisión2 también fija la identidad de todos los archivos runtime de `Content`, por rutas relativas y SHA-256; los cambios en scripts/datos requieren aceptación nueva, aunque el DLL no cambie. El perfil activa maná, enfriamientos y súbditos, desactiva trampas y usa mapa 11 CLASSIC. El API todavía identifica su modo como diagnóstico y no acredita una partida completa fiel a Riot.

## Arranque manual

PowerShell 7, Python 3 y el SDK/runtime.NET 6 son necesarios. Primero deben existir los binarios Release del worker; el lanzador no compila ni restaura paquetes.

```powershell
$repo = 'C:\Users\Rafa Pradillo\Desktop\lol_bots\GameServer'
$dotnet = 'C:\Users\Rafa Pradillo\Documents\Codex\2026-11-19\una\work\league-sandbox\dotnet-sdk\dotnet.exe'
& "$repo\tools\EnvironmentProfiles\Start-LocalEnvironment.ps1" `
  -DotnetPath $dotnet -Seed 420 -Port 55240 `
  -RunDirectory 'C:\Users\Rafa Pradillo\Documents\Codex\2026-11-19\una\work\league-sandbox\episodes\manual-001'
```

El directorio debe ser nuevo. El cliente muestra las diez observaciones por separado. El paso fijo es de 50 ms y el límite predeterminado de episodio es de 60 minutos simulados, configurable con `-EpisodeMaxMs` (múltiplos de 50 ms, hasta 120 minutos); al alcanzarlo, `status.truncated=true` no declara ganador. Se introducen solicitudes explícitas, por ejemplo:

```json
{"op":"step","clientIds":[0,1,2,3,4,5,6,7,8,9],"ticks":1,"actions":[{"clientId":0,"type":"noop"}]}
{"op":"close"}
```

Repetir el comando con otro directorio crea otro proceso; se conserva la semilla elegida. No existe reinicio dentro del proceso. Puertos distintos permiten episodios simultáneos. `launch.json` conserva semilla, puerto, argumentos, directorio y hashes del perfil, catálogo, worker y motor. `effective-gameinfo.json`, `item-catalog.json`, `worker.stderr.log` y `commands-responses.jsonl` permanecen en la carpeta del episodio.

`-PrivilegedTelemetry` añade `world.privileged.jsonl`, que contiene información oculta y está separado de las observaciones individuales. Este cliente sólo transmite acciones introducidas por el usuario.

## Elegir actores y páginas

Se pueden seleccionar libremente cinco actores por equipo entre Garen, Malphite, Darius, Amumu, Warwick, XinZhao, Annie, Brand, Veigar, Ezreal, Ashe, Tristana, Leona, Janna y Blitzcrank. El orden determina los `clientId` 0..4 azules y 5..9 morados; las etiquetas de rol del catálogo son ejemplos de equipamiento y no imponen una posición a los actores.

```powershell
& "$repo\tools\EnvironmentProfiles\New-LocalProfile.ps1" `
  -OutputPath 'C:\ruta\perfiles\eleccion.json' `
  -BlueRoster @('Darius','XinZhao','Veigar','Tristana','Blitzcrank') `
  -PurpleRoster @('Malphite','Warwick','Brand','Ezreal','Janna') `
  -PageByChampion @{Darius='physical'; Blitzcrank='utility'}

& "$repo\tools\EnvironmentProfiles\Start-LocalEnvironment.ps1" `
  -DotnetPath $dotnet -ConfigPath 'C:\ruta\perfiles\eleccion.json' `
  -Seed 420 -Port 55241 -RunDirectory 'C:\ruta\episodios\eleccion-001'
```

`loadouts-420.json` ofrece `physical` y `magic`(21/9/0), `tank`(0/21/9) y `utility`(0/9/21). Cada página tiene 30 runas de grado 3 en sus colores correctos y 30 puntos de maestrías. El generador comprueba rangos, prerrequisitos completos y los 4 puntos por escalón inferior utilizando el árbol oficial 4.20.1 conservado en `page-validation-reference-420.json`. `-LoadoutPath` permite otra distribución entre esos IDs revisados; una página ilegal se rechaza antes de escribir el perfil. El motor conserva límites históricos documentados en `docs/MASTERIES_4_20.md`; la validación del generador no convierte todos sus efectos en una réplica perfecta del servidor original.

Por defecto, los tres campeones de jungla llevan Smite + Flash; los tres apoyos Exhaust + Flash; los superiores Teleport + Flash; los centrales Ignite + Flash y los tiradores Heal + Flash. El JSON efectivo permite otros hechizos soportados. Los objetos que requieren Smite continúan rechazados para actores sin ese hechizo.

## Catálogo y equipamiento

El catálogo es una lista explícita de IDs, con versión, revisión, SHA del motor, referencias oficiales y resultados runtime fijados por sus hashes. `championBuilds` contiene inventarios de inicio, mitad y final para los 15 campeones, con seis espacios regulares como máximo y un trinket separado. La revisión2 ofrece seis objetos terminados por plan, alternativas tácticas y presupuestos oficiales, comprobados mediante compras reales. Son elecciones acotadas, no recomendaciones de metajuego óptimo.

El worker devuelve `unsupported_item` para compras fuera del catálogo antes de cambiar oro, inventario o tiempo. El contrato `map11-shop-4.20-v1` delega en el preflight de la tienda: grupos exclusivos tras consumir recetas, espacio y trinket, límite de pilas/grupos de consumibles, hechizo y nivel requeridos. El coste real, recetas y ubicación de compra siguen siendo reglas del motor. El handshake distingue pertenencia al catálogo y aplicación de restricciones. Los objetos generados internamente por una maestría no son nuevas compras permitidas por la lista.

La auditoría histórica de 219 objetos no es el catálogo soportado. Face of the Mountain 3401 y Frost Queen's Claim 3092 permanecen excluidos, al igual que las demás familias sin aceptación explícita. Los límites de geometría, clasificación de daño, visión, cargas y aproximación histórica constan en los documentos de cada familia.

Para regenerar el catálogo se usa `New-SupportedCatalog.ps1` con la referencia oficial fijada, el resultado real de `BaseItems` y los archivos de aceptación de las familias. `New-CatalogFamilyAcceptance.ps1` verifica resultados no vacíos, cada comprobación aprobada y sus hashes. La publicación exige el mismo motor y todos los IDs utilizados por los ejemplos. Un catálogo candidato no puede iniciar el perfil recomendado.

## Reproducibilidad

`docs/REPRODUCIBILITY.md` explica la cápsula de fuentes, submódulos modificados, configuración y binarios explícitos. Conservar también los resultados externos de aceptación y la suma del manifiesto. El cierre de una cápsula identifica bytes; no demuestra determinismo general, fidelidad completa ni una partida continua legal de 5 contra 5.


La tienda conserva oro fraccional: las devoluciones pueden diferir hasta 0,5 oro de la presentación entera de DataDragon. La regeneración se muestrea cada 500 ms; el total observado de una poción en su frontera de caducidad puede variar un tick (5 HP o 3,33 maná) según la fase de activación. Estas tolerancias no cambian las expectativas oficiales guardadas en el catálogo.




## Identidad y aceptación de la revisión2

`tools/SharedContentTests/New-ContentIdentity.ps1 -ContentPath ... -OutputPath ...` calcula dos veces el conjunto completo de rutas y hashes de Content y rechaza cambios durante la captura. Incluye scripts, JSON, navegación y las demás extensiones; excluye metadatos Git y directorios `bin`/`obj`. No usa fechas ni rutas absolutas en el digest. Los cambios de documentación fuera de Content no renuevan por sí solos las pruebas de juego.

`Invoke-ContentBoundProbe.ps1` envuelve un comando real (o un script de batería), requiere rutas nuevas de resultados, compara Content antes/después y conserva los hashes de los resultados producidos. Una aceptación de familia de revisión2 requiere esas atestaciones y la identidad final; cada uno de los siete objetos nuevos requiere además fuentes independientes fijadas por hash y comprobaciones aprobadas nombradas por ID. Un recuento agregado no cumple ese contrato.

El generador recibe `-BuildAcceptancePath` (compras reales de los quince campeones en ambos lados), `-ContentIdentityPath` y `-BaseContentAttestationPath` además del resultado base y las aceptaciones de familia. Comprueba el Content actual al principio y al final. El lanzador recomendado también compara los bytes actuales antes de iniciar el worker. La identidad no es una firma ni una prueba de fidelidad histórica: identifica qué contenido fue probado. Las fuentes deben permanecer estables durante una ejecución.

`tools/SharedContentTests/CatalogBuilds` verifica las compras reales de inicio/final/alternativa con los presupuestos oficiales del plan, ventas, espacios y grupos exclusivos. Prepara oro/nivel para la fixture y lo declara expresamente; no demuestra que esos recursos se ganaran en una partida legal. Las partidas continuas y las interacciones de objetos/kits necesitan su evidencia propia.

`Run-CatalogBuildAcceptance.ps1` ejecuta los tres perfiles congelados y conserva la aceptación de compras. El generador exige sus comprobaciones nombradas de inicio/final/alternativa, presupuesto, espacios, Smite y grupos exclusivos; fija su SHA y el del plan en `validation.buildEvidence`. La pertenencia de IDs al catálogo no sustituye esta prueba.

La aceptación actual enlaza el motor `3ae91aec584b9572aeae43bfc5fc8de091c05a6253afd9cb8dc8ac012b9711ab`, Content `ede06674083d8b4d2f62fae9977175a98b71a3050960ed02e1153d281a3ec101` y 522 comprobaciones de compras. El arranque real R5 utilizó el worker `75511a166967cf319c087b6fde28ed1ae9619d07a3e91c444151f88773ec7733`; `critical/final-r5/launcher-custom-limit-result.json` conserva los diez controles aprobados y el descriptor efectivo. El campo `validation.full5v5Ready=false` del catálogo significa que sus familias no certifican partidas completas; el cierre global enlaza por separado su evidencia integrada.


El cierre integrado R5 independiente está en `work/league-sandbox/critical/integrated/r5-accepted-aggregate/acceptance.json`, SHA-256 `3816a9f11176337448d1e6dc159ee351f8ffc19fde6b87521295fa93ce267573`: una victoria legal por nexo a 998.750 ms (16:38,75), 18/18 condiciones de esa partida y 14/14 criterios del corpus, con los quince campeones representados en ambos lados. Los otros dos episodios son detenciones diagnósticas limpias, no tres partidas completas. El corpus corrió en modo raw con un plan local; su vínculo posterior al catálogo verifica 199 compras y 2.812 inventarios, pero no activa retrospectivamente la lista del worker. La aplicación estricta del catálogo se probó aparte mediante el arranque real y la aceptación del worker. El estado global añade la prueba independiente de la cápsula final.
