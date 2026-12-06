# Top: Garen, Malphite y Darius

Referencia:4.20.0.315 y datos locales fijados; contraste puntual oficial Data Dragon4.20.1. Esta ficha distingue implementación y evidencia. Garen supera23 procesos/casos y146 comprobaciones, con cero errores de scripts capturados y build Release sin errores ni advertencias. Darius supera22 casos y111 comprobaciones; Malphite supera23 casos y129 comprobaciones. En total68 procesos y386 comprobaciones aprobadas, con cero errores de scripts capturados. Los tres usan el motor Release común SHA256 D1E5240386C3D22DCD5E00BC7EE66DE362075496DDB60705F02750B9E00C9B16.

## Garen

Código por instancia en `Characters/Garen` y `Buffs/Garen`. Se conservan nombres del contenido original; se añadieron Q, W y CharScript, se sustituyeron E/R incompletas. No hay estado mutable estático, tareas ni reloj real.

| Componente | Regla implementada | Evidencia histórica |
| --- | --- | --- |
| Perseverance |0,4% vida máxima/s, después de10s sin daño no proveniente de minion; habilidad enemiga reinicia; TakeHeal respeta reducción de curación | Descripción de pasiva Data Dragon4.20.1; conducta de activación al aparecer pendiente de contraste adicional |
| Q | Retira ralentizaciones;35% velocidad1,5/2,25/3/3,75/4,5s; siguiente ataque durante4,5s añade30/55/80/105/130 +0,4AD, silencio1,5/1,75/2/2,25/2,5s;25 alcance extra | Datos locales GarenQ/GarenQAttack y tooltip oficial |
| W pasiva |20% armadura/MR adicionales; se recalcula al cambiar estadísticas | Tooltip oficial4.20.1; se evita error del donante que restaba20% de base tras multiplicar por1,2 |
| W activa |30% reducción física/mágica y30% tenacidad durante2/3/4/5/6s; daño verdadero no reducido | Tooltip oficial. Effect3=75 es dato no usado por ese tooltip y NO se trata como75% tenacidad |
| E | Seis ticks en3s, radio325, daño/s20/45/70/95/120 +(70/80/90/100/110)%AD;75% daño a minions; no ataca y atraviesa unidades, con20% penalización al moverse solapando minions/monstruos; recast tras1s termina efecto y comienza CD | Datos locales GarenE; cronología precisa del primer tick y crítico de50% extra requieren contraste adicional |
| R |175/350/525 + vida perdida /(3,5/3/2,5), daño mágico, campeón enemigo dirigido | Datos locales GarenR y tooltip oficial |

Procedencia de comportamiento: Jorge `74f9720dd1873385ecf3cf56cfaedad516b180f7` `Characters/Garen/{Q,W,E,R,CharScriptGaren}.cs`, `Buffs/Garen/*`; fórmula R también contrastada con Chronobreak `6dcac298fb641547f69d4a9d8c5160165484e7a2` `Spells/GarenJustice.cs`. Implementación nueva del contrato local; no se importan sus hilos, estado estático ni azar sin semilla. Licencias y límites de procedencia en `docs/ROSTER_SELECTION.md`.

Arnés: `tools/ChampionTests/top/GarenTests`; resumen reproducible `summary.json`, JSON/log por caso. Una instancia de Game por proceso;23 casos parametrizados q1..5,w1..5,e1..5,r1..3,passive,cancel,death,negative,ecrit. Q usa ataque lanzado por órdenes del servidor; habilidades usan Spell.Cast, sin llamar directamente al script. Preparación de estadísticas/posiciones es instrumental. Estado actual:23 casos y146 comprobaciones aprobadas; build limpio y cero errores de scripts capturados.

Pendientes explícitos: comparar con fuente histórica los ticks iniciales, críticos de E y aplicación de pasiva frente a mascotas; validar muerte/reaparición, múltiples CC simultáneos, ruptura de Q por ceguera y factores de daño de objetos. No se certifica una partida completa ni todas las interacciones por estos casos.

## Malphite

Inventario y evidencia detallada en `top-malphite.md`;23/23 procesos y129/129 comprobaciones aprobadas. Incluye ataques W realmente lanzados normales y críticos, colisión Q, muerte del dueño con Q en vuelo, muerte durante R, escudo y derribo real. Resumen: `tools/ChampionTests/top/MalphiteTests/results/summary.json`. El motor corrigió la validación de AA cuyos datos incompletos carecían de AffectHeroes; no se alteraron datos ni el kit para forzar el resultado.

## Darius

Inventario y evidencia detallada en `top-darius.md`;22/22 casos y111/111 comprobaciones aprobadas, incluido daño físico con penetración E, ataque W lanzado, ventana R, expiración y aislamiento/disipación entre dos Darius. Resumen: `tools/ChampionTests/top/DariusTests/scratch/summary.json`.


Composición actual de controles: los objetos del grupo `ItemTenacity` aportan sólo su fuente más fuerte y restauran la restante al retirarla; los modificadores sin grupo conservan su composición ordinaria. Courage registra su 30% en `CrowdControlDurationReduction`, separado de la tenacidad de objetos. `Buff.ApplyTenacity` multiplica ambos factores al aplicar un control reducible: con 35% de objeto y Courage queda `0,65 × 0,70 = 0,455` de la duración original. No se recalcula mediante un snapshot del inventario. Los casos `NamedItemTenacityUsesStrongestAndRestoresRemainingSource` y `NamedItemTenacityKeepsIndependentControlReductionAndUngroupedStats` de `GameServerLibTests/Tests/ItemCoreHooks420Tests.cs` pasaron en `work/league-sandbox/critical/core/core-R4.trx` y verifican agrupación, retirada y separación de ambas vías.

La matriz real de `tools/IntegratedEnvironmentTests/cross_matrix.py` pasó en `work/league-sandbox/critical/integrated/r4-matrix-01/summary.json`: Leona Q aturde 1,25 s en el control y 0,875 s bajo Courage. Ese escenario usa campeones de nivel1 y no compra Mercury ni otros objetos terminados; acredita la reducción de W frente al ataque real de Leona, no la combinación completa Courage+objetos. La composición conjunta durante una partida y su fidelidad histórica exacta siguen requiriendo evidencia específica; pasar los fixtures del núcleo y esta matriz acotada no las certifica.

Resumen combinado: `tools/ChampionTests/top/summary.json`. Todos los arneses compilaron Release sin errores ni advertencias. Los ensayos de arranque que colisionaron con puertos UDP se distinguen de fallos de kit; los últimos barridos usan puertos exclusivos y captura de errores. Malphite conserva sus fallos de infraestructura en results/infrastructure-failures.
