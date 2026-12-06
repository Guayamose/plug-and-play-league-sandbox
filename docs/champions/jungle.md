# Jungla 4.20: Amumu, Warwick y Xin Zhao

Estado: implementado en scripts propios. La aceptación conjunta D1 de33procesos/256comprobaciones se conserva abajo. Suplemento Xin2/12/2026:17procesos/136comprobaciones correctas en Release R2 `E63ED50F…2DE72`, cero errores, incluidos ratioQ y cronología reconciliada con donantes bajo CDR real20%. Es una instantánea del componente con scripts Xin estables, sin afirmar congelación global de Content. La fidelidad histórica y las interacciones pendientes se registran por separado; no se han incorporado los rediseños modernos.

## Fuentes y procedencia

- Datos del servidor: `Content/LeagueSandbox-Default`, referencia 4.20.0.315, CharData y SpellData de cada campeón. Las tablas de efectos no son interpretadas por el cargador, por lo que las fórmulas se adaptan explícitamente.
- [Data Dragon Amumu 4.20.1](https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/champion/Amumu.json), [Warwick](https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/champion/Warwick.json), [Xin Zhao](https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/champion/XinZhao.json). Las copias consultadas se guardan junto al harness de cada campeón. Contraste de cantidades, costes, enfriamientos y texto; estos JSON no contienen la implementación de pasivas.
- Donante Jorge, revisión `74f9720dd1873385ecf3cf56cfaedad516b180f7`: directorios Characters y Buffs de Amumu, Warwick y XinZhao. Se adaptan los contratos de hechizos, proyectil, toggle, ataque y buffs. No se localizaron avisos de copyright por archivo en estos scripts; los comentarios nuevos preservan la atribución de procedencia. GameServerLib de ese donante declara GPL-3.0-or-later; no se localizó licencia independiente de su paquete de scripts.
- Chronobreak, revisión `6dcac298fb641547f69d4a9d8c5160165484e7a2`: `CBProject-Converted/Characters/Amumu/Scripts/CharScriptAmumu.cs` para los tramos de resistencia, `Spells/Tantrum.cs` y `Spells/CursedTouch.cs` como contraste; Warwick BloodScent/InfiniteDuress para el contrato de limpieza. La raíz declara AGPL v3 y existen licencias por componente. No se copia su contrato convertido sin adaptación.

## Amumu

| Elemento | Comportamiento implementado | Fuente/observación |
| --- | --- | --- |
| Pasiva Cursed Touch | Ataques impactados reducen MR 15/25/35 en niveles 1/7/13, sin acumular; renovar reemplaza, expira a 3 s. Sólo unidades AI enemigas. | Tramos contrastados con Chronobreak; duración histórica requiere confirmación primaria adicional: donante Jorge usa 2.5 s y convertido 4 s. |
| Q Bandage Toss | Proyectil lineal de 1100, primer enemigo, 80/130/180/230/280 + 0.7 AP mágico, stun 1 s, desplazamiento de Amumu hacia el impacto. | Q principal local y DDragon. El auxiliar local contiene una tabla antigua 80/140/200/260/320 que se descarta frente al hechizo principal. |
| W Despair | Toggle; radio 300; cada 0.5 s consume 4 de maná y hace la mitad de 8/12/16/20/24 + (1/1.5/2/2.5/3 + 0.01 AP)% vida máxima. Se apaga sin maná o al morir. | Local+DDragon; corrige donante que consumía 16 maná/s y usaba una fórmula menor. Coste inicial8 del motor; apagado gratis probado mediante coste efectivo del motor. |
| E Tantrum | Reduce daño físico posterior a armadura en 2/4/6/8/10, sin negativos; recibir un autoataque reduce CD 0.5 s. Activa radio 350: 75/100/125/150/175 + 0.5 AP mágico. | Corrige asignación negativa del donante y su daño 75*rank. Sin buff pasivo que desaparezca al morir: listener del propio hechizo y rango comprobado en cada impacto. |
| R Curse of the Sad Mummy | Radio 550, 150/250/350 + 0.8 AP mágico; raíz y desarme 2 s, permite lanzar hechizos. Flags propiedad del buff, conservan CC simultáneo. | Local+DDragon; corrige radio 600 y escrituras globales de flags del donante. |
| Auxiliares | SadMummyBandageToss, CursedTouchMarker, AmumuBasicAttack/2/CritAttack; sin invocaciones. | Ataque melee resuelto por Spell.FinishCasting; no listeners nuevos en cada lanzamiento. |

