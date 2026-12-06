# Tristana anterior al rediseño, referencia 4.20

Estado: implementación compilada y comprobada con servidor real en la ventana coordinada. La fidelidad histórica completa y la batería cruzada siguen pendientes. No se implementa Explosive Charge ni acumulaciones de la E moderna.

## Fuentes y procedencia

- Datos primarios leídos: `Content/LeagueSandbox-Default/Stats/Tristana/Tristana.json` y `Spells/{RapidFire,RocketJump,RocketJumpSlow,DetonatingShot,BusterShot,TristanaBasicAttack,TristanaBasicAttack2,TristanaCritAttack}`. Al empezar, no existía `LeagueSandbox-Default4.20`; el integrador está preparando la selección histórica. Esos datos deben seguir coincidiendo con la selección final.
- Contraste oficial recuperado el 19-11-2026: [Data Dragon 4.20.1 Tristana](https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/champion/Tristana.json). Snapshot de estadísticas, hechizos y pasiva en `tools/ChampionTests/adc/tristana/ddragon-4.20.1-Tristana.json`. Datos de Riot Games; esta procedencia es independiente de las licencias del código.
- Donante Jorge, revisión `74f9720dd1873385ecf3cf56cfaedad516b180f7`, `Content/LeagueSandbox-Scripts/Characters/Tristana/{CharScriptTristana,BasicAttack,Q,W,E,R}.cs` y `Buffs/Tristana/{RapidFire,RocketJumpSlow,DetonatingShot,ExplosiveShotDebuff}.cs`. Consultado, sin copiar su código: no se localizó licencia independiente de scripts; GameServerLib declara GPL-3.0-or-later. No se presume que esa licencia cubra automáticamente el paquete.
- Referencia de comportamiento Chronobreak, revisión `6dcac298fb641547f69d4a9d8c5160165484e7a2`, `Content/CBProject-Converted/Characters/Tristana/Scripts/CharScriptTristana.cs` y `Spells/{RapidFire,RocketJump,DetonatingShot,BusterShot}.cs`. La raíz declara GNU AGPL versión 3. Las clases de buffs están dentro de esos mismos archivos de hechizo. Los archivos consultados no contienen avisos individuales de autoría. La adaptación conserva esta atribución en cabeceras y una copia de la licencia raíz junto a los scripts de Tristana; no se atribuye al trabajo nuevo la autoría del donante.

| Archivo nuevo | Procedencia de la lógica |
| --- | --- |
| `Characters/Tristana/TristanaRules.cs` | Fórmulas nuevas equivalentes a tablas JSON primarias y coeficientes oficiales. |
| `Characters/Tristana/CharScriptTristana.cs` | Tabla de alcance de Chronobreak; lógica nueva de eventos y registro del último daño para distinguir ataques de hechizos. |
| `Characters/Tristana/Q.cs`, `Buffs/Tristana/RapidFire.cs` | Implementación nueva desde datos oficiales; no adopta duración del donante. |
| `Characters/Tristana/W.cs` | Curva de velocidad/gravedad adaptada de Chronobreak RocketJump.SelfExecute; tablas, radio y ralentización de 4.20. Listeners reales de éxito/fallo/muerte. |
| `Buffs/Tristana/RocketJumpSlow.cs` | Implementación nueva del 60% oficial. |
| `Characters/Tristana/E.cs`, `Buffs/Tristana/ExplosiveShotDebuff.cs` | Comportamiento DoT/heridas de Chronobreak contrastado con oficial; daño 4.20 y eventos nuevos de servidor. |
| `Characters/Tristana/R.cs`, `Buffs/Tristana/BusterShot.cs` | Desplazamiento de vecinos, radio y velocidad de Chronobreak; daño/distancia de JSON 4.20. Control temporal propio de Buff. |
| `Characters/Tristana/BasicAttack.cs` | Metadatos nuevos; el motor resuelve impactos y críticos de los tres ataques de datos. |

