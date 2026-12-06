# Darius — referencia 4.20 y aceptación

Estado: aceptación anterior de 22 mundos/111 comprobaciones conservada abajo como registro del snapshot de noviembre. Revisión histórica 2026-12-02: curva de sangrado y coste de relanzamiento R contrastados con notas originales de Riot; corregida persistencia del relanzamiento R al morir. La cadencia del sangrado y el anclaje del cooldown R siguen abiertos; la aceptación anterior no los certifica históricamente. La ejecución ampliada se registra en la sección final.

## Fuentes y procedencia

Datos locales leídos: `Stats/Darius/Darius.json`; SpellData de DariusCleave, DariusNoxianTacticsONH, DariusNoxianTacticsSlow, DariusAxeGrabCone, DariusAxeGrabArmorPen, DariusExecute, DariusHemo y DariusHemoMarker. Contraste oficial: https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/champion/Darius.json, consultado 2026-11-19. Los campos auxiliares de SpellData contienen valores reutilizados de otros hechizos y no constituyen por sí solos lógica ejecutable.

Donante investigado: Jorge 74f9720dd1873385ecf3cf56cfaedad516b180f7, `Characters/Darius/{CharScipts,Passive,Q,W,E,R}.cs` y `Buffs/Darius/*.cs`. Las reglas de daño Q/R y nombres de buff/partícula se adaptan de este donante. No hay aviso individual de autoría en esos archivos. GameServerLib declara GPL-3.0-or-later; no se localizó licencia independiente del paquete de scripts. No se incorpora código de Chronobreak.

## Inventario y reglas

| Parte | Reglas 4.20 |
| --- | --- |
| Pasiva Hemorrhage | Ataques que impactan y Q/R aplican una acumulación; máximo cinco; duración cinco segundos renovada. Daño mágico por acumulación, 12–36 según nivel (12/12/15/15/…/36/36) más 30% bonus AD. El motor lo reparte en cuatro pulsos de 1,25s; esa cadencia no está probada históricamente. 5% velocidad de movimiento por campeón enemigo sangrante. Sin Noxian Might. |
| Q DariusCleave | Daño físico interior 70/105/140/175/210 +70% bonus AD; exterior ×1,5. Radios de datos: 270/425. Un sangrado por objetivo en ambas zonas. Maná 40; CD 9/8/7/6/5s. Sin curación ni demora de 0,75s del rediseño. |
| W DariusNoxianTacticsONH | Potencia el siguiente ataque durante seis segundos, reinicia ataque, +50 alcance. Daño total120/140/160/180/200% AD. Reduce velocidad de movimiento y ataque20/25/30/35/40% durante2s. CD8s menos1s por acumulación preexistente al impacto. Maná30/35/40/45/50. |
| E DariusAxeGrabCone | Pasiva5/10/15/20/25% penetración de armadura. Cono frontal550, ángulo de datos25. Atrae enemigos. Sin daño/sangrado. Maná45; CD 24/21/18/15/12s. |
| R DariusExecute | Sólo campeón enemigo, alcance475. Daño verdadero160/250/340 +75% bonus AD, ×(1+0,2×acumulaciones previas). Si mata permite relanzamiento durante20s renovables y conservados al morir. Maná100 en cada lanzamiento y relanzamiento; sin devolución de maná ni reinicio permanente en rango3. CD base120/100/80s; anclaje temporal no resuelto. |

Auxiliares: buff DariusHemo (icono de acumulaciones), CharScriptDarius (estado por fuente, pulsos y velocidad), DariusNoxianTacticsONH (ataque preparado), DariusNoxianTacticsSlow (doble reducción), DariusAxeGrabArmorPen (pasiva E), DariusExecuteMulticast (ventana R). No invoca unidades.

## Discrepancias y límites abiertos

- Jorge aplica Q exterior dos sangrados, aplica pasiva al lanzamiento en vez del impacto, no instala pasiva E, ignora sangrados al calcular CD W y usa magnitud/duración incorrecta de ralentización W. La adaptación debe corregirlos.
- La fórmula del donante para Hemorrhage (18+nivel) no coincide con Riot5.16: su valor anterior establece12–36 con incremento3 cada dos niveles. La fórmula adaptada coincide con esta tabla. La cadencia y fase de pulsos al renovar siguen sin evidencia primaria suficiente.
- E usa ArmorPenetration del atacante en la mitigación común incorporada por el integrador. Verificado por autoataques reales en los cinco rangos.
- R: el coste100 de cada relanzamiento queda contrastado por la introducción explícita de relanzamientos gratuitos en Riot5.16. Riot5.7 introduce devolución de maná y reinicio permanente rango3, posteriores a4.20. El anclaje del CD sigue abierto: la nota original Riot4.1 sólo cambia12→20s y no contiene la aclaración «on-cast» de algunas fuentes secundarias. Se conserva temporalmente la lógica del donante (CD completo al finalizar ventana); no se certifica como comportamiento4.20.
- Sin verificación visual del cliente4.20 para partículas/animaciones ni sensibilidad del cono/bordes de radios.

