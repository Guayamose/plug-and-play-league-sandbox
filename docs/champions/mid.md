# Medio: Annie, Brand y Veigar en 4.20

Estado de esta ficha: habilidades implementadas y aceptación focal ejecutada el
19 de noviembre de 2026: **41 casos y 362 comprobaciones correctas**, sin errores
de script. Esto acredita los comportamientos enumerados; las discrepancias
históricas señaladas y las partidas 5v5 completas siguen sin certificarse.

## Fuentes y contrato

- Motor objetivo: League Sandbox 4.20.0.315; datos fijados de
  `Content/LeagueSandbox-Default`. Costes y enfriamientos se leen del paquete.
- Contraste oficial: Data Dragon **4.20.1**, no la versión moderna de los kits.
  Los snapshots completos de Annie, Brand y Veigar están en
  `tools/ChampionTests/mid/references`; `sources.json` contiene URL, fecha y SHA-256.
- Donante Jorge `74f9720dd1873385ecf3cf56cfaedad516b180f7`: código de habilidades
  adaptado al contrato actual. Su GameServerLib declara GPL-3.0-or-later; no se ha
  localizado una licencia independiente del paquete de scripts.
- Donante Chronobreak `6dcac298fb641547f69d4a9d8c5160165484e7a2`,
  `Content/CBProject-Converted`: lógica histórica adaptada explícitamente, con
  aviso AGPL v3 de su raíz y procedencia en los archivos derivados.

## Inventario histórico contrastado

| Campeón | Pasiva | Q | W | E | R y auxiliares |
| --- | --- | --- | --- | --- | --- |
| Annie | Pyromania: cuatro lanzamientos preparan el siguiente hechizo ofensivo con aturdimiento | Disintegrate: proyectil dirigido, 80/115/150/185/220 +0,8 AP; devuelve coste y mitad del enfriamiento al matar | Incinerate: cono, 70/115/160/205/250 +0,85 AP | Molten Shield: cinco segundos, 20/30/40/50/60 de armadura y resistencia mágica; refleja 20/30/40/50/60 +0,2 AP a ataques | Infernal Guardian: 175/300/425 +0,8 AP; Tibbers con 1200/2100/3000 HP, 80/105/130 AD, 30/50/70 AR/MR, aura 35 +0,2 AP por segundo, vida de 45 segundos y orden de mascota |
| Brand | Blaze: **8%** de la vida máxima como daño **mágico** durante cuatro segundos | Sear: 80/120/160/200/240 +0,65 AP; aturde dos segundos si el objetivo ya arde | Pillar of Flame: 75/120/165/210/255 +0,6 AP; +25% contra objetivos que ya arden | Conflagration: 70/105/140/175/210 +0,55 AP; propagación al estar ardiendo | Pyroclasm: 150/250/350 +0,5 AP por impacto, hasta cinco rebotes; preferencia de campeones si el objetivo anterior arde |
| Veigar | Equilibrium: +1% de regeneración de maná por cada 1% de maná faltante | Baleful Strike **dirigida**, 80/125/170/215/260 +0,6 AP; +1 AP al rematar (+2 contra campeones y unidades grandes) y +1/2/3/4/5 AP por matar un campeón | Dark Matter: 120/170/220/270/320 +1,0 AP tras demora | Event Horizon: jaula inmediata histórica de tres segundos, contacto con el borde y aturdimiento 1,5/1,75/2/2,25/2,5 segundos | Primordial Burst dirigida a campeón: 250/375/500 +1,2 AP propio +0,8 AP del objetivo |

El kit antiguo de Veigar no tiene la Q de línea de dos impactos ni una R que
escale con vida faltante. El coeficiente 0,75 de Equilibrium del donante
Chronobreak es obsoleto frente a la descripción oficial 4.20.1 y se corrige a 1,0.
La pasiva de Brand tampoco usa daño verdadero ni un total de 4%.

## Pruebas y límites

La herramienta `tools/ChampionTests/mid` ejecuta un único mundo y caso por proceso,
con cultura invariante, petición real `CastSpellRequest`, tiempo simulado,
captura de errores log4net y resultados JSON con `checks`/`passed_all`. Las dos
instancias azules permiten detectar estado compartido; los objetivos Ryze no
tienen una pasiva de script que altere las medidas de daño.

