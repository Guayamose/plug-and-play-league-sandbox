# Tiradores históricos 4.20

Estado: implementación integrada y pruebas reales aprobadas: 46 procesos independientes y 466 comprobaciones, sin errores de script/runtime en sus logs. Las pruebas funcionales no certifican fidelidad histórica ni partidas completas.

| Campeón | Procesos | Comprobaciones |
| --- | ---: | ---: |
| Ezreal | 9 | 128 |
| Ashe | 25 | 208 |
| Tristana | 12 | 130 |

Regresión final sobre el motor Release SHA-256 `D1E5240386C3D22DCD5E00BC7EE66DE362075496DDB60705F02750B9E00C9B16`: los 46 casos finales pasan. Se necesitaron 47 intentos porque el primer W1 de Ashe arrancó con un plantel incompleto antes de ejecutar comprobaciones; pasó al repetirlo aislado en el mismo puerto. La causa no está acreditada. El JSON y log de ese intento están preservados junto al resumen, sin incluirlos entre los logs finales aprobados. La evidencia anterior del motor `9C7FE2D6…` se conserva en `adc-tests/snapshots/core-9c7fe2d6`.

Las fichas [Ashe](adc-ashe.md) y [Tristana](adc-tristana.md) detallan sus fórmulas, variantes históricas y diferencias de donantes. Sus pruebas están en `tools/ChampionTests/adc/ashe` y `tools/ChampionTests/adc/tristana`.

## Ezreal

Referencia numérica: datos primarios fijados en `Content/LeagueSandbox-Default/Stats/Ezreal` y `Spells/Ezreal*`, contrastados con [Riot Data Dragon 4.20.1](https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/Ezreal.json). El snapshot usado se conserva en `tools/ChampionTests/adc/ezreal/ddragon-4.20.1-Ezreal.json`. La descripción textual de pasiva del CharData local contiene una frase de Ashe: se usa la pasiva oficial de Ezreal de esa versión.

| Componente | Comportamiento implementado | Datos 4.20 |
| --- | --- | --- |
| Rising Spell Force | Cada impacto válido de habilidad añade una carga; máximo cinco, renueva las seis segundos de todas las cargas; estado por Ezreal y limpieza al morir. | 10% velocidad de ataque por carga. |
| Q Mystic Shot | Proyectil real que termina en el primer enemigo válido, daño físico y dispatcher de efectos de impacto, sin crítico. Reduce un segundo los cuatro enfriamientos al impactar. Nivel y atributos propios de cada misil. | 35/55/75/95/115 + 1,1 AD total + 0,4 AP; alcance 1150; maná 28/31/34/37/40; CD 6/5,5/5/4,5/4 s. |
| W Essence Flux | Proyectil real que atraviesa campeones, ignora súbditos y daña enemigos o mejora aliados. No concede su mejora al lanzador por el solapamiento inicial. Puede recibirla al volver a entrar en la onda mediante E; rango de la mejora capturado por misil. Atribuye ayuda de combate al aliado. | 70/115/160/205/250 + 0,8 AP; mejora 20/25/30/35/40% AS durante 5 s; alcance1000; maná50/60/70/80/90; CD9 s. |
| E Arcane Shift | Desplazamiento limitado a475 hacia la posición solicitada; busca el enemigo válido más cercano dentro de750 desde el destino; emite misil dirigido con nivel de E. Si coincide exactamente con el blanco, aplica el impacto sin un segmento de vuelo inexistente. | 75/125/175/225/275 + 0,75 AP; maná90; CD19/17/15/13/11 s. |
| R Trueshot Barrage | Preparación de un segundo, proyectil que atraviesa enemigos; contexto y conjunto de víctimas por misil, sin repetir impacto; reducción de diez puntos porcentuales por víctima anterior hasta30%. | 350/500/650 + 1 AD adicional + 0,9 AP; alcance20000; maná100; CD80 s. |

El motor no expone `EffectNLevelMAmount` de los JSON en SpellData. Por ello las bases de daño se codifican en los scripts con los valores contrastados anteriores; los costes y enfriamientos siguen procediendo de SpellData. Q toma los coeficientes de su hechizo principal: los datos auxiliares de misil contienen valores distintos y no se usan como fórmula de daño.

### Adaptaciones y procedencia por archivo

