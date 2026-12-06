# Completitud de League Sandbox 4.20

> Auditoría histórica de la copia original, anterior a las reparaciones locales. Las cifras de 122 campeones/33 directorios y las carencias de la tabla describen esa línea base, no el estado actual de los quince campeones seleccionados. No son una meta de implementar los 122.

El trabajo local posterior implementa kits funcionales para Garen, Malphite, Darius, Amumu, Warwick, XinZhao, Annie, Brand, Veigar, Ezreal, Ashe, Tristana, Leona, Janna y Blitzcrank, con pruebas acotadas y límites históricos en `docs/champions/`. Las reparaciones locales posteriores cubren combate de objetivos y sus señales, IA/aggro, recompensas de Smite y alternativas de objetos terminados. Sus pruebas finales se ligan al runtime R5 y a Content; conservan los límites históricos documentados. El catálogo y las regresiones de componentes no acreditan por sí solos la preparación para entrenamiento: ese cierre requiere además el corpus integrado legal y su estado global independiente. Véase `docs/LOCAL_ENVIRONMENT_420.md`.

## Línea base original (conservada)

League Sandbox ofrece una base modificable para investigar agentes. No se ha identificado ningún campeón completo en esta copia. Los datos extraídos incluyen 122 campeones base; 33 tienen un directorio con código propio y todos presentan carencias. Las formas alternativas se excluyen del recuento. La finalidad es validar un entorno 4.20 con un plantel reducido y representativo para investigar aprendizaje competitivo. Los 122 campeones describen el inventario auditado, no una meta de implementación.

La revisión usa el servidor original en la revisión `b37c75483abf66048af7c914e7fab700efaa5e21`, con sus dos submódulos fijados por Git. Los cambios locales se limitan a la configuración base, herramientas de inventario y una prueba reproducible. La evaluación de campeones es estática; la ejecución cubre las reglas indicadas a continuación.

## Reglas activadas y comprobadas

La plantilla `GameServerConsole/Settings/GameInfo.json.template` usa el mapa 11 y activa maná, enfriamientos y súbditos; los comandos de trucos quedan desactivados. El mapa 11 corresponde a la Grieta renovada. Las configuraciones personales ya existentes deben conservar esos mismos valores si se desea aplicar estas reglas: la aplicación no sustituye automáticamente un archivo de configuración existente por su plantilla.

La compilación Release termina sin errores y las 22 pruebas heredadas pasan. Hay un aviso de despliegue de contenido en MSTest; dos pruebas heredadas de mecánicas tienen el cuerpo vacío y no acreditan fidelidad.

La prueba adicional `tools/GameplayProbe` utiliza la plantilla actual, un jugador Ezreal y pasos controlados de simulación, sin cliente gráfico. Pasa sus 14 comprobaciones:

- La Q de nivel 1 consume 28 de maná, de 310,6 a 282,6, y se rechaza con maná insuficiente.
- Entra en enfriamiento de 6 segundos, rechaza un relanzamiento y vuelve a estar disponible al avanzar el tiempo.
- Antes de los 90 segundos no hay súbditos de línea. A los 95 segundos hay 36, seis por línea y equipo. Los 36 cambian de posición al avanzar otro segundo.

El servidor inicializa una interfaz de red local. Los valores observados se contrastan con los datos del propio paquete; su fidelidad histórica a 4.20 necesita una referencia independiente. Estos resultados no validan el daño de Q, las otras habilidades de Ezreal, el combate de los súbditos ni una partida completa. No se ha medido determinismo ni rendimiento representativo de 5v5.

## Criterio para considerar completo un campeón

La presencia de un archivo o de una clase no equivale a una habilidad funcional. Un campeón se considerará completo para esta versión cuando tenga pasiva y Q/W/E/R operativas, ataques y recurso correctos, efectos asociados, mejoras por nivel, muerte y reaparición, e interacciones de control, visión y objetos cubiertas por pruebas. También debe funcionar con otros campeones y sin depender de temporizadores externos o estado global accidental.

Las pruebas deben contrastar resultados esperados de 4.20: daño, curación, duraciones, costes, escalados, objetivos válidos y cancelaciones. No se asigna un porcentaje de completitud a partir del número de archivos.

## Cobertura de los campeones con código propio