## Inventario y reglas

| Componente | Valores por rango y reglas |
| --- | --- |
| Draw a Bead | Alcance base 550; +9 por nivel después del primero: nivel 2 =559, nivel 18 =703. Modificador absoluto recalculado, sin sumar repetidamente el mismo objeto. E/R acompañan el alcance de ataque. |
| RapidFire (Q) | +30/50/70/90/110% AS durante **5 s**, aditivo con AS por nivel; coste 0, CD20 s. Buff por instancia reemplazable y retirada automática del modificador. |
| RocketJump (W) | 70/115/160/205/250 +0.8 AP mágico al **aterrizar**. Salto máximo900; radio270 de SpellData. 60% slow durante1/1.5/2/2.5/3 s. Coste60; CD22/20/18/16/14. Reset en baja o asistencia de campeón enemigo. Sin daño al partir ni al interrumpirse/morir. |
| DetonatingShot (E) pasiva | Aprendida E: las bajas con ataque básico explotan radio300, 50/75/100/125/150 +0.25AP mágico. No explosión por bajas con DoT/W/R ni por E no aprendida; no cadena de explosiones por hechizo. |
| DetonatingShot (E) activa | Proyectil dirigido1400; 80/125/170/215/260 +1AP mágico repartido en5 ticks de1 s; heridas50% a curación y regeneración durante5 s. Coste50/60/70/80/90; CD16. Sin bomba moderna ni detonación anticipada. |
| BusterShot (R) | Proyectil1600; 300/400/500 +1.5AP mágico al objetivo. Empuje600/800/1000 al objetivo y enemigos radio200 alrededor del impacto; daño solo al objetivo principal. Velocidad1500 del donante; control ligado a fin de desplazamiento. Coste100; CD100/85/70. |

## Diferencias exactas entre fuentes y decisiones

- **Pasiva:** Jorge suma7.5 al subir nivel; Chronobreak contiene `{0,9,18,...,162}` e indexa `[level-1]`, por lo que nivel18 recibe153. Se usa9×(nivel−1); DDragon describe crecimiento pero no cuantifica el incremento. E/R crecientes requieren corroboración histórica adicional: el donante BusterShot.AdjustCastInfo usa una fórmula distinta basada en nivel de W, que no se adopta.
- **Q:** Jorge usa7s con30/50/70/90/110%; Chronobreak usa7s con30/45/60/75/90%; DDragon4.20.1 exige5s con30/50/70/90/110%. Se adopta4.20. Los bonus de AS se expresan en `PercentBaseBonus` para sumarse al crecimiento de nivel.
- **W:** CastRange JSON25000 es rango técnico; CastRangeDisplayOverride y oficial fijan900. Chronobreak usa cooldown20/18/16/14/12, radio300 y slow2.5s fijo; Jorge usa radio350 y slow65/70/75/80/85%. Se usan rango900, radio270 JSON, CD22/20/18/16/14 y60% con1→3s oficiales. El radio270 todavía necesita prueba espacial con cliente, ya que los donantes discrepan. La curva visual procede del donante y no se declara exactitud cinemática del cliente4.20.
- **E:** Chronobreak usa daño por tick22/28/34/40/46 (total110/140/170/200/230), que discrepa del total80/125/170/215/260 de JSON/oficial. Jorge total coincide pero su reloj inicia en500ms. Se usa total oficial en cinco ticks al segundo1,2,3,4,5. La cadencia precisa inicial requiere corroboración de cliente. El coeficiente JSON1 pertenece al DoT y Coefficient2=.25 al pasivo. No se interpreta Effect2=4/5/6/7/8 como duración.
- **E pasiva:** oficial especifica ataques básicos; la cabecera descriptiva más general dice bajas. Se exige que el daño fatal sea un ataque básico real, a través de `DamageData.IsAutoAttack`, y radio300 de Chronobreak.
- **R:** CD100/85/70 de campos Cooldown/oficial; Effect3=90/75/60 está desfasado y no se usa. Radio secundario200 JSON concuerda con Chronobreak. Jorge solo empuja el objetivo y usa2200 de velocidad; se adapta área200/velocidad1500 de Chronobreak. No se copia su reactivación global de estados: `Buff.SetStatusEffect(Stunned,true)` compone el CC y se retira al terminar el movimiento. Margen50ms de duración del buff es tolerancia de actualización del servidor, no cifra histórica. Posición coincidente usa ejeX como dirección definida para evitar NaN; comportamiento exacto del cliente pendiente.

