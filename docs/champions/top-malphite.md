# Malphite: ficha de implementación 4.20

## Contraste histórico2-dic-2026: W/R

Índice reproducible: `tools/ChampionTests/top/MalphiteTests/sources/historical-evidence.json`, con respuesta oficial Data Dragon4.20.1 conservada, URLs, revisiones y SHA256. No se cambian geometría ni inmunidades: la evidencia disponible no permite elegir una sustitución histórica fiable.

- W: Data Dragon acredita salpicadura30/38/46/54/62%AD y activa20/25/30/35/40%durante6s. El Lua original antiguo de `MalphiteCleave` y su conversión Chronobreak coinciden en consulta325desde el objetivo, distancia estricta<200desde atacante, exclusión del principal y predicado `IsInFront`. Ambos descienden del servidor de temporada1; no son dos confirmaciones independientes del servidor4.20. El helper convertido implementa `dot(facing,offset)>0`, igual que el semiplano frontal actual, pero esa conversión no demuestra el umbral del motor original4.20. Las pruebas actuales de frente/espalda son controles de implementación, no aceptación geométrica histórica.
- R: `CastRadius=270` de `UFSlash.json` es un dato de cliente. El Lua antiguo y Chronobreak consultan300en llegada. No hay prueba de que el radio de indicador270 sea el radio del servidor4.20, ni de que el radio antiguo300 sobreviviera sin cambios. Se conserva270como hipótesis explícita. Los dos donantes antiguos también usan velocidad de movimiento+1000, sin demostrar la regla4.20.
- La lista de rechazos del marcador antiguo no equivale automáticamente al token `All` del motor actual: la conversión enumera snare/charm/slow/fear/sleep/stun/taunt/suppression y un rechazo por `maxStack==76`. En particular no acredita silencio ni todas las combinaciones de desplazamientos4.20. La altura300es representación actual. Las pruebas de inmunidad/altura siguen siendo pruebas del contrato implementado.

La respuesta oficial sí acredita dañoR200/300/400+1AP, rango1000y derribo1.5s mediante `effect[3]`. `effect[1]` conserva1.5/1.75/2como residuo; no sustituye al valor usado por el tooltip. Una batería verde no elimina los huecos de geometría, velocidad e inmunidades anteriores.

R2 aprobado2-dic-2026:23/23procesos,129/129checks y cero errores de scripts capturados. Evidencia `tools/ChampionTests/top/MalphiteTests/results/R2/summary.json`, con manifiestos de scripts de Malphite iguales antes/después y hashes del bundle. Motor `E63ED50F5F2C75997B5ADABB9A5D2EB6A428AD1FAD29C0816511D96F8602DE72`; build Release sin advertencias ni errores, sin recompilar dependencias. Captura por componente: otros agentes terminaban contenido ajeno; no es un congelado de todo Content ni aceptación de partida5v5continua.

## Evidencia previa

Estado: P/Q/W/E/R implementados; batería de servidor aprobada en23procesos/129comprobaciones, incluyendo repetición del kit completo y un capturador log4net por proceso que exige cero errores de scripts/arranque. No se acredita fidelidad histórica completa por presencia de scripts.

## Datos de referencia leídos

`Content/LeagueSandbox-Default/Stats/Malphite/Malphite.json`: Q SeismicShard, W Obduracy, E Landslide, R UFSlash, pasiva MalphiteShield y ataque auxiliar ObduracyAttack. Armadura base28.3, AD61.97, HP574.2, MS335. Los textos Jax incrustados en CharData son residuos y no sirven de especificación.