La columna de clases contiene únicamente coincidencias con los nombres principales `Spell1` a `Spell4` de los datos. Indica presencia de código, no éxito de la habilidad. Un guion significa que no se localizó esa clase principal. Las pasivas y habilidades auxiliares se revisan aparte en las fichas de evidencia. Los 33 campeones de la tabla son parciales.

| Campeón | Clases principales localizadas | Carencia concreta |
| --- | --- | --- |
| Aatrox | R | Faltan Q/W/E y no se localiza la pasiva. [código](https://github.com/LeagueSandbox/LeagueSandbox-Default/blob/a81a28558ea0aa4c543ae819f7ad3c4911a8bfe8/Stats/Aatrox/Aatrox.json#L83) |
| Akali | Q, W, E, R | W marca invisibilidad pendiente; el daño de R no se conecta al evento actual. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Characters/Akali/W.cs#L26) |
| Anivia | R | Faltan Q/W/E y no se localiza renacimiento. [código](https://github.com/LeagueSandbox/LeagueSandbox-Default/blob/a81a28558ea0aa4c543ae819f7ad3c4911a8bfe8/Stats/Anivia/Anivia.json#L57) |
| Annie | Q, W, E, R | La pasiva y su aturdimiento están pendientes; Tibbers necesita validación. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Characters/Annie/R.cs#L45) |
| Blitzcrank | Q, W | Faltan E/R y no se localiza la barrera de maná. [código](https://github.com/LeagueSandbox/LeagueSandbox-Default/blob/a81a28558ea0aa4c543ae819f7ad3c4911a8bfe8/Stats/Blitzcrank/Blitzcrank.json#L67) |
| Caitlyn | Q, E, R | Falta W; el proyectil y el impacto de R no están conectados. [código](https://github.com/LeagueSandbox/LeagueSandbox-Default/blob/a81a28558ea0aa4c543ae819f7ad3c4911a8bfe8/Stats/Caitlyn/Caitlyn.json#L60) |
| Corki | R | Faltan Q/W/E y no se localiza la pasiva. [código](https://github.com/LeagueSandbox/LeagueSandbox-Default/blob/a81a28558ea0aa4c543ae819f7ad3c4911a8bfe8/Stats/Corki/Corki.json#L73) |
| Diana | — | CharScript con animaciones, sin clases Q/W/E/R ni efecto completo de pasiva. [código](https://github.com/LeagueSandbox/LeagueSandbox-Default/blob/a81a28558ea0aa4c543ae819f7ad3c4911a8bfe8/Stats/Diana/Diana.json#L71) |
| Evelynn | — | Sin clases Q/W/E/R; el callback de daño de su CharScript está vacío. [código](https://github.com/LeagueSandbox/LeagueSandbox-Default/blob/a81a28558ea0aa4c543ae819f7ad3c4911a8bfe8/Stats/Evelynn/Evelynn.json#L60) |
| Ezreal | Q, W, E, R | Pasiva vacía; W tiene el proyectil comentado e impacto sin conectar. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Characters/Ezreal/CharScriptEzreal.cs#L5) |
| Gangplank | Q, W, E | Falta R; Q no conecta su impacto y W no muestra limpieza de controles. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Characters/Gangplank/Q.cs#L19) |
| Garen | E, R | Faltan Q/W; R no registra su callback de daño mediante TriggersSpellCasts. [código](https://github.com/LeagueSandbox/LeagueSandbox-Default/blob/a81a28558ea0aa4c543ae819f7ad3c4911a8bfe8/Stats/Garen/Garen.json#L65) |
| Graves | E | Solo E localizada; faltan Q/W/R y no se localiza la pasiva. [código](https://github.com/LeagueSandbox/LeagueSandbox-Default/blob/a81a28558ea0aa4c543ae819f7ad3c4911a8bfe8/Stats/Graves/Graves.json#L67) |
| Kalista | — | Pasiva parcial, sin clases principales de Q/W/E/R. [código](https://github.com/LeagueSandbox/LeagueSandbox-Default/blob/a81a28558ea0aa4c543ae819f7ad3c4911a8bfe8/Stats/Kalista/Kalista.json#L64) |
| Karthus | Q | R.cs declara FallenOne, pero los datos piden KarthusFallenOne; faltan W/E. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Characters/Karthus/Q.cs#L37) |
| Kassadin | Q | Solo Q localizada, con proyectil comentado e impacto sin conectar. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Characters/Kassadin/Q.cs#L26) |
| LeeSin | Q | Q parcial; faltan W/E/R y no se localiza la pasiva. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Characters/LeeSin/Q.cs#L16) |
| Leona | Q | Solo Q localizada; no se observa aturdimiento en la ruta del ataque potenciado. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Characters/Leona/Q.cs#L30) |
| Lucian | Q, W, E | Falta R; W tiene la creación del proyectil comentada. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Characters/Lucian/W.cs#L27) |
| Lulu | W, R | Faltan Q/E; W contra enemigos tiene el proyectil comentado. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Characters/Lulu/W.cs#L29) |
| Lux | R | Solo R localizada; su visión figura como pendiente. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Characters/Lux/R.cs#L54) |
| MasterYi | W, R | Faltan Q/E; la inmunidad de R a ralentizaciones está pendiente. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Buffs/MasterYi/Highlander.cs#L31) |
| Mordekaiser | R | Solo R localizada; faltan Q/W/E. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Characters/Mordekaiser/R.cs#L14) |
| Nasus | — | Solo código de ataques básicos; sin clases Q/W/E/R localizadas. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Characters/Nasus/BasicAttack.cs#L11) |
| Nidalee | Q | Solo Q localizada y con proyectil comentado; ambas formas necesitan cobertura. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Characters/Nidalee/Q.cs#L36) |
| Olaf | — | Q.cs implementa OlafAxeThrow, una extra; falta la principal OlafAxeThrowCast. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Characters/Olaf/Q.cs#L39) |
| Shaco | W | Solo W localizada; miedo, invisibilidad y daño figuran como provisionales. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Characters/Shaco/W.cs#L30) |
| Sion | W | W solo acumula vida por bajas; sin escudo/detonación; Q/E/R ausentes. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Characters/Sion/W.cs#L22) |
| Sivir | W | Solo W localizada; su tratamiento del enfriamiento está pendiente. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Characters/Sivir/W.cs#L23) |
| Taric | Q, W, E, R | E tiene proyectil comentado e impacto sin conectar; W puede cortar su bucle. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Characters/Taric/E.cs#L29) |
| Teemo | Q | Solo Q localizada; su proyectil y su impacto no están conectados. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Characters/Teemo/Q.cs#L22) |
| Yasuo | Q, E | Q tiene proyectiles/láseres comentados; faltan W/R; E guarda estado estático. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Characters/Yasuo/Q1.cs#L55) |
| Zed | W | Solo W localizada; la réplica de Q/E por la sombra no está conectada. [código](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/Content/LeagueSandbox-Scripts/Buffs/Zed/ZedWHandler.cs#L59) |

Akali, Annie, Ezreal y Taric tienen clases para Q/W/E/R, pero sus carencias impiden tratarlos como completos. Este dato no establece un orden fiable de cercanía a la completitud.

## Campeones sin directorio de implementación propio

Los siguientes 89 campeones tienen datos, pero no directorio de implementación propio. El inventario tampoco localiza sus clases principales Q/W/E/R en otros directorios del paquete. No deben confundirse los datos numéricos y nombres de hechizos con sus efectos ejecutables.

Ahri, Alistar, Amumu, Ashe, Azir, Brand, Braum, Cassiopeia, Chogath, Darius, Draven, DrMundo, Elise, FiddleSticks, Fiora, Fizz, Galio, Gnar, Gragas, Hecarim, Heimerdinger, Irelia, Janna, JarvanIV, Jax, Jayce, Jinx, Karma, Katarina, Kayle, Kennen, Khazix, KogMaw, Leblanc, Lissandra, Malphite, Malzahar, Maokai, MissFortune, MonkeyKing, Morgana, Nami, Nautilus, Nocturne, Nunu, Orianna, Pantheon, Poppy, Quinn, Rammus, Renekton, Rengar, Riven, Rumble, Ryze, Sejuani, Shen, Shyvana, Singed, Skarner, Sona, Soraka, Swain, Syndra, Talon, Thresh, Tristana, Trundle, Tryndamere, TwistedFate, Twitch, Udyr, Urgot, Varus, Vayne, Veigar, Velkoz, Vi, Viktor, Vladimir, Volibear, Warwick, Xerath, XinZhao, Yorick, Zac, Ziggs, Zilean, Zyra.

## Problemas comunes que afectan a la completitud

| Sistema | Evidencia del código | Trabajo necesario |
| --- | --- | --- |
| Enlace de habilidades | El motor busca clases por nombre exacto y usa una implementación vacía si faltan. Los métodos antiguos `ApplyEffects` de algunos scripts no se conectan automáticamente a `OnSpellHit`. | Migrar cada habilidad al contrato actual y comprobar que sus eventos se ejecutan. |
| Economía y tienda | La ruta de compra revisada no comprueba cercanía a tienda. Las asistencias de campeón están pendientes. El reparto local de oro de torres parece incluir defensores en el divisor. | Probar compras legales, oro, bajas y asistencias; reparar las reglas con casos reproducibles. |
| Objetos y maestrías | Hay seis archivos de scripts de maestrías y once de efectos de objetos; los numerosos JSON incluyen runas y datos auxiliares. Los objetos de estadísticas simples pueden funcionar mediante datos sin un script específico. Las maestrías ausentes usan un script vacío. | Inventariar efectos por identificador y versión. Probar estadísticas, pasivas, activas, acumulaciones y límites. |
| Jungla y objetivos | Hay campamentos, dragón y Barón. El script de Barón marca efectos propios pendientes. | Probar aparición, combate, reinicio de campamentos, reaparición, recompensas y buffs. |
| Visión y controles | Existe cálculo por equipo y lógica de arbustos; otra ruta marca arbustos pendientes. Varias habilidades omiten sigilo o inmunidades. | Pruebas de terreno, arbustos, centinelas, revelado, invisibilidad y cada control. |
| Mejoras de habilidades | El código resta puntos antes de una ruta que puede rechazar la mejora por nivel insuficiente. | Reproducir el caso y asegurar que un intento inválido conserva el punto. |
| Cargas y canalizaciones | El manejador de actualización de carga está pendiente. | Completar el protocolo y probar carga, cancelación, interrupción y resolución. |
| Tiempo y aislamiento | Hay APIs estáticas de partida y temporizadores de tiempo real en scripts. Yasuo E tiene un objetivo estático. | Sustituir estado compartido indebido y temporizadores externos; aislar procesos hasta validar varias partidas por proceso. |
| Partida completa | Hay estructuras, inhibidores y final por nexo; todavía no se ha validado el ciclo completo. | Probar progresión, objetivos, victoria, derrota, reinicio y partidas prolongadas 5v5. |

Los fallos de compra, reparto de oro y puntos de habilidad proceden de inspección estática; deben reproducirse antes de modificar el comportamiento. Las referencias concretas se indican a continuación.

- Economía: `GameServerLib/Inventory/Shop.cs:35`, `GameServerLib/GameObjects/AttackableUnits/AI/Champion.cs:451` y `GameServerLib/GameObjects/AttackableUnits/AI/LaneTurret.cs:44`.
- Objetos y maestrías: `GameServerLib/GameObjects/Talent.cs:21`; modificadores de runas en `GameServerLib/GameObjects/AttackableUnits/AI/Champion.cs:105`.
- Objetivos: `Content/LeagueSandbox-Scripts/Characters/SRU_Baron/CharScriptSRU_Baron.cs:19` y `Content/LeagueSandbox-Scripts/Maps/Map11/NeutralMinionSpawn.cs:64`.
- Visión: `GameServerLib/ObjectManager.cs:284` y `GameServerLib/Content/Navigation/NavigationGrid.cs:540,668`.
- Mejoras y cargas: `GameServerLib/GameObjects/AttackableUnits/AI/Champion.cs:199`, `GameServerLib/GameObjects/AttackableUnits/AI/ObjAIBase.cs:738` y `GameServerLib/Packets/PacketHandlers/HandleSpellChargeUpdateReq.cs:17`.
- Tiempo: `GameServerLib/Game.cs:310,499`, `GameServerLib/API/ApiEventManager.cs:71` y `Content/LeagueSandbox-Scripts/Characters/Yasuo/E.cs:18`.

## Cómo alcanzar la mayor completitud posible

1. **Fijar la referencia 4.20.** Mantener un catálogo de reglas, habilidades y datos de esa versión. Los cambios actuales de League requerirán otra validación; no se mezclan mecánicas de distintas épocas como si fueran equivalentes.
2. **Comparar contenido reutilizable.** Evaluar Chronobreak y Jorge con las mismas pruebas de recursos, enfriamientos, oleadas y las habilidades de los campeones candidatos al plantel reducido. Importar contenido o elegir base solo después de comprobar compatibilidad, fidelidad y condiciones de reutilización.
3. **Reparar primero las reglas compartidas.** Resolver eventos de impacto, selección de objetivos, daño, controles, tienda, experiencia y oro. Una corrección común puede beneficiar a muchos campeones; completar archivos aislados sobre una base inconsistente daría una falsa sensación de avance.
4. **Cerrar los kits seleccionados.** Elegir quince campeones, tres por rol con estilos distintos. Completar primero diez, dos por rol, con pasiva y todas sus habilidades e interacciones 5v5 sin duplicados. Incorporar después el tercero de cada rol y repetir las regresiones. Elegir dos de tres por rol, variar rivales, composiciones, lados y compañeros y reservar combinaciones para evaluación fuera del entrenamiento correspondiente. La generalización a campeones no entrenados y parches requiere pruebas separadas.
5. **Completar objetos, visión, jungla y macro.** Cruzar las pruebas de cada campeón con los sistemas comunes; después probar partidas completas y escenarios de objetivos, oleadas, asedios y remontadas.
6. **Ampliar los experimentos y mantener regresiones.** Cada mecánica incorporada añade una prueba funcional y actualiza la matriz del plantel seleccionado. Aumentar la variedad de escenarios y medir tiempo simulado por segundo, memoria y coste de observación/acción para preparar el entrenamiento local.

El criterio de avance es el comportamiento observado frente a casos esperados. El alcance elegido necesita un catálogo finito de mecánicas y una batería de regresión. La ampliación prevista de diez a quince forma parte del plan; no hay una meta de implementar todos los campeones. Esa frase correspondía al plan previo a la autorización de las reparaciones locales; la ejecución posterior y sus resultados se documentan aparte.

## Referencias y herramientas

- [Servidor original](https://github.com/LeagueSandbox/GameServer), revisión `b37c75483abf66048af7c914e7fab700efaa5e21`.
- [Interfaz de habilidades](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/GameServerLib/Scripting/CSharp/Interfaces/ISpellScript.cs) y [cargador y eventos](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/GameServerLib/GameObjects/Spell/Spell.cs#L141).
- [Compra de objetos](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/GameServerLib/Inventory/Shop.cs#L35), [asistencias](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/GameServerLib/GameObjects/AttackableUnits/AI/Champion.cs#L451), [oro de torres](https://github.com/LeagueSandbox/GameServer/blob/b37c75483abf66048af7c914e7fab700efaa5e21/GameServerLib/GameObjects/AttackableUnits/AI/LaneTurret.cs#L44).
- [Chronobreak](https://github.com/Shadoukita/Chronobreak) contiene un paquete de scripts más amplio que merece comparación. La presencia de más carpetas no acredita más campeones funcionales. [AhriSeduce](https://github.com/Shadoukita/Chronobreak/blob/main/Content/CBProject-Converted/Spells/AhriSeduce.cs) muestra código de lanzamiento e impacto; su equivalencia a 4.20 queda pendiente de prueba.
- [PyLoL](https://github.com/MiscellaneousStuff/pylol) aporta un precedente de observaciones, acciones y reinicio para dos jugadores. El entorno revisado termina al morir alguien y no acredita una partida 5v5 completa.

En el repositorio, `docs/audit/champion-coverage.json` contiene el inventario de los 122 campeones; `docs/audit/champion-reviews.json` conserva las 33 fichas manuales y `docs/audit/gameplay-probe-result.json` contiene las 14 comprobaciones de ejecución.

Para regenerar el inventario desde la raíz del repositorio, con PowerShell 7:

```powershell
./tools/Audit-ChampionCoverage.ps1 -OutputPath ./docs/audit/champion-coverage.json
```

La prueba funcional requiere un SDK .NET 6 y las dependencias restauradas. Desde la raíz del repositorio:

```powershell
./tools/GameplayProbe/Run-Probe.ps1
```

El parámetro `-DotnetPath` permite utilizar el SDK portátil ya descargado para este ordenador. `-ResultsDirectory` controla dónde se guardan el perfil resuelto y los resultados. La prueba está diseñada para un solo Ezreal en el mapa 11; no es una prueba genérica de todos los campeones.

Los cambios de la plantilla afectan al valor predeterminado al compilar. Para partidas ya configuradas se deben activar las tres opciones y seleccionar el mapa en su propio `GameInfo.json`. La configuración de juego modificada es la plantilla de esta copia. No se han utilizado recursos de nube.