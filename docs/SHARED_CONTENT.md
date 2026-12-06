# Contenido compartido de 4.20: inventario y límites

El catálogo conserva **849 IDs locales de objetos y runas y 117 entradas de talentos**. No se reduce la tienda ni se elimina un ID para presentar una cobertura mayor. El inventario por ID, nombre, ruta, stats no nulas/mapeadas y estado del script está en `tools/SharedContentTests/shared-content-inventory.json`. Incluye IDs heredados que no figuran en el catálogo oficial 4.20.1, con estado de auditoría pendiente. Presencia de JSON no significa que una pasiva funcione; presencia de una clase tampoco demuestra corrección funcional.

La primera selección por flags dio 235 candidatos de objeto, pero **no era un catálogo histórico válido**: Data Dragon 4.20.1 conserva objetos retirados con `gold.purchasable=true`, y los JSON locales también mantienen `InStore=1`. La clave heredada `maps[1]` tampoco demuestra disponibilidad en el nuevo mapa 11. Tras aplicar las correcciones documentadas, el conjunto requerido provisional es **219 objetos, 296 runas oficiales, 57 maestrías y 12 invocadores CLASSIC**. Los 219 incluyen 20 transformaciones/objetos de runtime no comprables directamente; no se eliminan sólo por `InStore=false`.

Desde el esquema 4, `itemsAndRunes`, `talents` y `summoners` contienen ese alcance provisional. `excludedFromScope` y `allLocalEntries` conservan los demás IDs: 199 objetos, 135 runas y 60 entradas de talentos locales, además de Garrison de ODIN. `historicalScopeReview` mantiene **ocho sustituciones de jungla inferidas y tres adquisiciones SR inciertas**; excluirlas del denominador requerido no resuelve esas once dudas ni autoriza una afirmación de catálogo completo. `scopeDecision`, evidencia por ID, flags locales completos, `referenceDescription`/`requiredEffects` y `effectGap` permiten revisar las decisiones.

