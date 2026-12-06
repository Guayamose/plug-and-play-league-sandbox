# Apoyos 4.20: Leona, Janna y Blitzcrank

Estado: implementados y comprobados en 50 procesos independientes de servidor: Leona 8 casos/62 comprobaciones, Janna 25/84 y Blitzcrank 17/69. Las 215 comprobaciones pasaron y todos los procesos terminaron con salida 0. Runtime común GameServerLib.dll SHA256 `D1E5240386C3D22DCD5E00BC7EE66DE362075496DDB60705F02750B9E00C9B16`.

La evidencia cuantitativa y los hashes por caso están en `work/league-sandbox/support-validation/summary.json` y las subcarpetas por campeón. Los fallos anteriores de categorías/FollowTravelTime se conservaron con sus snapshots; la corrección reside en el motor y no en compensaciones de los kits.

## Procedencia

Los datos de `Content/LeagueSandbox-Default` son la fuente local 4.20. Las fórmulas
se contrastaron con los archivos oficiales de Riot Data Dragon 4.20.1:
[Leona](https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/champion/Leona.json),
[Janna](https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/champion/Janna.json).
Los datos no describen todas las reglas del servidor, geometrías y efectos. La respuesta Janna se conserva en `tools/ChampionTests/support/JannaTests/sources/Janna-4.20.1.json`, SHA-256 `2DAD919572EBAFD49209F700A37F9EB460AD99078341457CA00668F873F8CF4E`.

Donantes: Jorge `74f9720dd1873385ecf3cf56cfaedad516b180f7` y Chronobreak
`6dcac298fb641547f69d4a9d8c5160165484e7a2`. Jorge declara GPL-3.0-or-later para
GameServerLib; no se encontró licencia independiente del paquete de scripts.
Chronobreak declara AGPL v3 en raíz. Los archivos adaptados conservan avisos de
procedencia; se trata de adaptación de esos donantes, no una reimplementación
independiente sin relación con ellos.

## Leona

Inventario, fórmulas y procedencia detallada:
`tools/ChampionTests/support/Leona/PROVENANCE.md`. Implementación:

- Sunlight por objetivo/caster, marca 3.5 s y consumo único por otro campeón aliado.
- Q conserva ataque físico normal, añade 40/70/100/130/160 + .3 AP mágico,
  aturde 1.25 s y consume el ataque potenciado una sola vez.
- W defensas 20/30/40/50/60 + .2 defensas adicionales, explosión a 3 s por
  60/110/160/210/260 + .4 AP, extensión defensiva 3 s al alcanzar enemigos.
- E misil penetrante, daño 60/100/140/180/220 + .4 AP por unidad, raíz .5 s
  y desplazamiento hacia el último campeón alcanzado.
- R 150/250/350 + .8 AP; centro aturde 1.5 s, borde ralentiza 80% 1.5 s,
  con demora y región de visión real.

Harness: `tools/ChampionTests/support/Leona/LeonaTests.csproj`; casos `q`,
`passive`, `w`, `w_miss`, `e`, `r`, `death`, `overlap`. Requiere dos aliados y tres enemigos;
las dos primeras selecciones se convierten a Leona en el fixture.

## Janna

Adaptación de Chronobreak `CharScriptJanna`, `HowlingGale`, `SowTheWind`,
`EyeOfTheStorm`, `JannaEoTSBuff`, `ReapTheWhirlwind` y `Tailwind`. Se sustituyen
los contratos Converted por listeners/actualizaciones de este servidor.
El donante es anterior a los valores 4.20: no se trasladan su pasiva 3%,
W .8 AP/4 s, escudo .9 AP ni R de 4 s.