El ensayo usa estadísticas explícitas: vida/maná 10000, armadura/MR/regen/CDR 0, AD 100, AP de Amumu 100. Cambiar Stats.Level para comprobar tramos no pretende probar crecimiento de estadísticas. El daño E se reduce después de armadura; queda pendiente una referencia primaria que confirme ese orden exacto histórico.

## Warwick anterior al rediseño

| Elemento | Comportamiento implementado | Fuente/observación |
| --- | --- | --- |
| Eternal Thirst | Daño mágico por impacto, por objetivo hasta 3 acumulaciones, 4 s: 3 al nivel 1, +0.5/nivel hasta 9 y +1/nivel después, 16 al 18. Curación ligada al daño efectivo. | Curva contrastada además con investigación contemporánea; confirmación primaria del orden mitigación/curación pendiente. |
| Q Hungering Strike | En campeón, max(75/125/175/225/275, 8/10/12/14/16% vida máxima) + AP; otras unidades sólo valor plano+AP. Cura 80% daño efectivo. | Local+DDragon; corrige suma en lugar del máximo y cura sobre daño sin mitigar del donante. |
| W Hunters Call | Aliados campeones en 1200: 40/50/60/70/80% AS propia y mitad para aliados, 10 s. Se suma a AS de crecimiento y objetos. | Radio de gameplay local 1200 frente a 1250 display DDragon; discrepancia declarada. Composición comprobada con nivel 18 y modificadores de objetos. |
| E Blood Scent | Por defecto activa, toggle, escaneo cada 2 s; sólo campeones enemigos vivos estrictamente bajo 50%, radio 1500/2300/3100/3900/4700, MS 20/25/30/35/40%. Visión normal sin revelar sigilo. | La región ligada al objetivo usa `revealSpecificUnitOnly=target`: el motor D1 lo aplica realmente, excluye vecinos y no revela sigilo. El comentario antiguo que lo llamaba no funcional era obsoleto; VisionRules 65/65 en D1 lo contrasta. Radio 1 es válido; no requiere cambiar el script probado. |
| R Infinite Duress | Objetivo campeón700, blink, canal1.8 s con 5 impactos mágicos (250/335/420 +2 bonusAD total), cada uno despacha onhit; suprime objetivo y da30%LS durante el canal. | Limpieza por muerte de cualquiera, interrupción, objetivo perdido y término; buffs con flags propios. |
| Auxiliares | InfiniteDuressChannel; sin invocaciones. | Contrato histórico conservado, canal ejecutado por R. |

## Xin Zhao

| Elemento | Comportamiento implementado | Fuente/observación |
| --- | --- | --- |
| Challenge | Cada ataque o E desafía un único objetivo por Xin durante 3 s; reduce15% armadura. Cambiar de objetivo retira la marca propia anterior; múltiples Xin conservan sus propias marcas, reducción no acumulable. | Pasiva por instancia, sin condición global que bloquee cambios de objetivo del donante. |
| Q Three Talon Strike | Resetea ataque; tres impactos añaden15/30/45/60/75 +20% total AD que no multiplica con crítico, reducen W/E/R1 s; tercero knockup1 s. Combo5 s renovado en cada impacto. | Usa ApplyKnockup del motor. CD9/8/7/6/5 s al terminar combo; recast bloqueado durante combo. Cronología reconciliada con donantes; traza primaria4.20 pendiente. |
| W Battle Cry | Pasiva cada tercer ataque cura26/32/38/44/50 +0.7 AP. Activa40/50/60/70/80% AS durante 5 s, aditiva con crecimiento y objetos. | Contadores por instancia e impacto real; cura mediante TakeHeal. Prueba de composiciónAS en rangos 1 y 5. |
| E Audacious Charge | Dash dirigido de 650 con seguimiento, impacto único en área 250 por 70/105/140/175/210 +0.6 AP mágico; slow25/30/35/40/45% durante 2 s. Aplica Challenge al objetivo principal; cancela al morir o perder objetivo. | Timeout de seguimiento 1.5 s: caller corregido de 1500 al contrato final en segundos. Probado activo a 1450 ms y expirado a 1500 ms, sin daño tardío. |
| R Crescent Sweep | Radio 500,75/175/275 +1 bonusAD +15% vida actual físico; máximo 600 no campeones. Gana15/20/25 armadura yMR por campeón alcanzado6 s, desplaza enemigos salvo el desafiado por este Xin. | Usa ApplyKnockback para respetar inmunidad; sin bloqueo de proyectiles moderno ni stun de aterrizaje añadido después. |
| Auxiliares | XenZhaoThrust/2/3 y XenZhaoPuncture compatibles. El daño Q lo ejecuta una sola vez el impacto ordinario. Sin invocaciones. | Los tres auxiliares de thrust son entradas de compatibilidad visual, no una segunda fuente de daño. Animaciones específicas pendientes de QA de cliente. |

