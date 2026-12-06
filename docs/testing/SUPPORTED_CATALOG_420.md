# Catálogo explícito 4.20: revisión 2 aceptada

`tools/SharedContentTests/supported-catalog-420.json` conserva **74 IDs**, versión `league-sandbox-4.20-supported-items/v1`, revisión **2**, SHA-256 `a63f985f860cd50f6e4068ca5c4e2d57a745fe14e66906d8d86400aeee19e59d`. Motor `3ae91aec584b9572aeae43bfc5fc8de091c05a6253afd9cb8dc8ac012b9711ab`; Content `ede06674083d8b4d2f62fae9977175a98b71a3050960ed02e1153d281a3ec101` (**6.304 archivos**). La identidad y las pruebas actuales están en `work/league-sandbox/critical/final-r5` fuera del repositorio.

La aceptación define compras permitidas y efectos revisados. `validation.full5v5Ready=false` conserva el alcance de evidencia de familias de objetos: no es un dictamen global del entorno. La preparación acotada para partidas completas se decide por separado y debe enlazar el corpus integrado con estos mismos hashes de catálogo, motor, Content y worker. Los recuentos siguientes no sustituyen ese criterio.

## Evidencia final por familia

| Familia | IDs admitidos | Comprobaciones observadas |
| --- | ---: | ---: |
| Base: estadísticas, precios, pociones y activos | 41 | 324 |
| Wards y trinkets | 11 | 207 |
| Machete/Stalker y tres encantamientos | 5 | 429 |
| Economía de apoyo y Talisman | 7 | 113, incluidas 25 diagnósticas de pasivas excluidas |
| Phantom Dancer/Sheen y Q de Ezreal | 2 | 47 |
| Frozen Heart | 1 | 26 |
| Siete alternativas estratégicas terminadas | 7 | 285 de alcance admitido; otras 6 diagnósticas de Bloodthirster excluido |

Las 31 comprobaciones diagnósticas mencionadas no admiten Face of the Mountain 3401, Frost Queen’s Claim 3092 ni Bloodthirster 3072. Las rutas y SHA de cada resultado real se conservan en las aceptaciones; los siete IDs nuevos incluyen además fuentes primarias fijadas y comprobaciones aprobadas nombradas por ID en `itemProofs`. El generador comprueba cada vínculo y rechaza resultados vacíos/fallidos, otro motor o Content, fuentes alteradas y pruebas incompletas.

| ID | Objeto | Comportamiento cubierto por pruebas nombradas |
| ---: | --- | --- |
| 3078 | Trinity Force | Spellblade terminado, prioridad/enfriamiento compartidos, Q de Ezreal, R física de Warwick y Rage melee/ranged. |
| 3153 | Blade of the Ruined King | Daño por salud actual, límite contra súbditos, robo de vida, drenaje y robo de velocidad activos; cinco impactos de R de Warwick. |
| 3143 | Randuin’s Omen | HP/armadura, Cold Steel, combinación multiplicativa con Frozen Heart, cadencia de ataques real y ralentización activa. |
| 3065 | Spirit Visage | HP/MR/regeneración base/CDR ordinario; amplificación nativa de autocuración, regeneración, robo de vida y vampirismo; retirada y duplicados. |
| 3157 | Zhonya’s Hourglass | AP/armadura, estasis que bloquea daño/objetivos/acciones, recuperación y enfriamiento activo único. |
| 3190 | Locket of the Iron Solari | HP/MR/CDR, aura Legion única, escudos reales de aliados con absorción de daño y limpieza de ciclo de vida. |
| 3165 | Morellonomicon | AP/regeneración de maná/CDR ordinario, umbral de Q de Annie y Grievous Wounds del 50% durante cuatro segundos; interacción nativa con Visage. |

Las expectativas proceden de las copias independientes en `tools/StrategicItemTests/*/sources`, no de leer los valores implementados como resultado esperado. Conservan límites explícitos: duración de Cold Steel por continuidad de Data Dragon anterior; radio/nivel del escudo de Locket sin corroboración primaria completa del servidor 4.20; retención de cooldown al vender/recomprar sin certificación histórica general. La aceptación es acotada y no afirma equivalencia universal con Riot.

## Construcciones y alternativas reales

El plan `tools/SharedContentTests/supported-builds-420-v2.json` fija diez roles para quince campeones, seis objetos terminados más un trinket, presupuestos oficiales y alternativas tácticas. Mantiene una selección finita; no prescribe un metajuego óptimo ni cubre los 219 objetos de la auditoría histórica.