| Habilidad | Regla 4.20 implementada |
| --- | --- |
| Tailwind | Aura de radio1000 y5% para campeones aliados, incluida Janna; no se acumula entre Jannas. Renovación cada .25 s, duración residual máxima .6 s. Corrección histórica2-dic-2026: no es global. |
| Q | Carga máxima 3 s; 60/85/110/135/160 + .35 AP, más 15/20/25/30/35 + .1 AP por segundo cargado. Knockup .5 + .25 por segundo. Dirección y origen guardados al iniciar, recast sin segundo coste; liberación automática o petición de carga real. El enfriamiento cuenta desde el primer cast, sin reiniciarse al liberar. |
| W | Pasiva 4/6/8/10/12% + .02% por AP y movimiento a través de unidades mientras está preparada. Activa 60/115/170/225/280 + .5 AP; ralentización 24/28/32/36/40% + .06% por AP, máximo80%, durante3 s. |
| E | Escudo real 80/120/160/200/240 + .7 AP durante5 s. AD 14/23/32/41/50 + .1 AP solo mientras exista ese escudo; ruptura lo retira inmediatamente. Aliados/caster/torres según flags de datos. |
| R | Canalización3 s, seis curaciones cada .5 s de la mitad de 100/150/200 + .6 AP. Desplazamiento inicial radial y cese de curación al cancelar/morir. |

Q guarda daño y duración por misil; las instancias no comparten datos mutables
de carga. La copia por instancia de SpellData forma parte de la corrección del
motor. El auxiliar `HowlingGaleSpell` conserva un proyectil sin carga funcional para lanzamientos internos;
Q crea y resuelve sus propios misiles y ese auxiliar no añade un segundo impacto.

Ejemplos con 100 AP: Q inmediato≈95, Q a carga 3 s=170 y knockup 1.25 s;
W daño 110/slow 30%; E absorbe 150 y da 24 AD; R total 480 de curación.
El contraste histórico2-dic-2026 respalda Q1100–1760, velocidad de cliente900 y
parámetro LineWidth150; las fuentes primarias y límites de inferencia se detallan
en `support-janna.md`. R conserva radio725 y destino radial875 para el knockback;
esas geometrías y la paridad de trayectorias, animaciones y partículas no están certificadas.

Harness: `tools/ChampionTests/support/JannaTests/JannaTests.csproj`; los29casos están enumerados en `tools/ChampionTests/support/JannaTests/cases.json`, incluidos radio de pasiva, alcance y velocidad de Q, CD desde inicio con/sin CDR, dos cargas simultáneas, release por paquete, wards, torres, cancelación por petición/stun/muerte y negativos de categoría antes de coste. Requiere dos Jannas azules, un tercer aliado y al menos dos enemigos; el fixture sustituye las primeras dos selecciones. Los25casos/84checks de la cabecera corresponden al estado previo, no acreditan las correcciones nuevas.
Los lanzamientos pasan por los handlers reales; las comprobaciones de escudos
provocan daño mediante el pipeline real.

## Blitzcrank

Procedencia y fórmulas detalladas:
`tools/ChampionTests/support/BlitzcrankTests/README.md`. Implementación:

- Mana Barrier: umbral20% de vida, escudo50% del maná actual,10 s, CD90 s por instancia.
- Q: misil, primer enemigo, 80/135/190/245/300 +1 AP, arrastre y limpieza.
- W:16–32% movimiento y30–62% ataque,8 s; no aplica la ralentización añadida después4.20.
- E: ataque físico real con daño total duplicado, knockup1 s, consumo único y CD al consumir/expirar.
- R: rayos pasivos cada2.5 s por100/200/300 +.2 AP y activa250/375/500 +1 AP,
  silencio .5 s. RNG de la partida y estado por instancia.

Harness: `tools/ChampionTests/support/BlitzcrankTests/BlitzcrankTests.csproj`;
casos `q`, `q_rank5`, `w`, `w_rank5`, `e`, `r`, `r_rank3`, `passive`, `multi`,
`death`, `death_flight`, `negative`, `negative_ally`, `negative_unlearned`,
`negative_mana`, `negative_silence`, `negative_range`.

## Límites de aceptación

La aceptación anterior cubre las comprobaciones enumeradas, con daño, costes, enfriamientos, escudos, curación, controles, expiración, cancelación, muerte e instancias independientes observados en el servidor real. No certifica fidelidad histórica de todas las geometrías o trayectorias.

Siguen pendientes la batería cruzada de spell shields, tenacidad/inmunidades, ataques cegados, visibilidad, colisiones y partidas completas 5v5. Leona conserva las discrepancias de geometría descritas en su ficha, la interacción cosmética de gafas−1 no se implementó y la paridad visual no está certificada. El contraste primario de Q de Janna y los huecos restantes de trayectorias reales y geometría de R se detallan en `support-janna.md`.