Data Dragon declara `f1 attackdamage coeff1.25`; no demuestra25%adicional. La cifra idéntica en3.8.5,4.19.3,4.20.1,4.21.5,5.1.2,5.22.3 y6.3.1 contradice el texto explícito del original Riot7.19 recuperado el2/12/2026: ese parche cambia el ratio anterior0.2ADtotal a0.4ADadicional. Se conserva20%ADtotal, ahora apoyado por fuente primaria posterior y una inferencia de continuidad histórica declarada; no se presenta como traza primaria del servidor4.20. Q empieza cooldown al terminar el combo, reconciliando el cierre/expiración de los dos donantes con los números4.20. El anclaje es una decisión sustentada en donantes, sin certificación primaria4.20. Fuentes, SHA y límites: `tools/ChampionTests/jungle/xin/historical-evidence.json` y `PROVENANCE.md`.

## Pruebas y huecos

Harness por proceso: `tools/ChampionTests/jungle/amumu`, `warwick`, `xin`, argumentos `<config> <results> <port> [case]`; cultura invariante, `GameServerLauncher`, lanzamientos `Spell.Cast`, ticks `Game.Update` y resultados JSON con `passed_all` y salida no cero al fallar. Un mundo por proceso por los estáticos del servidor. La modificación directa de vida/resistencias/posición es preparación de fixtures; los impactos de habilidades y ataques se ejecutan por servidor.

| Campeón | Casos escritos | Ejecutados |
| --- | --- | --- |
| Amumu | q, qmiss, passive, w, e, r, rank5, negative, death, structures | Compilado 0 errores/0 warnings; 10 procesos/75 checks correctos, incluidos 10 contadores de errores vacíos. |
| Warwick | q, passive, w, e, r, r2, r3, r_interrupt, r_death, r_targetdeath, negative | Compilado 0 errores/0 warnings; 11 procesos/84 checks correctos, incluidos 11 contadores de errores vacíos. |
| Xin Zhao | core, dash, ultimate, expiry, instances, rank5, negative, structures; suplementos e_range, e_timeout, e_ownerdeath, e_targetdeath | Compilado 0 errores/0 warnings; 12 procesos/97 checks correctos, incluidos 12 contadores de errores vacíos. A 651 se difiere sin coste; a 650 acepta e impacta. La prueba cancela la cola entre ambos fixtures. |

Orquestador repetible: `tools/ChampionTests/jungle/Run-JungleTests.ps1 -DotnetPath <sdk/dotnet.exe> -FirstPort 59100 -ExpectedServerHash D1E5240386C3D22DCD5E00BC7EE66DE362075496DDB60705F02750B9E00C9B16 -IncludeXinDashLifecycle`. Usa binarios ya compilados, verifica el SHA256 de GameServerLib de cada harness y agrega 33 procesos a `tools/ChampionTests/jungle/summary.json` (29 base + 4 suplementarios de E). El barrido final terminó con salida 0 y 256 checks correctos. Cada resultado conserva observaciones, log propio y `assembly-snapshot.json` en `<campeón>/results/`. Todos los mundos son nuevos y sus contadores de errores de scripts están vacíos. Puertos 59100–59132, dentro de la reserva 59000–59199.

Todas las copias de GameServerLib y dependencias se refrescaron desde el mismo bundle Release D1 después de compilar únicamente los harness con `--no-dependencies`; no hubo build común. La evidencia vigente se conserva también en `evidence/D1E5240386C3D22DCD5E00BC7EE66DE362075496DDB60705F02750B9E00C9B16/accepted/`. La evidencia Debug anterior BB707233 queda archivada por su hash con `pre-D1-manifest.json`; los resultados FB/9C7 externos anteriores no se etiquetan como vigentes. El primer intento D1 con el fixture de rango mezclado queda como diagnóstico separado.

Huecos materiales además de los indicados en tablas: partidas completas 5v5; skins/partículas y sincronización visual de cliente; exhaustividad de objetos on-hit; mitigación/tenacidad/inmunidades cruzadas para todos los impactos; interrupciones simultáneas extremas; comparar cada combinación de rango/AP/resistencias contra la versión histórica. Una prueba unitaria positiva no cierra estas verificaciones.