## Pruebas

Arnés propio `tools/ChampionTests/top/DariusTests`, usando GameServerLauncher, Spell.Cast, autoataque real y Game.Update con tiempo simulado. Se registran observaciones de daño bruto y mitigado, maná, cooldown, acumulaciones, estados y expiraciones en scratch/summary.json y JSON/log por caso. Las estadísticas modificadas para preparar escenarios se identificarán como preparación; no se presentarán llamadas directas a TakeDamage como evidencia de lanzamiento de habilidad.

La lógica de sangrado reside por fuente en CharScriptDarius. El buff cliente DariusHemo representa la última fuente: dos Darius no comparten acumulaciones de juego. La retirada explícita del icono elimina las fuentes; su reemplazo al renovar no elimina acumulaciones de ninguna fuente. El caso isolation verifica ambos caminos. El salto R se emite mediante ForceMovement al resolver el lanzamiento; el ajuste visual exacto requiere cliente.


El JSON oficial consultado se conserva en tools/ChampionTests/top/DariusTests/darius-4.20.1.source.json; source-manifest.json registra URL y SHA-256 para reproducir el contraste.

## Resultados de aceptación ejecutados

22 procesos/mundos independientes; 111 comprobaciones, todas aprobadas. Compilación Release del arnés: 0 advertencias, 0 errores. La carga real compila los scripts actuales en memoria. DLL de motor del arnés idéntica al Release común: SHA-256 `D1E5240386C3D22DCD5E00BC7EE66DE362075496DDB60705F02750B9E00C9B16`.

- Q rangos 1–5: daño interior 105/140/175/210/245 y exterior 157,5/210/262,5/315/367,5 con 50 bonus AD; exactamente un sangrado por cada víctima y sin curación. Maná 40 y CD 9/8/7/6/5 comprobados.
- W rangos 1–5: ataque real 180/210/240/270/300 con 150 AD; dos sangrados previos reducen CD a 6 s, coste 30/35/40/45/50; movimiento y ataque reducidos 20/25/30/35/40%, con expiración 2 s.
- E rangos 1–5: penetración 5/10/15/20/25%; daño real contra 100 de armadura: 76,9231/78,9474/81,0811/83,3333/85,7143 con 150 AD. Atrae objetivo frontal hasta 150 y no desplaza el lateral; no produce daño ni sangrado por sí misma. Coste 45 y CD 24/21/18/15/12 comprobados.
- R rangos 1–3 con cinco acumulaciones y 50 bonus AD: 395/575/755 de daño verdadero; coste 100 y CD 120/100/80. La muerte del objetivo restablece disponibilidad y la ventana expira a20s. El arnés anterior comprobaba CD120 al expirar; esa aserción reflejaba el donante y se retira de la aceptación histórica por falta de evidencia independiente.
- Pasiva: cuatro pulsos mágicos de 6,75 en nivel 1 con 50 bonus AD; una víctima otorga 5% velocidad y ambos expiran. Dos Darius conservan 2 y 1 acumulaciones propias sobre la misma víctima; retirada explícita del icono elimina ambas fuentes.
- Negativos: sin rango aprendido, sin maná, silencio, R fuera de alcance, R aliado, Q fuera del área.

La preparación del escenario instantáneo Q incluye un tick simulado tras posicionar las víctimas para actualizar el índice espacial. W mide velocidad real porque el motor almacena ralentizaciones negativas en su colección de slows, separada de MoveSpeed.PercentBonus. Estos ajustes pertenecen al arnés; el kit no requirió cambios tras los resultados funcionales.


Cada mundo adjunta captura Error/Fatal de log4net desde antes de crear GameServerLauncher. Los 22 checks no_script_runtime_errors aprobaron con listas vacías: 89 checks funcionales más 22 de integridad, 111 en total. La ejecución final usó puertos exclusivos 55310–55347.


Revalidación final AA: repetidos los 22 mundos y 111 checks con el snapshot común final D1E52403…C9B16. Todos pasan, con cero Error/Fatal capturados. No se modificó código del kit para esta revalidación.


## Reconciliación primaria 2026-12-02

Manifiesto reproducible: `tools/ChampionTests/top/DariusTests/historical-evidence.json`, con URL original, captura fechada, SHA-256 de respuesta y valores esperados independientes. Las notas son documentos originales de Riot conservados por Internet Archive; no se toma la wiki como autoridad de constantes.