- `Characters/Ezreal/Q.cs`: patrón de lanzamiento auxiliar y registro de impacto de Jorge, commit `74f9720dd1873385ecf3cf56cfaedad516b180f7`, archivo homónimo; nivel padre explícito, alcance y efectos de impacto corregidos.
- `Characters/Ezreal/W.cs`: estructura de hechizo más misil de Jorge, mismo commit, archivo homónimo. El donante no lanzaba la onda desde W y destruía el misil tras su primer campeón: ambas rutas se implementan aquí.
- `Characters/Ezreal/E.cs`: estructura de Jorge, mismo commit. La búsqueda de radio750 y revelado de un segundo se contrastan con `Chronobreak/Content/CBProject-Converted/Spells/EzrealArcaneShift.cs`, commit `6dcac298fb641547f69d4a9d8c5160165484e7a2`. Se sustituye la recursión del sector original por selección ordenada por distancia desde el destino.
- `Characters/Ezreal/R.cs`: patrón de impacto de Jorge; se corrigen la base del primer rango y el límite de reducción. La caída multiplicativa0,92 del convertido de Chronobreak no coincide con el texto oficial4.20 y no se usa.
- `Characters/Ezreal/EzrealKit.cs`, `CharScriptEzreal.cs` y `Buffs/Ezreal/EzrealRisingSpellForceBuff.cs`: integración nueva de snapshots, ciclo de vida y pasiva sobre los contratos existentes de LeagueSandbox.
- `Buffs/Ezreal/EzrealWBuff.cs`: archivo preexistente; clase pública y rango obtenido del contexto del misil para aislar lanzamientos superpuestos.

Jorge declara GPL-3.0-or-later en GameServerLib y no se ha localizado licencia independiente en su paquete de scripts; Chronobreak declara AGPLv3 en raíz y licencias por componente. Se conserva aquí la identificación de ambos donantes y sus revisiones; no se atribuyen los números del juego a una licencia de código ni se declara una licencia nueva para sus archivos adaptados.

### Pruebas reproducibles

`tools/ChampionTests/adc/ezreal/EzrealProbe.csproj` es un ejecutable que recibe `<config> <results> <port> [case]`. Cada proceso crea un mundo nuevo, avanza con ticks simulados de 25 ms y escribe checks JSON, `passed_all`, errores de log y código de salida no cero ante fallo. Usa cultura invariable y semilla 420. Su configuración incluye dos Ezreal por equipo, sin runas ni maestrías y con costes/CD activados. No es una composición de evaluación 5v5.

Casos ejecutados y aprobados: `q`, `w`, `e`, `r`, `passive`, `negative`, `selfcatch`, `overlap` y `ranks`. Cubren primer impacto Q/daño/rango/efecto de impacto/CD/pasiva; W perforación y aliado/expiración; E destino y blanco más cercano; nueve impactos de R y piso del 30%; cap/renovación/expiración/aislamiento de pasiva; hechizo sin aprender/maná/silencio/CD/muerte; autocaptura W mediante E, rango capturado con dos W superpuestas y coste/daño de los cuatro hechizos en todos sus rangos.

Resultado: nueve procesos separados, 128 comprobaciones aprobadas, cero errores del compilador de scripts o del runtime en sus logs. Build Release del ejecutable: cero errores y cero advertencias, con `--no-dependencies` sobre el motor ya compilado por el integrador. JSON y logs de evidencia: `work/league-sandbox/adc-tests/ezreal` del workspace de investigación; el resumen registra SHA-256 del motor `D1E5240386C3D22DCD5E00BC7EE66DE362075496DDB60705F02750B9E00C9B16`. La prueba de muerte avanza dos ticks: el primero procesa la muerte encolada y desactiva modificadores, el siguiente retira las entradas de buff.

Pendientes de validación: muerte durante cada preparación y barreras/colisiones de mapa; interacciones de Q con cada objeto y buff de 4.20; precisión temporal y geométrica frente al cliente original. El área de revelado de E usa una región del motor de 100 unidades durante un segundo; su fidelidad histórica y su interacción con sigilo requieren una prueba específica. Los atributos se capturan al crear cada misil; la fidelidad de cada caso de modificación de estadísticas durante vuelo requiere contraste independiente. No se certifican todavía todos los emparejamientos, visión o partida completa.


