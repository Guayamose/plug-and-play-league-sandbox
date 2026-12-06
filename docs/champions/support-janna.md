# Janna: contraste histórico4.20

Revisión2-dic-2026. Dos reglas previas eran incorrectas: Tailwind se aplicaba globalmente y Q reiniciaba todo el enfriamiento al liberar. Ahora la pasiva tiene radio1000 y el enfriamiento de Q sigue contando durante la carga. El recast explícito libera sin otro pago ni otro cast ordinario.

## Fuentes primarias y constantes

Las copias de anuncios originales de Riot y sus SHA256 se conservan en `tools/ChampionTests/support/JannaTests/sources/`; el índice `historical-evidence.json` enumera campos, URLs archivadas, hashes y limitaciones.

| Regla | Evidencia y decisión |
| --- | --- |
| Tailwind1000 | [Anuncio original4.13, captura6-ago-2014](https://web.archive.org/web/20140806161457id_/http://na.leagueoflegends.com:80/en/news/game-updates/patch/patch-413-notes): radio800→1000. Confirma el campo `passive1range=1000` del JSON local y `Passive1Range=1000` de la extracción de cliente de Chronobreak. El texto de Data Dragon omite el alcance; no prueba un aura global. |
| Q CD desde primer cast | El mismo anuncio4.13 cambia el inicio del enfriamiento a la invocación, antes de liberar. Con rango1 son14s desde ese instante; cargar3s deja11s. Con40%CDR son8.4s totales y5.4s restantes después de cargar3s. |
| Q alcance1100–1760 | [Anuncio original5.17, captura4-sep-2015](https://web.archive.org/web/20150904011253id_/http://na.leagueoflegends.com:80/en/news/game-updates/patch/patch-517-notes): alcance mínimo previo1100 y crecimiento previo20%/s. Data Dragon4.20.1 y el JSON Q corroboran20%/s, carga3s. El máximo1760 es1100×(1+0.2×3);1700 es el indicador redondeado del cliente, no una prueba de corte exacto. Es triangulación histórica con datos anteriores al cambio5.17, no código de servidor4.20 recuperado. |
| Q velocidad900 | `HowlingGaleSpell.json`, `Values.SpellData.MissileSpeed=900`; coincide con el `.ini` de cliente de Chronobreak. No se encontró código de servidor4.20 que la sobrescriba ni una captura que mida la velocidad histórica en partida. |
| Q LineWidth150 | El mismo auxiliar tiene `LineWidth=150`. [Anuncio original5.1, captura15-ene-2015](https://web.archive.org/web/20150115120011id_/http://na.leagueoflegends.com/en/news/game-updates/patch/patch-51-notes) reduce ese valor previo150 a120. El motor actual lo pasa como radio de colisión; las pruebas comprueban esa traducción, sin afirmar una anchura total150 ni certificar cada borde histórico. |

## R: evidencia insuficiente

El JSON de cliente tiene `CastRange=725` y `CastRadius=600`; por sí solos no prueban el área del resolvedor del servidor. La implementación conserva consulta725, destino radial875 y desplazamiento0.5s, sin promoverlos a constantes históricas verificadas.

El servidor antiguo de temporada1 conservado por Chronobreak y brokenwings usa área700, `MoveAway.Distance=1000`, velocidad1200 y buff0.75s. También usa curación/canalización obsoletas. Su `MoveAway` recibe varios parámetros de movimiento; copiar1000 como destino radial4.20 sería otra suposición. El Lua de cliente posterior conservado por Chronobreak tiene metadatos de canal3s, pero ya no contiene la lógica del servidor. No resuelve la discrepancia geométrica.

## Pruebas independientes

El arnés tiene29casos. Los nuevos `q_cooldown` y `q_cooldown_cdr` verifican el plazo desde la primera invocación con0/40%CDR. `q_geometry` y `q_geometry_full` comparan destinos1100/1760, desplazamiento225en250ms y dos objetivos laterales; los esperados están fijados desde las fuentes, sin leer las constantes del script. `passive` comprueba un aliado dentro de1000, fuera y a distancia global, separando la segunda Janna para que su propia aura no falsee el caso.

R2 aprobado:29/29procesos y132/132comprobaciones, cero errores de scripts capturados. `tools/ChampionTests/support/JannaTests/results/R2/summary.json` conserva observaciones, puertos, hashes del runtime/fixture y manifiestos de los scripts de Janna idénticos antes/después. Motor `E63ED50F5F2C75997B5ADABB9A5D2EB6A428AD1FAD29C0816511D96F8602DE72`; build Release sin advertencias ni errores, sin recompilar dependencias.

El directorio `R2-initial` conserva tres diagnósticos del fixture: un aliado lejano situado en la base enemiga activó errores del láser ajeno a este kit; medir desplazamiento horizontal como distancia plana estricta ignoró la proyección del terreno; el caso ward esperaba daño>95por el segundo windup del recast antiguo. El fixture final coloca al aliado lejos del combate, exige velocidad900y225±1de desplazamiento horizontal en250ms y compara el lanzamiento inmediato con daño95del tooltip. Los destinos1100/1760mantienen su tolerancia original.

Estas pruebas acreditan el comportamiento actual y la traducción de datos de cliente. No certifican una trayectoria capturada en4.20 ni la geometría de R. La evidencia anterior de25casos/84checks sigue siendo del binario previo. R2 es una captura por componente: otros agentes terminaban contenido ajeno durante el barrido; no se afirma un congelado de todo Content ni una partida5v5continua.