- [Riot4.1, captura2014-01-17](https://web.archive.org/web/20140117020539id_/http://na.leagueoflegends.com/en/news/game-updates/patch/patch-41-notes): la ventana después de matar pasa de12 a20s. La nota no especifica cuándo empieza el CD.
- [Riot5.7, captura2015-04-10](https://web.archive.org/web/20150410184513id_/http://na.leagueoflegends.com/en/news/game-updates/patch/patch-57-notes): incorpora devolución25/50/100 y reinicio completo en rango3. Por tanto no corresponden a4.20.
- [Riot5.16, captura2015-08-22](https://web.archive.org/web/20150822015953id_/http://na.leagueoflegends.com/en/news/game-updates/patch/patch-516-notes): describe la curva previa de sangrado y añade relanzamientos R gratuitos y coste inicial0 de rango3. Los valores anteriores permiten reconstruir la tabla12,12,15,15,18,18,21,21,24,24,27,27,30,30,33,33,36,36 y coste100 de cada R en4.20. Es una reconstrucción por valores previos de un cambio oficial posterior; no se presenta como código del servidor4.20. La aplicación de esos valores previos a4.20 es una reconstrucción histórica; la nota original intermedia5.7 no cambia la curva ni el coste base.
- Cliente extraído en Chronobreak commit`6dcac298fb641547f69d4a9d8c5160165484e7a2`, `DATA/cfg/game.cfg` versión4.20.315: `DariusExecuteMulticast.lua` declara `PersistsThroughDeath=true`. Se corrige el buff local, que antes cancelaba la ventana al morir. Se conserva una copia del metadato en `tools/ChampionTests/top/DariusTests/sources/`; no se incorpora código del servidor Chronobreak.
- `DariusExecute.ini` distingue alcance real475 y presentación460, con tiempo de lanzamiento0,3667s. Esto reconcilia el460 de Data Dragon con el475 de los datos de juego; no se cambia el alcance por el valor de presentación.

Los nuevos casos `passivelevels`, `resetmana1`/`2`/`3` y `resetdeath` usan ataques/lanzamientos reales y tiempos simulados. `passivelevels` prepara explícitamente el nivel y0 bonus AD sin fingir que verifica el crecimiento de estadísticas; compara el total del sangrado con una tabla literal independiente, aislando la curva base. Los casos R comprueban coste100, ausencia de devolución, rechazo con99 de maná, renovación de ventana20s, reinicio temporal también en rango3 y persistencia al morir mediante un Q enemigo real. Los casos de coste preparan nivel18 para impedir que el crecimiento de maná al subir de nivel por XP de las muertes contamine la medición.

El caso pasivo sólo exige total27 con50 bonus AD en nivel1 y registra sus pulsos; no exige una cadencia histórica no demostrada. La prueba de expiración R ya no exige CD120 al final de ventana: registra el valor y mantiene el anclaje como cuestión abierta. Se requieren captura4.20 controlada o lógica original del servidor para cerrar ambos límites.

## Aceptación R2 ejecutada 2026-12-02

27 escenarios distintos,150/150 comprobaciones finales (123 funcionales y27 de captura Error/Fatal), sin errores de scripts. Motor común R2 SHA-256 `E63ED50F5F2C75997B5ADABB9A5D2EB6A428AD1FAD29C0816511D96F8602DE72`; arnés Release compilado con SDK6 y `BuildProjectReferences=false`,0 advertencias/0 errores. No se recompiló el motor común.

Evidencia seleccionada por caso: `tools/ChampionTests/top/DariusTests/scratch/R2-20261202/acceptance-summary.json`. Se ejecutaron31 procesos:27 iniciales y4 repeticiones justificadas por preparación del arnés. Los tres casos de coste necesitaban fijar nivel18 porque la segunda muerte daba XP y añadía27,0252 de maná al subir de nivel; no era una devolución R. El primer intento de muerte usó un autoataque enemigo aceptado que no mató dentro del escenario; la prueba final usa un Q real de Annie, observa salud0/muerte y conserva la ventana. No se presenta ese primer intento como prueba de defecto del autoataque del motor. Se conservan todos los fallos iniciales y sus logs; las otras23 ramas no cambiaron y no se repitieron.

Las seis fuentes Content de Darius permanecieron idénticas antes/después, con hashes en el resumen; el motor y sus dependencias quedaron fijados. Otros componentes Content seguían cambiando por sus responsables, por lo que éste es un resultado del componente Darius, no una congelación global del entorno.

Resultado histórico acotado: tabla base por los18 niveles, coste100 inicial/repetido en los tres rangos R, ausencia de devolución, bloqueo con99, ventana renovada20s, reinicio temporal rango3 y persistencia al morir. Siguen abiertos cadencia/fase del sangrado y anclaje del CD R; pasar estas pruebas no cierra esas cuestiones ni prueba una partida5v5 completa.