| Rol / campeones | Inventario final primario (IDs) | Alternativa táctica |
| --- | --- | --- |
| TOP_BRUISER / Garen, Darius | 3111, 3142, 3035, 3153, 3143, 3065 | anti-magic: 3111, 3142, 3035, 3153, 3065, 3190 |
| TOP_TANK / Malphite | 3111, 3110, 3143, 3065, 3190, 3157 | armor-pressure: 3111, 3110, 3143, 3065, 3190, 3089 |
| JUNGLE_TANK / Amumu | 3709, 3111, 3110, 3143, 3065, 3190 | stasis-engage: 3709, 3111, 3110, 3157, 3065, 3190 |
| JUNGLE_ONHIT / Warwick | 3710, 3006, 3153, 3078, 3143, 3065 | magic-pressure: 3710, 3111, 3153, 3078, 3065, 3190 |
| JUNGLE_FIGHTER / XinZhao | 3707, 3111, 3153, 3078, 3143, 3065 | physical-pressure: 3707, 3111, 3153, 3078, 3143, 3110 |
| MID_MAGE / Annie, Brand, Veigar | 3020, 3089, 3135, 3165, 3157, 3065 | physical-pressure: 3020, 3089, 3135, 3165, 3157, 3110; team-shield: 3020, 3089, 3135, 3165, 3157, 3190 |
| ADC_CRIT / Ashe, Tristana | 3006, 3031, 3046, 3035, 3153, 3143 | magic-pressure: 3006, 3031, 3046, 3035, 3153, 3065 |
| ADC_CASTER / Ezreal | 3158, 3078, 3035, 3153, 3142, 3065 | physical-pressure: 3158, 3078, 3035, 3153, 3142, 3143 |
| SUPPORT_FRONTLINE / Leona, Blitzcrank | 3111, 2045, 3190, 3110, 3143, 3065 | stasis-engage: 3111, 2045, 3190, 3110, 3157, 3065 |
| SUPPORT_ENCHANTER / Janna | 3069, 3158, 2045, 3190, 3065, 3157 | physical-pressure: 3069, 3158, 2045, 3190, 3143, 3110 |

Los inicios cuestan como máximo 475 oro. Ezreal tiene Trinity/BotRK; tiradores y luchadores tienen sustain terminado; tanques disponen de HP/armadura y MR; magos incorporan Morello/estasis y los apoyos una respuesta de escudo de aliados. El apoyo frontal vende Targon antes de completar sus seis espacios; su activo final Face permanece excluido.

`CatalogBuilds` pasó **522 comprobaciones** sobre tres perfiles: los quince campeones en ambos lados. Usó la tienda real para inicio, final y alternativas, precios oficiales, ventas, trinkets separados, segundo par de botas con un espacio libre, Smite y grupos exclusivos de jungla/economía de apoyo. Oro y nivel finales son preparación diagnóstica declarada: no prueban que se ganaran legalmente en una partida. `validation.buildEvidence` fija el resultado y el hash del plan; el generador exige sus comprobaciones nombradas, no sólo que los IDs quepan en la lista.

## Identidad y entrega

Cada batería conserva un comando realmente ejecutado, resultados nuevos y Content antes/después. El lanzador y el worker directo rechazan una revisión 2 con otro motor o Content antes de inicializar `Game`; los trece controles de contrato pasaron en el worker R5. El arranque real con diez actores y el catálogo exacto también pasó, propagando un límite seleccionado de 4.200.000 ms hasta `Ready`. El lanzador recomendado usa 3.600.000 ms por defecto y permite `-EpisodeMaxMs`; un corte temporal trunca sin inventar ganador.

La tienda mantiene devoluciones fraccionales con hasta 0,5 oro frente a la presentación entera de Data Dragon. La regeneración cada 500 ms permite un último tick de diferencia en la caducidad de una poción: 5 HP o 3,334 maná. Las expectativas oficiales guardadas no se modifican.

La revisión 1 de 67 IDs permanece byte a byte en `tools/SharedContentTests/history/supported-catalog-420-v1-revision1-67.json`, SHA `42af41b071ec9eb422bbb93f2180b68e67bcc26d46a6afd688e8fab0b417f32b`. D2c y los intentos R2/R3/R4 son evidencia histórica separada. No se presentan como ejecuciones finales R5.

Véanse `docs/LOCAL_ENVIRONMENT_420.md` y `docs/REPRODUCIBILITY.md`. El estado global y su corpus integrado pertenecen al cierre independiente del entorno.


El cierre integrado R5 independiente está en `work/league-sandbox/critical/integrated/r5-accepted-aggregate/acceptance.json`, SHA-256 `3816a9f11176337448d1e6dc159ee351f8ffc19fde6b87521295fa93ce267573`: una victoria legal por nexo a 998.750 ms (16:38,75), 18/18 condiciones de esa partida y 14/14 criterios del corpus, con los quince campeones representados en ambos lados. Los otros dos episodios son detenciones diagnósticas limpias, no tres partidas completas. El corpus corrió en modo raw con un plan local; su vínculo posterior al catálogo verifica 199 compras y 2.812 inventarios, pero no activa retrospectivamente la lista del worker. La aplicación estricta del catálogo se probó aparte mediante el arranque real y la aceptación del worker. El estado global añade la prueba independiente de la cápsula final.
