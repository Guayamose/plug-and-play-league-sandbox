# Tristana servidor real

`TristanaProbe <config.json> <results.json> <port> [case]`

Casos independientes, un mundo por proceso: `q`, `w`, `e`, `r`, `passive`, `negative`, `reset`, `ranks`, `overlap`, `death`, `cc_overlap`, `ap`. Config incluida: cuatro clientes Tristana, dos por equipo, mapa11, costes y enfriamientos activos. El puerto debe estar libre. Los resultados contienen `checks`, `failed_checks`, `passed_all`; código de salida1 si falla cualquier comprobación.

Compilar con el coordinador: el ProjectReference recompila salidas comunes del servidor. Este arnés inicia GameServerLauncher y ejecuta Spell.Cast/AutoAttackSpell.Cast, proyectiles, Game.Update y buffs reales. Las muertes externas del caso reset/death son estímulos con TakeDamage; no se presentan como pruebas del hechizo que inflige ese daño. No llama directamente a funciones de daño de scripts de Tristana.

Snapshot `ddragon-4.20.1-Tristana.json`: recuperado de la URL oficial documentada en `docs/champions/adc-tristana.md` el19-11-2026. Se excluyen skins/lore/recomendaciones; contiene únicamente identificación, estadísticas, hechizos y pasiva. Datos de Riot Games.

Estado final de ejecución: 12/12 casos y 130/130 comprobaciones aprobadas con CharScript cargado y cero errores log4net; resumen en el workspace projectless `work/league-sandbox/adc-tests/tristana/summary.final.json`. La matriz completa de rangos, inmunidades, terrenos, atribución de asistencias y efectos combinados requiere aceptación del integrador; los límites concretos están en la ficha histórica.