| Parte | Regla objetivo / datos locales |
| --- | --- |
| Granito | Escudo real10%HP máximo; recupera tras10s sin daño recibido; estado por instancia, daño absorbido reinicia espera. |
| Q |625 alcance;70/120/170/220/270 +0.6AP mágico; roba14/17/20/23/26% velocidad4s; misil1200; coste70/75/80/85/90; CD8. |
| W pasiva | Ataques salpican30/38/46/54/62%AD físico a enemigos en semiplano frontal a menos200 del atacante y325 del objetivo principal (geometría donante, pendiente contraste histórico); no duplica daño al principal; requiere rango aprendido. |
| W activa | Aumenta AD y armadura20/25/30/35/40% durante6s; coste25; CD14. |
| E | Radio400;60/100/140/180/220 +0.3armadura +0.2AP mágico; reduce AS30/35/40/45/50% durante3s; coste50/55/60/65/70; CD7. |
| R |1000 alcance; dash MS+1000; daño200/300/400 +1AP en llegada; derribo1.5s, radio270 según datos locales; coste100; CD130/115/100. |

`EffectXLevelYAmount` no se expone actualmente en SpellData de la API: las fórmulas deben adaptarse explícitamente desde los JSON. La lectura de esos datos es la fuente de constantes; la lógica de misil/buffs es adaptación del contrato real.

## Procedencia separada

Datos: submódulo LeagueSandbox-Default fijado por el repositorio; versión del servidor4.20.0.315. Contraste primario puntual: [Data Dragon4.20.1 Malphite](https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/champion/Malphite.json), consultado19-nov-2026. Confirma pasiva10%/10s, Q daño/0.6AP/robo4s, W porcentajes y6s, E0.3armadura+0.2AP y AS3s, R daño/CD/coste/alcance/derribo1.5s. No aporta geometría exacta de W/R ni inmunidad del dash.

Referencia de lógica: Chronobreak `6dcac298fb641547f69d4a9d8c5160165484e7a2`, `Content/CBProject-Converted/Spells/{SeismicShard,SeismicShardBuff,Obduracy,ObduracyBuff,ObduracyAttack,Landslide,LandslideDebuff,UFSlash,MalphiteShield,MalphiteShieldEffect,MalphiteShieldRemoval,MalphiteCleave,UnstoppableForceMarker}.cs`. También se inspeccionó su CharScriptMalphite para el ciclo de escudo y cleave. Chronobreak declara AGPLv3 en raíz; conservar atribución en adaptaciones. Fork Jorge `74f9720dd1873385ecf3cf56cfaedad516b180f7` inspeccionado como referencia secundaria; no se incorporó código de ese donante.

Diferencias materiales del donante: E usa0.5armadura y4s, pasiva usa8s; no copiar estos valores. R donante aplica un buff llamado stun en vez de derribo y usa radio300. Se adopta contrato4.20 y radio270 de datos locales; el radio histórico debe contrastarse aparte. La inmunidad durante dash y el derribo necesitan semántica del motor, no partículas ni solo stun.

## Evidencia y huecos

El arnés `tools/ChampionTests/top/MalphiteTests` ejecutó mundo real con tiempo simulado y emitió observaciones cuantitativas. Resumen reproducible: `tools/ChampionTests/top/MalphiteTests/results/summary.json` (passed_all=true,23procesos,129checks). Se separan configuración directa de estadísticas/preparación del escenario, casts reales mediante Spell.Cast y daño directo para preparar/probar la pasiva. Las primeras pruebas W entran al resolvedor AutoAttackHit; los casos w_launch y w_launch5 adicionales ordenan ataques reales mediante AI/AttackTo y verifican lanzamiento, windup, impacto normal y crítico con cleave. Compilación Release --no-dependencies:0advertencias/0errores; motor común SHA256D1E5240386C3D22DCD5E00BC7EE66DE362075496DDB60705F02750B9E00C9B16 coincide con DLLRelease compartida.