## Contratos del motor y límites

Los listeners se registran por instancia y se retiran en OnDeactivate; los buffs eliminan automáticamente listeners/modificadores al expirar. Muerte cancela estado de vuelo; DoT desaparece al morir el objetivo y puede seguir al morir su lanzador. Tiempo simulado de `OnUpdate`; sin reloj real, estado estático mutable ni azar propio. E/R resuelven con `ApiEventManager.OnSpellHit`; declarar una función ApplyEffects no sería válido.

La reducción de curación utiliza `StatsModifier.HealingReductionPercent=.5f`, integrado por el responsable de combate; pruebas reales verifican `TakeHeal` y regeneración. El reset de asistencia usa `ApiEventManager.OnAssist` y pasa con daño real previo de E y remate de otro campeón. R utiliza `ApplyKnockback` del motor para interrupción, inmunidad y atribución CC. Asistencias por CC sin daño, duración exacta de atribución de asistencia, inmunidad al desplazamiento, escudos de hechizo, terreno bloqueante del salto, composición de slows y efectos visuales necesitan cierre cruzado. El validador común rechaza los negativos probados de nivel0, aliado, nulo, rango, maná y stun; PreCast por sí solo no cancela un lanzamiento. Los efectos excluyen wards, pero su rechazo previo al coste necesita corregir la rama general de Minion en `SpellData.IsValidTarget`.

## Evidencia de pruebas

Arnés propio `tools/ChampionTests/adc/tristana/TristanaProbe.csproj`: servidor real mediante GameServerLauncher, mundo nuevo por proceso/caso, cultura invariante, avance simulado de25ms, JSON `checks` y `passed_all`, código distinto de0 ante fallo. Casos `q,w,e,r,passive,negative,reset,ranks,overlap,death,cc_overlap,ap`; cuatro campeones y AI pausada para aislar estímulos. Compilación Release coordinada con cero errores/advertencias. Barrido final: **12/12 casos, 130/130 comprobaciones aprobadas**, CharScript real cargado y cero errores log4net en cada proceso. Evidencias en `work/league-sandbox/adc-tests/tristana` del workspace projectless, incluido `summary.final.json`. Incluyen pasiva550/559/703, explosión por ataque real, Q5s y cinco rangos de velocidad, W al aterrizar, curación/regeneración50%, daño E por cinco rangos, AP E/R, reset W por baja/asistencia, multiinstancia, muerte, negativos y coexistencia de CC. Faltan todos los rangos de W/R en daño, asistencia sin daño, solapamiento de dos heridas sobre el mismo objetivo, inmunidades, terreno y batería cruzada.

SHA-256 del arnés final: `89F7FFC0509B57DAC0B7B34C5CE5850F4039BE1A1A60A03F340826A8BF4DA8A6`; GameServerLib probado en la regresión final: `D1E5240386C3D22DCD5E00BC7EE66DE362075496DDB60705F02750B9E00C9B16`; snapshot oficial: `2CF5FB6DAFC73BF4C5553836DB8421DBA32466C07F8B3433A9C8F10FD18CF6D8`.

Regresión final repetida tras integración del último motor: 12/12 procesos y 130/130 comprobaciones aprobadas, con cero errores log4net. La evidencia anterior del motor9C7FE2D6 se conserva en `adc-tests/snapshots/core-9c7fe2d6/tristana`; no se cambiaron scripts ni fixture para esta regresión.