Las [notas oficiales de Riot 4.20 archivadas el 21 de noviembre de 2014](https://web.archive.org/web/20141121185809/http://na.leagueoflegends.com:80/en/news/game-updates/patch/patch-420-notes) se conservaron como HTML de 256284 bytes, SHA-256 `93223ce32f018a7f2ccadffb4eada5ace4d03f5f5c0af8a8f6ee615f45335471`, en `work/league-sandbox/shared-content/patch-4.20-official-20141121.html`. `scope-overrides-420.json` registra la política, sección y confianza de cada corrección:

* Retirados explícitos: Negatron 1057, Atma 3005, Executioner's Calling 3123 y Sword of the Divine 3131. Los elixires anteriores 2037/2039 quedan fuera por el reemplazo oficial de su familia por Iron/Ruin/Sorcery/Wrath.
* Jungla anterior reemplazada, con inferencia visible porque la nota no enumera sus IDs: 1080, 3106, 3154, 3160, 3205, 3206, 3207 y 3209. No se implementan como obligaciones del nuevo árbol Machete.
* Adquisición SR4.20 no confirmada: biscuit anterior 2009, Explorer's Ward 2050 y Poro-Snax 2052. Se conservan para revisión; no se toman sus defaults de mapa como prueba de pertenencia a SR.

Los flags de catálogo son evidencia y no criterio único. El guard de tienda `InStore=false` por sí solo tampoco bloquearía retirados cuyos datos aún dicen `1`; esa validación de compra debe integrar la política histórica de forma explícita.

La referencia oficial contiene 57 maestrías; las otras 60 entradas locales se conservan con `official420Reference=false`. La primera iteración encontró 31 clases y delegó las otras 26, enumeradas más abajo. El inventario se regenera contra el código actual y puede encontrar sus nuevas clases mientras se validan: son recuentos de presencia, sin equivalencia entre clase encontrada y cobertura funcional completa.

Las fuentes de contraste son los archivos oficiales de Riot Data Dragon [objetos](https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/item.json), [invocadores](https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/summoner.json), [maestrías](https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/mastery.json) y [runas](https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/rune.json). Sus valores/descripciones corresponden a 4.20.1; los datos locales mantienen su propia identidad/versionado. Las fuentes oficiales son el contraste numérico, no prueba de que el motor implemente todas las reglas descritas.

## Qué cambia esta fase

* Inventario: insertar antes de aplicar stats/activar scripts; una compra que no cabe no concede stats. La instalación de activos ya puede encontrar su propio slot. Quitar stacks resta sus stats; quitar una copia de un objeto mantiene su pasiva única hasta retirar la última. Una inicialización repetida de la misma página no duplica maestrías o runas.
* Invocadores: Clarity restaura mana a cada aliado una vez; Heal no cura enemigos ni duplica al caster, y escala por nivel del lanzador; Smite corrige el valor de nivel 12 a 720 y no daña campeones/wards; Ignite limita el daño a cinco ticks, incluso con updates grandes, y aplica/revierte la reducción de curación; Exhaust reduce también daño saliente no verdadero y retira su listener al expirar; Barrier crea un escudo de 115–455 durante dos segundos. Los invocadores implementados declaran que el CDR ordinario no reduce su cooldown.
* Stats de objetos: IE 3031 añade 0.5 al multiplicador crítico; Rabadon 3089 amplifica AP 30%; Last Whisper 3035/Void Staff 3135 penetran 35%; Sorcerer's Shoes 3020 y Haunting Guise 3136 añaden 15 de penetración mágica. Brutalizer 3134, Youmuu 3142, Kindlegem 3067, Codex 3108, Glacial Shroud 3024 e Ionian Boots 3158 conceden sus stats de CDR/penetración. Mercury 3111 añade 35% de tenacidad. Frozen Heart 3110, Athene 3174 y Morello 3165 reciben CDR, pero sus demás efectos siguen parciales.
* Doran 1054/1056: regen plana trasladada a stats por copia; el escudo añade reducción de daño de campeón en ataques/single-target etiquetados como tales, y el anillo restaura mana al matar según las copias, con máximo de mana. La exactitud de la reducción del escudo depende del etiquetado DamageSource de cada habilidad.
* Pociones 2003/2004: activación instalada al insertar, consumo del stack y regeneración durante 15 segundos. Un script antiguo retenido no vuelve a crear la poción si el objeto ya no existe. No se afirma que todos los elixires, biscochos, frascos y cargas funcionen.
* Runas: mapeo de regen, penetración, CDR, spell-vamp y energía; stats por nivel recalculadas linealmente con el nivel, incluyendo nivel uno, sin acumular el valor anterior. Se conserva el déficit de recursos. Se validan slots 1–30 y colores (9 red/9 yellow/9 blue/3 black); una quint en slot de mark se rechaza antes de aplicar stats. No se certifican límites de tier/cuenta y todos los IDs legacy permanecen auditables. La runa 5366 aporta `DeathTimeReduction=.05` por quint, acumulando .15 con tres; `Champion.Die` reduce el timer base y la duración notificada. El CDR importado invierte el signo negativo de `rPercentCooldownMod`, mientras `rPercentTimeDeadMod=.05` ya es una reducción positiva.
* Maestrías: corrección de Martial Mastery 4132 a 4 AD y Fleet of Foot 4312 a 0.5% por punto; Brute Force 4122 y Mental Force 4123 escalan linealmente. Se añaden Fury 4112, Sorcery 4113, Arcane Mastery 4133, Archmage 4143, Devastating Strikes 4152, Recovery 4212, Hardiness 4233, Resistance 4234, Swiftness 4242, Greed 4331, Vampirism 4333, Wealth 4342 y Expanded Mind 4343. El inventario identifica el resto de entradas que aún resuelven a `EmptyTalentScript`.

Las maestrías de la página normal incorporan Double-Edged Sword 4111, Butcher 4114, Feast 4124, Executioner 4134, Warlord 4142, Frenzy 4151, Arcane Blade 4154, Havoc 4162, Block 4211, Enchanted Armor 4213 y Unyielding 4221. Warlord y Enchanted Armor recalculan bonus después de retirar su contribución anterior para evitar feedback. Frenzy escucha daño crítico AA efectivamente aplicado (vida o escudo), usa un timer de simulación de 3 s y generación de renovación; no resta el `diff` crudo del evento de stats, que se publica cada 500 ms. Se retira al morir. Butcher depende del etiquetado single-target; no se certifica la clasificación de todos los kits ni el orden histórico de modificadores.

## Estados del inventario

| Estado | Significado |
|---|---|
| stats-data-only | El contraste disponible sólo exige stats que se leen de datos; necesita verificación funcional de compra/retiro |
| rune-data-mapped-unverified | Los campos no nulos reconocidos están mapeados; no certifica cada ID ni legalidad de página |
| rune-data-partial | Tiene campos no nulos aún no mapeados, enumerados por ID |
| ItemScriptEmpty-required-effect-gap | Se exige un efecto en la referencia y no hay pasiva que lo implemente |
| ItemScriptEmpty-effect-audit-needed | ID local sin contraste suficiente; no se presume funcional |
| missing-active | Descripción/UseEffect exige activo, pero falta binding/script funcional; SpellName solo no basta |
| script-partial | Se conoce un efecto faltante aunque exista clase |
| script-present-unverified | Clase encontrada; no equivale a validación completa |
| EmptyTalentScript-no-effect | El talento no tiene efecto de script implementado |

Para regenerar, descargar las cuatro referencias con nombres `item-4.20.1.json`, `summoner-4.20.1.json`, `mastery-4.20.1.json` y `rune-4.20.1.json` en un directorio de evidencia y ejecutar:

```powershell
./tools/SharedContentTests/Inventory-SharedContent.ps1 `
  -OutputPath ./tools/SharedContentTests/shared-content-inventory.json `
  -ReferenceDirectory C:\ruta\referencias
./tools/SharedContentTests/Export-ScopeGaps.ps1
```

Sin referencias, la herramienta conserva los IDs pero clasifica de forma más conservadora; no reconstruye a partir de textos descargados la mecánica de un efecto. El resultado es un inventario estático y está fechado para evitar confundirlo con una prueba de ejecución.

Un nombre `SpellName` no demuestra que exista un activo. Se requiere declaración oficial Active/Toggle/consumable o `UseEffect=1`; `BaseSpell`, nombres vacíos y `*DummySpell` son placeholders. Un hook pasivo como `Malady` en Nashor se clasifica como tal. Long Sword 1036 y Dagger 1042 son stats-only incluso si una fixture les asigna BaseSpell/DummySpell; Youmuu 3142 es un activo literal. `gapCategories` permite registrar activo y pasiva faltantes simultáneamente, como Sightstone 2049; `scriptMappedDataStats` evita declarar ausente un CDR que implementa el script del ID.

## Gaps abiertos para escenarios realistas

Las implementaciones y pruebas de Cleanse 1, Clairvoyance 2, Teleport 12 y las 26 maestrías delegadas se gestionan en sus harnesses propios; la presencia actual de sus clases no reemplaza esas pruebas. Garrison 17 sigue fuera del alcance CLASSIC. Faltan mejoras S5 de Smite/jungla y varias activas/pasivas (Spellblade/Sheen, BORK, Zhonya, auras, wards/trinkets, Tear, Guardian Angel, curación/drenaje y cargas). No están certificados todos los prerrequisitos/total de puntos. La reducción de muerte de 5366 ya está implementada y probada; las otras 295 runas tienen mapeo reconocido, lo que no certifica funcionalmente cada ID. Los campos legacy no mapeados siguen visibles fuera del alcance requerido.

Las **26 maestrías oficiales delegadas tras la primera iteración**, y sólo ellas, quedaron registradas en `tools/SharedContentTests/missing-official-masteries.json`. Esta es la lista histórica de delegación, no un nuevo recuento de ausencias después de escribir `RemainingMasteries420.cs`:

| ID | Maestría | Efecto pendiente |
|---|---|---|
| 4121 | Expose Weakness | Tras dañar con spell, +1% de daño de aliados al objetivo durante 3 s |
| 4131 | Spell Weaving | AA a campeón acumula +1% de daño de spells, máximo 3 |
| 4141 | Blade Weaving | Spell a campeón acumula +1% de daño de AA, máximo 3 |
| 4144 | Dangerous Game | Kill/assist recupera 5% de vida y mana faltantes |
| 4214 | Tough Skin | Reducir 1/2 daño de monstruos neutrales |
| 4224 | Bladed Armor | Al recibir AA de monstruo, sangrado físico de 1% de su vida actual por segundo |
| 4231 | Oppression | Recibir 3% menos daño de enemigos con movimiento impedido |
| 4241 | Perseverance | Regenerar 0.35/0.675/1% de vida faltante cada 5 s |
| 4243 | Reinforced Armor | Reducir 10% el daño total de críticos |
| 4244 | Evasive | Reducir 4% el daño mágico en área |
| 4251 | Second Wind | Bajo 25% HP: +10% autocuración, regen, lifesteal y spell-vamp |
| 4252 | Legendary Guardian | Armor/MR por cada campeón enemigo cercano, según rango |
| 4253 | Runic Blessing | Escudo inicial de 50 que se renueva al reaparecer |
| 4262 | Tenacious | Reducir duración de CC 15%, con combinación correcta de tenacidad |
| 4311 | Phasewalker | Recall 1 s más corto en SR |
| 4314 | Scout | +15% de alcance de lanzamiento de trinkets |
| 4322 | Summoner's Insight | Reducir cooldown de invocadores 4/7/10% |
| 4323 | Strength of Spirit | +1 HP/5 por cada 300 de mana máximo |
| 4324 | Alchemist | Duración de pociones/elixires +10% |
| 4332 | Runic Affinity | Duración de buffs de neutral/shrine/relic/quest +20% |
| 4334 | Culinary Master | Biscuits: +20 HP y +10 mana instantáneos al consumir |
| 4341 | Scavenger | +1 oro cuando un aliado mata un súbdito de línea cercano |
| 4344 | Inspiration | +5/10 XP cada 10 s cerca de aliado de mayor nivel |
| 4352 | Bandit | Melee +15 oro por kill/assist; ranged +3 por AA a campeón con CD de 5 s por blanco |
| 4353 | Intelligence | CDR 2/3.5/5% y reducción de cooldown de activos 4/7/10% |
| 4362 | Wanderer | +5% de movimiento fuera de combate |

El intercambio de slots de inventario aún necesita enlazar dueño y spells activos; la API actual de swap no recibe dueño. `ObjAIBase.SetSpell` puede reutilizar una instancia para dos objetos con el mismo activo. No se modifica esa clase compartida desde esta fase: esos casos requieren pruebas e integración del dueño del motor. Los efectos UNIQUE con el mismo nombre en IDs distintos, grupos de tenacidad y combinaciones especiales tampoco están certificados por la unicidad por ID de `ItemScripts`.

Los listeners directos y modificadores de items/maestrías persisten a través de la muerte por la vida del inventario/página. Cuando se implemente una pasiva como buff permanente hay que declarar `BuffScriptMetaData.PersistsThroughDeath=true`; el valor por defecto es false. Los buffs temporales de Ignite, Exhaust y pociones usan el comportamiento temporal normal.

## Pruebas funcionales

`tools/SharedContentTests` prepara un mundo nuevo con Ezreal/Ashe azules y Garen morado, páginas controladas, semilla 420 y puerto aislado 55147 por defecto. Comprueba runa por nivel, tres maestrías, reparto de Clarity/Heal, Exhaust y retirada de listener, ticks/reducción de Ignite, Barrier, Smite de nivel 12 y rechazo de daño a campeón, inventario lleno sin stats fantasma, retirada de stats, unicidad de IE, Rabadon y consumo de poción. Genera JSON con cada resultado y falla si alguno no cumple.

```powershell
dotnet build tools/SharedContentTests/SharedContentTests.csproj -c Release
dotnet tools/SharedContentTests/bin/Release/net6.0/SharedContentTests.dll `
  C:\ruta\perfil-effective.json C:\ruta\shared-results.json 55147
```

El probe invoca scripts/unidades/inventario directamente para aislar sus efectos. No acredita solicitudes de red, coste/cooldown de una solicitud inválida, selección de blancos completa, Teleport/Cleanse ni todo el catálogo. El perfil de entrada debe tener CONTENT_PATH absoluto; el probe registra sus propias páginas en el escenario construido. La compilación/ejecución se coordina con la ventana del build común para evitar pisar binarios compartidos.

Validación ejecutada: build Release `--no-dependencies --no-restore`, sin advertencias ni errores, y **33/33 comprobaciones aprobadas**, proceso con salida 0 y **cero errores de scripts** capturados mediante appender log4net. Se usó el motor común SHA-256 `D1E5240386C3D22DCD5E00BC7EE66DE362075496DDB60705F02750B9E00C9B16` y puerto 61000. Los resultados de aceptación están en `work/league-sandbox/shared-content/probe-results-acceptance.json` y `probe-acceptance.log`, con el perfil efectivo guardado en `probe-results-acceptance.json.profile.json` (SHA-256 `a27858eead25cf8ef1b8313842820b0b89043b2b2d39c2c1d59250f1530fb68d`). El resultado identifica también el hash del motor efectivamente cargado. La primera ejecución se conserva, con dos fallos del harness que repetían la expectativa de nivel 1 después de subir de nivel; la corrección quitó las comprobaciones duplicadas y no cambió el motor para satisfacerlas.

Revalidación con motor `8638D00D55E4093D20A09D181C25D92AFD23F20B0B490E755241038D7E0CE917`: **36/36 checks de shared content**, incluido activo literal Youmuu con AS aditiva y expiración, y Frenzy con críticos reales y 2990/3000 ms de `Game.Update`; **31/31 checks de Rune5366**, con páginas legales de 0/1/3 quints, muerte por daño, duraciones de paquete, respawn real, LevelUp, segunda muerte y normalización positiva del CDR de runas 5295/5296; ambos procesos salida 0 y cero errores de scripts. Se comprobó identidad de DLL común antes/después del build nodeps y en la copia usada. Evidencia: `shared-d2-results-02.json`/log y `rune5366-results-final.json`/`rune5366-final.log` en el mismo directorio de trabajo. A nivel 1, los timers observados fueron 7500/7125/6375 ms; a nivel 2, 10000/9500/8500 ms.

La clasificación estática aprobó **11/11 checks** en `classification-regression-final/results.json`: placeholders no activos, activo literal y callback, campo CDR cubierto por script, exclusiones históricas, conservación de IDs y un rótulo Active dentro de HTML `<passive>` que no se cuenta como pasiva adicional. Los harnesses hijos tienen proyectos separados; el proyecto padre compila sólo `Program.cs` explícitamente para no absorber sus top-level/obj.

El inventario actual identifica 168 IDs requeridos con categorías conocidas de carencia. Sus categorías se solapan (por ejemplo, activo y pasiva del mismo objeto); no se suman como si fueran IDs distintos. Los 219 requeridos siguen siendo un conjunto provisional y no una declaración de fidelidad completa. `scope-gaps.json` incluye por separado la revisión histórica de once IDs y las exclusiones confirmadas.

Estado de entrega de código: inventario regenerado y parseado; IDs únicos conservados y `git diff --check` limpio en este scope. La compilación y ejecución de este probe quedan pendientes de la ventana común autorizada; el documento no las presenta como aprobadas antes de producir su JSON de resultados.
