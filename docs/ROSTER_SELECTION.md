# Selección del plantel 4.20

Inspección de código del 19 de noviembre de 2026. Alcance: quince campeones sin duplicados, primero diez. La selección mide coste de completar y diversidad de mecánicas; no certifica kits ni partidas completas.

| Rol | Primeros diez | Tercero |
| --- | --- | --- |
| Top | Garen, Malphite | Darius |
| Jungla | Amumu, Warwick anterior al rediseño | Xin Zhao |
| Medio | Annie, Brand | Veigar anterior al rediseño |
| Tirador | Ezreal, Ashe con Frost Shot | Tristana con Detonating Shot |
| Apoyo | Leona, Janna | Blitzcrank |

## Donantes y evidencia

Jorge: revisión `74f9720dd1873385ecf3cf56cfaedad516b180f7`, prefijo `Content/LeagueSandbox-Scripts`. Chronobreak: `6dcac298fb641547f69d4a9d8c5160165484e7a2`, prefijo `Content/CBProject-Converted`. Los clones de investigación están en `C:/Users/Rafa Pradillo/Documents/Codex/2026-11-19/una/work/league-sandbox/research`.

| Campeón | Lógica examinada | Carencias del donante |
| --- | --- | --- |
| Garen | Jorge `Characters/Garen/*.cs`, `Buffs/Garen/*.cs`: ataque Q, ticks E, defensa W y ejecución R | Pasiva con reloj real; E con azar sin semilla y selección defectuosa; estado estático del ataque Q; constantes de pasiva posteriores. |
| Malphite | Chronobreak `Spells/SeismicShard.cs`, `Obduracy.cs`, `Landslide.cs`, `UFSlash.cs`, `MalphiteShieldEffect.cs`, `Characters/Malphite/Scripts/CharScriptMalphite.cs` | Escudo mezcla 8/10 s; E usa 50 % armadura y 4 s; R necesita lanzamiento por el aire correcto. Jorge carece de robo de velocidad, slow de AS y escudo. |
| Darius | Jorge `Characters/Darius/*.cs`, `Buffs/Darius/Counter.cs`: sangrado mágico antiguo, ataque W, cono de atracción y R con relanzamiento | Q añade dos sangrados exteriores; sangrado al lanzamiento; pasiva de penetración sin llamada; W ignora reducción por sangrado. |
| Amumu | Jorge `Characters/Amumu/*.cs`, `Buffs/Amumu/*.cs`: proyectil, dash, aura, E y R | E asigna daño negativo; W separa cadencias de daño/maná; debuff R restaura flags sin composición; constantes incorrectas. |
| Warwick | Jorge `Characters/Warwick/*.cs`, `Buffs/Warwick/*.cs`; Chronobreak `HungeringStrike`, `HuntersCall`, `InfiniteDuress*`, `EternalThirst`, `BloodScent*` | Pasiva al lanzamiento; Q combina base y porcentaje incorrectamente; E detecta unidades no campeones; R libera flags tras primer tick. Es el kit antiguo real. |
| Xin Zhao | Jorge `Characters/XinZhao/*.cs`, `Buffs/XinZhao/*.cs` | W cura al lanzamiento; Q necesita resets; R omite vida actual y resistencias. Chronobreak `XenZhaoParry.cs` tiene el cuerpo principal comentado. |
| Annie | Jorge `Characters/Annie/*.cs`, buffs de Tibbers; Chronobreak `Pyromania*` | Pasiva ausente; Q sin devolución; E escala con nivel de campeón; revisar Tibbers y valores históricos de Pyromania. |
| Brand | Jorge `Characters/Brand/*.cs`, `Buffs/Brand/BrandPassive.cs`; Chronobreak `Brand*` | Pasiva verdadera; R fija 150 y accede a lista vacía, rebotes sin estado acotado; W necesita explosión única retrasada. |
| Veigar | Chronobreak `VeigarBalefulStrike`, `VeigarDarkMatter`, `VeigarEventHorizon*`, `VeigarPrimordialBurst`, `VeigarEquilibrium` | Port completo; propiedad de crédito AP y listeners; cruce del borde de jaula; cooldown R declara cinco rangos impropios. Tiene Q dirigida antigua. |
| Ezreal | Jorge `Characters/Ezreal/*.cs`; Chronobreak `Ezreal*` | W no crea proyectil; pasiva Q comentada; revisar E y R. La escena anterior de W no mostró proyectil ni daño. |
| Ashe | Jorge `Characters/Ashe/*.cs`; Chronobreak `EnchantedCrystalArrow.cs` | Pasiva ausente; R usa AD, stun fijo y no explosión; revisar W múltiple impacto, visión E y oro. Q sí es Frost Shot alternable. |
| Tristana | Jorge `Characters/Tristana/*.cs`; Chronobreak `DetonatingShot.cs` | Heridas graves ausentes; W no reinicia por asistencias; alcance 7,5 frente a 9 en donantes. E sí es el DoT antiguo, no una carga moderna. |
| Leona | Chronobreak `LeonaShieldOfDaybreak*`, `LeonaSolarBarrier*`, `LeonaZenithBlade*`, `LeonaSolarFlare*`, `LeonaSunlight*` | Adaptar API, último campeón en E, escalados defensivos, autoría de pasiva y valores históricos. Jorge solo tiene Q. |
| Janna | Chronobreak `HowlingGale*`, `SowTheWind`, `EyeOfTheStorm`, `ReapTheWhirlwind` | Requiere carga/recast/canales; R antigua de 4 s frente a 3 s de datos 4.20; quitar AD al romper escudo. |
| Blitzcrank | Jorge `Characters/Blitzcrank/*.cs`; Chronobreak `RocketGrab*`, `PowerFist*`, `StaticField` | Escudo y callback E comentados; R sin silencio/rayos en Jorge; no introducir slow W posterior. |

Primera integración: Garen y Ezreal, aprovechando las escenas existentes para ataques, mitigación, ticks y proyectiles. Después Amumu y Brand para desplazamiento, CC, aura y rebotes. Annie exige aceptación de Tibbers; Warwick y Janna exigen canales.

## API, fidelidad y procedencia

Jorge comparte el contrato de listeners de la base, pero un método llamado `ApplyEffects` no se registra solo. Chronobreak usa `ScriptsCore` y `CSpellScript`; sus scripts convertidos sí están en la solución y el motor llama a `TargetExecute` y `SelfExecute`. Su adaptación a esta base es explícita, no basta copiar nombres o archivos.

La fuente local fijada es `Content/LeagueSandbox-Default`. Data Dragon 4.20.1 sirve de contraste puntual. Por ejemplo, Garen declara pasiva de 10 s y 0,4 % HP/s, Malphite Q 70/120/170/220/270 y 4 s, y Darius conserva Q instantánea, sangrado y R dirigida. Los datos no describen todas las interacciones.

Jorge contiene `GameServerLib/LICENSE` GPL-3.0-or-later y `LeaguePackets/LICENSE` Apache-2.0; no se localizó licencia raíz ni independiente de scripts. Chronobreak contiene licencia raíz AGPL v3, GameServerLib GPL-3.0-or-later, LeaguePackets Apache-2.0 y LENet MIT. Registrar avisos y archivos adaptados por campeón, sin atribuir a estas licencias permisos sobre contenido de Riot.

Se descartan para este primer plantel Sion antiguo incompatible con 4.20, Nasus con namespace/buff Q roto y R sin aura, y Alistar cuyo E de Jorge copia daño de Akali. Caitlyn presenta más trabajo desconectado que Tristana; Rammus y Nunu requieren más integración específica. No se busca completar los 122 campeones.