Integrado al contrato motor ApplyKnockup1.5s (parábola vertical, sin tenacidad) y token BeginCrowdControlImmunity(All) durante R. All se basa en los rechazos de SNARE/CHARM/SLOW/FEAR/SLEEP/STUN/TAUNT/SUPPRESSION del UnstoppableForceMarker donante; la fidelidad externa4.20 y altura de representación300 siguen pendientes. La pasiva usa escudo nativo; no partícula sustitutiva. Probado: escudo1000 para HP10000 en dos Malphites, daño absorbido, reinicio por impactos repetidos y recarga10s; Q130/330 con AP100, coste70/90, rechazo duranteCD, robo y expiración, interacción con slow40%; W120/140AD y armadura, cleave36/86.8 y crítico72/173.6, filtro frontal y limpieza6s; E110/270 con armadura100/AP100, AS0.7/0.5 y limpieza3s; R300/500, coste100, llegada exacta7600/7000, exclusión exterior, derribo real con tenacidad90%, inmunidad durante dash y liberación al terminar; muerte limpia W/escudo sin afectar otra instancia. Siete negativos rechazan mana insuficiente, rango0, aliado, ausencia de objetivo, muerte, distancia y Rrooted sin coste.

Lanzamiento real W acreditado: a150unidades con rango125+radio30, OnLaunchAttack registra1ataque normal y1crítico, ambos impactan tras425ms. W1 causa120/240al principal y36/72de cleave; W5 causa140/280 y86.8/173.6. STOP deja cero ataques adicionales. Qownerdeath verifica misil existente a250ms antes de matar al dueño, daño130 yslow después de muerte, ausencia dehaste en cadáver y expiración delslow. Rownerdeath verifica dash/inmunidadactivos tras150ms y200.25unidades recorridas antes de muerte, token/dash limpios y cero daño/derribo de llegada. Se contrastaron CD por datos y se probó bloqueo de Q, sin barrer enfriamientos completos de W/E/R. Faltan acumulaciones entre varias reducciones de AS, controles superpuestos, otras interrupciones de R, más instancias activas, pathing largo hacia ataques y composición cruzada. No se ha grabado ni verificado presentación cliente o partida5v5 completa.

Diagnóstico de primeras pruebas: Q5 aplica correctamente softcap de movimiento (robo bruto84.5, velocidad final418.6); se verificó cantidad robada antes del softcap. Un escenario R con destino ocupado generó empuje de colisión77unidades tras llegar, manteniendo daño/CC correctos; el escenario final separa al objetivo200unidades del centro y verifica llegada exacta. No se cambió contenido para ocultar estos resultados.






La ampliación de ataques reales detectó un fallo común: los AA de Malphite traen Flags5120 sin AffectHeroes y el validador antiguo los rechazaba. El responsable del motor añadió una rama explícita para AA reales, manteniendo enemigos/neutrales vivos, targetabilidad y categorías conocidas. El kit y los JSON por defecto no se modificaron para forzar el paso. La batería final usa el motorD1E524 completo. Cinco intentos de arranque anteriores chocaron con sockets UDP10048; sus JSON/logs se conservan en results/infrastructure-failures. Los23procesos finales usaron60100..60122 sin errores capturados.

## Interacción R3 con controles de Janna y Leona

`tools/ChampionTests/top/MalphiteUnstoppableTests/validation-r3.json` acredita28/28 comprobaciones en dos mundos nuevos de nivel6 con estadísticas normales, cero errores de scripts y motor aprobado R3 `78B4965E…D3A7993`. No es una partida completa: se preparan posiciones/rangos y se reinicia el cooldown enemigo para la segunda fase.

Q real de Janna impacta durante R, causa daño y derriba al Malphite de control inmóvil, pero no derriba ni interrumpe al Malphite que carga. El centro de R real de Leona impacta a ambos durante la carga: aturde al control y causa daño a ambos, sin aturdir ni interrumpir al que carga. Ambos R llegan al destino original, pagan100 y liberan inmunidad al llegar; las mismas habilidades sí controlan al Malphite después de aterrizar. El token de inmunidad existente funciona y no se cambió contenido de juego.

Esto cierra estas dos interacciones de la selección de campeones en el motor actual. Los datos oficiales4.20 describen carga/daño/derribo, pero no enumeran todas las categorías inmunes: el conjunto histórico completo, especialmente categorías adicionales a las del donante, continúa sin certificación primaria4.20. El manifiesto de fuentes conserva esta distinción.