La preparación de estadísticas, aprendizaje directo y reinicio explícito de
enfriamientos pertenecen al fixture, y no validan esas transiciones de partida.
La compilación de `MidChampionTests` en Release con `--no-dependencies` terminó
sin advertencias ni errores, utilizando el conjunto de DLL ya compilado por el
integrador. La ejecución final usa 44 procesos nuevos: tres para descubrir casos
y 41 para ejecutarlos, en los puertos exclusivos 58150–58193.

| Campeón | Casos | Comprobaciones de comportamiento | Comprobaciones del harness | Total |
| --- | ---: | ---: | ---: | ---: |
| Annie | 14 | 92 | 42 | 134 |
| Brand | 14 | 49 | 42 | 91 |
| Veigar | 13 | 98 | 39 | 137 |
| Total | 41 | 239 | 123 | 362 |

- **Annie:** daño/coste por rango, Q en vuelo más E, reembolso de maná realmente
  pagado y medio enfriamiento, cono W, resistencias y reflejo E, renovación sin
  acumular resistencias, pasiva y CC solapados, múltiples víctimas, tres rangos de
  Tibbers, aura, guía, muerte del dueño y de la mascota, expiración y recuperación
  del enfriamiento de R, maná/rango/objetivo no seleccionable.
- **Brand:** primera colisión de Q y bloqueo por objetivo anterior, aturdimiento
  sobre Blaze, W demorada y daño aumentado, propagación condicionada E, cinco
  impactos R y ausencia de rebote seguro, prioridad de campeones, dos cadenas y
  lanzamientos solapados con rango/AP independientes, muerte del lanzador con
  visión de equipo conservada, 18 combinaciones de habilidad/rango con AP y
  coste/CD, daño periódico mágico mitigado, renovación, instancias y muerte.
- **Veigar:** Q dirigida sin daño en línea, remates de minion/campeón/grandes y
  bonus permanente, regeneración real, asesinatos de otras habilidades, W con
  movimiento y lanzamientos simultáneos, jaula de borde sin daño, expiración,
  segundo lanzamiento, controles solapados y asistencia, R con AP enemigo y sin
  escala por vida faltante, misiles de rangos distintos, muerte y negativos.

La Q de Annie se ralentiza explícitamente en el fixture de vuelo para abrir una
ventana observable entre lanzamiento e impacto: ese caso valida callbacks y
pasiva, no la velocidad histórica del proyectil. Los negativos recorren la
validación común real antes del gasto de maná.

La integración corrigió un defecto real de Brand: cambiar el alcance en
`ISpellScript.OnActivate` accedía al jugador antes de que existiera su registro.
El ajuste se hace ahora en `CharScriptBrand.OnActivate`, después del registro.
Se corrigieron dos fixtures: separar dummies que se empujaban en la pared de
Veigar, y conservar visión mediante el aliado durante la prueba de R tras morir
Brand. No se relajaron los contratos de objetivo o visibilidad. La clasificación
de objetivos grandes de Veigar usa los `UnitTag` reparados del motor.

Evidencia en el workspace de trabajo, bajo
`work/league-sandbox/mid-validation`: `acceptance.json`,
`attempt4-final/summary.json`, JSON y logs individuales, y
`attempt4-source-manifest.json`. Se conservaron los intentos fallidos `attempt1`
y `attempt3-full`, el smoke `attempt2-focused` y los logs de compilación.

- SHA-256 de GameServerLib cargado:
  `D1E5240386C3D22DCD5E00BC7EE66DE362075496DDB60705F02750B9E00C9B16`.
- Huella agregada de los 19 archivos de scripts MID:
  `F7D3099FE3D68B71A39BAD2EA84D0ACE99CBC41ABEC7F3DDE00587D01AB70BBD`.
  El manifiesto incluye la regla de agregación, hashes por archivo y DLL del
  ejecutable. Se comprobó que esas fuentes no cambiaron durante la ejecución.

Pendientes de contraste fino: alcance mecánico/ángulo de W y cadencia exacta del
aura de Annie; persistencia histórica exacta de Pyromania al morir; radios/demora
efectivos de W y rebote de R de Brand, comportamiento al perder visión o morir el
objetivo antes de llegar el misil; diferencia entre indicador y radio efectivo
de Dark Matter y bordes de desplazamientos de la jaula. El ataque/control
prolongado de Tibbers y las interacciones no enumeradas requieren pruebas
cruzadas adicionales. Ninguna de estas incertidumbres se etiqueta como fidelidad
histórica contrastada sólo porque la batería focal pase.
