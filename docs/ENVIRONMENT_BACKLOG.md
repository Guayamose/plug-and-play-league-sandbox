# Trabajo pendiente del entorno de LoL 4.20

El alcance propuesto es la Grieta del Invocador 5v5 de la versión 4.20, con un plantel objetivo de quince campeones, tres por rol, primero en local. La primera entrega completará diez, dos por rol; la segunda incorporará un tercero por rol. El objetivo combina reglas fiables para ese alcance y una interfaz que permita ejecutar experimentos de aprendizaje reproducibles. Implementar los 122 campeones no es un objetivo del proyecto; esa cifra describe el inventario auditado. Esta planificación queda pendiente de la luz verde del usuario para iniciar su implementación.

El plantel se elegirá por cobertura de roles, variedad de mecánicas y coste de completar código reutilizable. Los tres campeones de cada rol deben aportar estilos distintos. Las partidas principales usarán diez campeones diferentes, eligiendo dos de los tres disponibles en cada rol, y se alternarán las elecciones de cada equipo, los lados del mapa y los compañeros. El calendario de entrenamiento y evaluación dará cobertura a los campeones del plantel; la arquitectura de aprendizaje permanece abierta a experimentación. Los nombres concretos quedan pendientes de la selección técnica. Los kits elegidos y sus interacciones sí deben estar completos y comprobados.

En la primera entrega, con dos campeones por rol y sin duplicados entre equipos, el rival directo de cada campeón será siempre el otro de esa pareja. Con tres por rol habrá tres emparejamientos posibles por rol y cada campeón podrá enfrentarse a dos rivales distintos. Se reservarán composiciones, emparejamientos y condiciones para evaluación, excluyéndolos del entrenamiento correspondiente. Esto mide generalización dentro del plantel; la generalización a campeones nunca entrenados y la adaptación a parches requieren evaluaciones separadas.

Este inventario recoge las tareas que se justifican con la auditoría actual. No enumera todos los defectos que puedan aparecer en cada interacción: aún faltan el catálogo funcional completo de objetos, maestrías e invocadores, las pruebas de kits completos y partidas prolongadas. Esas auditorías están incluidas como tareas.

## Estado demostrado

- El servidor original compila y pasan sus 22 pruebas heredadas; dos pruebas de mecánicas tienen el cuerpo vacío.
- La plantilla usa el mapa 11 y activa maná, enfriamientos y súbditos, con trucos desactivados.
- Un escenario sin cliente gráfico pasa 14 comprobaciones: Q de Ezreal consume 28 de maná, respeta seis segundos de enfriamiento y rechaza los casos probados; la primera oleada produce 36 súbditos y todos se desplazan.
- El coste y enfriamiento de esa Q se contrastaron puntualmente con los datos de Riot de 4.20.1. El daño y el kit completo de Ezreal no están validados.
- Hay datos de 122 campeones base. La copia original tiene 33 directorios con algún código de campeón y 89 sin directorio propio; 51 de los 488 nombres principales Q/W/E/R tienen una clase correspondiente localizada. Ningún kit se ha validado completo.
- Jorge y Chronobreak son fuentes de piezas reutilizables. Ninguno se ha validado como sustitución completa del entorno. LoLGym y TLoL-RL quedan descartados como base del entorno por la decisión del proyecto.

## Cómo leer los estados

- **Carencia confirmada:** falta una ruta o implementación necesaria, o existe un pendiente explícito relevante.
- **Reproducir:** se ha identificado un posible defecto por lectura y falta delimitarlo en ejecución.
- **Validar:** existe código, pero no hay una comprobación suficiente de su funcionamiento y fidelidad.
- **Infraestructura pendiente:** hace falta una interfaz o herramienta estable para los experimentos.

El orden de prioridad no mide el tamaño de cada tarea. P0 permite construir una base verificable; P1 completa reglas y contenido; P2 prepara escala, rendimiento y mantenimiento. Los criterios de aceptación son trabajo pendiente, no garantías ya alcanzadas.

## Referencia de versión e integración

| ID | Prioridad y estado | Trabajo concreto y criterio de cierre |
| --- | --- | --- |
| 1 | P0 · Infraestructura pendiente | Fijar las reglas compartidas de 4.20 y el catálogo de los campeones seleccionados, sus hechizos y el contenido utilizado en los escenarios. Cerrar cuando cada componente tenga identificador y referencia de versión; distinguir las reglas 4.20 de contenido anterior. |
| 2 | P0 · Infraestructura pendiente | Registrar versiones y huellas de código, datos, scripts, configuración y dependencias de cada experimento. Cerrar cuando una ejecución pueda reconstruirse con esos registros, incluyendo cambios locales y submódulos. |
| 3 | P0 · Validar | Preparar perfiles reproducibles para escenarios de prueba y diez participantes. Comprobar que la configuración efectiva conserva maná, enfriamientos, súbditos y reglas seleccionadas, incluso cuando ya existe un GameInfo.json. La plantilla normal ya está corregida. |
| 4 | P0 · Validar | Integrar piezas de otros repositorios individualmente. Cerrar cada incorporación con comparación antes/después, comprobación de versión y una prueba de regresión; no convertir el número de archivos en criterio de completitud. |

La R de Garen de Jorge ya produjo daño en una comparación controlada donde la original no lo hizo; su fórmula histórica completa sigue pendiente. Su Sion implementa un kit de otra época. Chronobreak aporta una propiedad de tienda y conservación del punto de habilidad comprobadas en una escena; falta portar y verificar esas mejoras en nuestra base.

## Motor de combate y progresión

| ID | Prioridad y estado | Trabajo concreto y criterio de cierre |
| --- | --- | --- |
| 5 | P0 · Carencia confirmada | Corregir la carga y asociación de scripts de habilidades. Una ausencia relevante debe aparecer como error de contenido y no pasar inadvertida al caer en SpellScriptEmpty. Verificar nombres, metadatos, eventos de lanzamiento e impactos. |
| 6 | P0 · Carencia confirmada | Migrar habilidades con callbacks antiguos y proyectiles comentados al contrato actual. Verificar lanzamiento, trayectoria, colisión, selección de objetivos e impacto real; incluir proyectiles dirigidos, lineales y áreas según el contenido integrado. |
| 7 | P1 · Carencia confirmada | Completar habilidades cargadas y canalizadas: apuntar, mantener, liberar, cancelar e interrumpir. El manejador de actualización de carga del original contiene un pendiente explícito. |
| 8 | P0 · Validar | Probar ataques básicos cuerpo a cuerpo y a distancia: alcance, preparación, velocidad de ataque, cancelación, proyectil, crítico, impacto y selección de objetivo. Comparar resultados con casos esperados de la versión. |
| 9 | P0 · Validar | Probar daño físico, mágico y verdadero; armadura y resistencia; escudos, curación, robo de vida y modificadores. Cerrar con resultados numéricos y orden de aplicación verificados para los casos del catálogo. |
| 10 | P1 · Carencia confirmada y validar | Completar controles y buffs, incluyendo acumulación, refresco, expiración, limpieza e inmunidades. La eliminación de ciertos buffs al morir está pendiente. Verificar qué efectos persisten o desaparecen según 4.20. |
| 11 | P0 · Validar | Probar movimiento, caminos, colisiones, muros, desplazamientos y saltos. Cerrar con rutas legales y casos de interrupción o bloqueo que no atraviesen terreno ni dejen al personaje en posiciones inválidas. |
| 12 | P1 · Validar | Generalizar las pruebas de recursos y enfriamientos a los campeones incluidos: costes, regeneración, recurso insuficiente, cargas, recargas y otros recursos que correspondan. La prueba de Ezreal cubre un caso. |
| 13 | P0 · Reproducir | Reproducir el gasto de punto tras una mejora inválida. Champion.LevelUpSpell resta el punto antes de una validación que puede fallar. Cerrar cuando las mejoras válidas consuman el punto y todas las inválidas lo conserven. |

Fuentes principales: GameServerLib/GameObjects/Spell/Spell.cs:141,175; Packets/PacketHandlers/HandleSpellChargeUpdateReq.cs:17; GameObjects/AttackableUnits/AI/ObjAIBase.cs; GameObjects/AttackableUnits/AttackableUnit.cs:422,491,544; GameObjects/AttackableUnits/AI/Champion.cs:199,492; Content/Navigation/NavigationGrid.cs. Las rutas abreviadas dependen de GameServerLib.

## Economía y contenido compartido

| ID | Prioridad y estado | Trabajo concreto y criterio de cierre |
| --- | --- | --- |
| 14 | P1 · Validar | Probar experiencia, subida de nivel y escalados de estadísticas: procedencia, proximidad, reparto y límites. Verificar los cambios de nivel y sus efectos en habilidades y estadísticas. |
| 15 | P1 · Validar | Probar oro ambiental, último golpe, bajas y recompensas. Cerrar con cantidades y atribuciones correctas en escenas con varios participantes y unidades. |
| 16 | P1 · Carencia confirmada | Implementar y conectar las asistencias de campeón, cuyo cálculo está pendiente en el original. Verificar participantes válidos, tiempos, estadísticas y reparto de recompensas. |
| 17 | P1 · Reproducir | Comprobar el oro local de torre con atacantes y defensores cercanos. La fórmula revisada incluye ambos en el divisor antes de excluir defensores del pago. Reparar el caso si se confirma. |
| 18 | P0 · Carencia de comprobación en la ruta revisada | Validar y corregir las restricciones de tienda: la compra original revisada no comprueba cercanía. Probar compra dentro/fuera de la zona permitida, oro insuficiente, inventario lleno, venta y recetas; no basta comprobar una propiedad booleana. |
| 19 | P1 · Validar e inventariar | Inventariar objetos por ID y efecto: estadísticas, pasivas, activas, combinaciones, acumulaciones y restricciones. Distinguir objetos sencillos resueltos por datos de los que necesitan scripts; señalar los efectos que usan ItemScriptEmpty. |
| 20 | P1 · Validar e inventariar | Completar y comprobar runas y maestrías de 4.20 por identificador y efecto. Hay aplicación de estadísticas de runas, pero las maestrías ausentes usan EmptyTalentScript. Verificar también interacciones y límites. |
| 21 | P1 · Validar e inventariar | Completar los hechizos de invocador necesarios para la Grieta 4.20: efectos, objetivos, costes, enfriamientos, restricciones y cancelaciones. Rechazar las reglas antiguas que no correspondan a esta versión al importar scripts. |

Fuentes principales: GameServerLib/Inventory/Shop.cs:35; Packets/PacketHandlers/HandleBuyItem.cs:21; Inventory/Inventory.cs:83; GameObjects/Talent.cs:21; GameObjects/AttackableUnits/AI/Champion.cs:105,230,348,364,456; GameObjects/AttackableUnits/AI/LaneTurret.cs:43.

## Mapa y ciclo completo de partida

| ID | Prioridad y estado | Trabajo concreto y criterio de cierre |
| --- | --- | --- |
| 22 | P0 · Validar | Probar la visión por equipo, obstáculos y arbustos. Hay lógica implementada y un pendiente en otra ruta de arbustos; comprobar ambas rutas relevantes antes de modificar o asumir su corrección. |
| 23 | P1 · Validar e inventariar | Completar centinelas, herramientas de visión, sigilo, invisibilidad y revelado aplicables a 4.20. Verificar duración, alcance y cambios de visibilidad, con casos por equipo y tipo de ocultación. |
| 24 | P1 · Validar | Probar varias oleadas: tiempos, composición, cañones y supersúbditos; objetivos, agresión, combate, muerte, oro y experiencia. Solo se ha demostrado la primera aparición y el movimiento inicial. |
| 25 | P1 · Validar | Probar campamentos: aparición, IA, combate, pérdida de objetivo, reinicio, restauración, muerte, reaparición y recompensas. Diferenciar monstruos comunes y objetivos grandes. |
| 26 | P1 · Carencia confirmada y validar | Completar y probar dragón y Barón de 4.20, incluyendo recompensas y buffs. El script original de Barón señala efectos pendientes. Validar distribución, duración y pérdida o conservación de efectos cuando corresponda. |
| 27 | P1 · Validar | Probar torres: protección, adquisición y cambio de objetivo, daño, destrucción y recompensas. Verificar sus interacciones con campeones, súbditos, escudos y otras estructuras. |
| 28 | P1 · Carencia confirmada y validar | Probar muerte y reaparición de campeones y destrucción/reaparición de inhibidores: tiempos, posiciones, recursos, buffs, protecciones y cambios de oleadas. Corregir la limpieza de buffs pendiente donde corresponda. |
| 29 | P1 · Validar | Probar protección y destrucción del nexo y fin de partida. Cerrar cuando una destrucción legal determine el equipo vencedor, detenga correctamente la simulación y permita preparar la siguiente partida. |

Fuentes principales: GameServerLib/ObjectManager.cs:284; Content/Navigation/NavigationGrid.cs:540,668; Content/LeagueSandbox-Scripts/Maps/Map11/LevelScript.cs, NeutralMinionSpawn.cs y LevelScriptObjects.cs:172,259; Content/LeagueSandbox-Scripts/Characters/SRU_Baron/CharScriptSRU_Baron.cs:19; GameServerLib/GameObjects/AttackableUnits/AI/Champion.cs:263,285,492.

## Campeones y sus interacciones

| ID | Prioridad y estado | Trabajo concreto y criterio de cierre |
| --- | --- | --- |
| 30 | P1 · Cobertura parcial | Mantener una matriz por campeón seleccionado de pasiva, Q/W/E/R, habilidades auxiliares, ataques, recursos y efectos asociados. Cada entrada debe distinguir presencia de código, ejecución comprobada y fidelidad a 4.20. El inventario histórico completo se conserva como referencia. |
| 31 | P1 · Selección e implementación acotadas | Elegir quince campeones, tres por rol, con estilos y mecánicas distintos. Completar primero diez, dos por rol, y después incorporar un tercero por rol. Priorizar implementaciones reutilizables y completar sólo los campeones elegidos, comprobando versión y comportamiento. |
| 32 | P1 · Cobertura parcial | Completar las formas alternativas, mascotas, clones, trampas y unidades invocadas que pertenezcan a los campeones seleccionados. Probar control, duración, estadísticas, visión, objetivos, muerte e interacción con el propietario. |
| 33 | P1 · Validar | Contrastar números y reglas por rango de los kits seleccionados: daño, curación, duración, coste, enfriamiento, alcance, escalados y objetivos permitidos. Confirmar que nombres correctos no oculten una habilidad de otra época, como el Sion observado en Jorge. |
| 34 | P1 · Validar | Validar los diez primeros kits y sus interacciones en partidas 5v5 sin duplicados; cerrar después los quince y repetir las regresiones. Elegir dos de tres por rol y variar sus emparejamientos, equipos, lados y compañeros. Reservar composiciones, emparejamientos y condiciones para evaluación, fuera del entrenamiento correspondiente; registrar su reparto y semillas. La ampliación prevista de diez a quince forma parte del alcance. |

La matriz y las fichas iniciales están en docs/audit/champion-coverage.json y champion-reviews.json; la comparación entre repositorios está en docs/research/comparativa-habilidades.json. La validación de un kit incluye los sistemas comunes anteriores, no solo sus cuatro habilidades.

## Entorno controlable para entrenamiento

| ID | Prioridad y estado | Trabajo concreto y criterio de cierre |
| --- | --- | --- |
| 35 | P0 · Infraestructura pendiente | Formalizar el ciclo de ejecución sin cliente: crear, iniciar, terminar, liberar y volver a crear una partida. La prueba actual ya avanza la simulación sin gráficos, pero inicializa red y puerto; verificar cierre fiable y ausencia de recursos residuales. |
| 36 | P0 · Infraestructura pendiente | Implementar un reinicio completo de mundo, unidades, edificios, jungla, inventarios, habilidades, eventos y contadores. Puede utilizar inicialmente un proceso nuevo por partida; Game.Stop() no equivale a reiniciar. Comparar con el estado de una creación nueva. |
| 37 | P0 · Prototipo existente | Exponer un paso controlado: aplicar acciones de los participantes, avanzar un intervalo fijo y devolver observaciones y eventos. Reutilizar Game.Update(diff), con orden de resolución definido y comprobado para varios agentes. |
| 38 | P0 · Carencia confirmada y auditar | Auditar todos los temporizadores; sustituir o aislar los que dependan del reloj real, incluidos los de final de partida, y verificar que habilidades y scripts usen tiempo simulado. CreateTimer de la API original ya usa GameScriptTimer actualizado con la simulación; no hay que sustituirlo por asumir que sea de reloj real. |
| 39 | P0 · Carencia confirmada | Introducir semillas controlables y reproducibilidad. Centralizar el azar de críticos y otros sistemas; repetir configuración, semilla y acciones con resultados iguales o tolerancias explícitas en la misma plataforma. |
| 40 | P0 · Infraestructura pendiente | Construir observaciones para cada agente con información pública y visión de su equipo: mapa, aliados, enemigos visibles, unidades, estructuras, objetivos, inventario, recursos y habilidades. No filtrar ubicaciones ocultas por observaciones, eventos o máscaras. |
| 41 | P0 · Infraestructura pendiente | Definir órdenes y validación: mover, detener, atacar, usar habilidades/invocadores/objetos, comprar, vender, mejorar habilidades y colocar visión. Reutilizar manejadores existentes y rechazar órdenes ilegales sin efectos indebidos. |
| 42 | P1 · Validar | Controlar diez participantes con identidades y equipos separados, acciones en cada paso y observaciones individuales. Verificar coordinación de entradas y que no se comparta información privada entre equipos. El rol es configuración del escenario o del agente. |
| 43 | P1 · Infraestructura pendiente | Exponer resultado y fin de episodio: victoria, derrota, interrupción y límite de tiempo, diferenciando terminación del juego y truncamiento experimental. Registrar eventos suficientes para calcular después señales de aprendizaje versionadas. |
| 44 | P2 · Limitación confirmada | Ejecutar varias partidas aisladas. Las APIs conservan referencias estáticas a la partida; inicialmente usar un proceso por entorno con sus puertos y recursos. Verificar que estados, azar y eventos de una partida no cambien otra. |
| 45 | P0 · Infraestructura pendiente | Registrar y reproducir escenarios: configuración, código y datos, semillas, acciones, estados relevantes, eventos, errores y resultado. Los fallos capturados internamente deben invalidar el caso cuando afecten al juego; distinguirlos de avisos visuales documentados. |
| 46 | P2 · Medir | Medir velocidad y recursos en local: pasos simulados por segundo, memoria y CPU por partida, escalado, comunicación y coste de generar observaciones/aplicar acciones. Para latencia registrar distribución y hardware; separar más adelante el coste de inferencia del agente. |

Fuentes principales: GameServerLib/Server.cs:43; Game.cs:310,395,439,455,499; GameObjects/AttackableUnits/AI/ObjAIBase.cs:31,713,1242; ObjectManager.cs:250,284; API/ApiEventManager.cs:73; API/ApiFunctionManager.cs:27; API/APIMapFunctionManager.cs:26; Packets/PacketHandlers/HandleMove.cs:22 y HandleCastSpell.cs:22. El prototipo reproducible está en tools/GameplayProbe.

## Pruebas y cierre de hitos

| ID | Prioridad y estado | Trabajo concreto y criterio de cierre |
| --- | --- | --- |
| 47 | P0 · Cobertura limitada | Sustituir las comprobaciones vacías de dash y proyectil por pruebas funcionales relevantes y ampliar la batería con las reparaciones anteriores. Una compilación correcta y clases presentes no bastan como aprobación de contenido. |
| 48 | P1 · Validar | Ejecutar escenarios cruzados de kits, objetos, invocadores, terreno y estados, incluyendo secuencias largas y órdenes inválidas. Mantener una matriz explícita de casos aprobados y pendientes; no prometer cubrir todas las combinaciones posibles con unos pocos duelos. |
| 49 | P1 · Validar | Ejecutar partidas completas con dos equipos desde la aparición hasta el nexo, conservando trazas. Repetir con distintas composiciones y escenarios para comprobar progresión, macro del mapa, muerte, reaparición y finalización; un caso exitoso no cierra toda la batería. |
| 50 | P2 · Infraestructura pendiente | Crear un procedimiento de regresión por cambio de datos o código. Comparar versiones con las mismas escenas y medir qué se rompe o cambia antes de reentrenar; la adaptación del agente a parches será una fase de aprendizaje posterior. |

## Orden práctico de ejecución

1. **Base verificable:** fijar reglas y manifiestos, reforzar la prueba de ejecución y el registro de fallos, y cerrar carga de scripts, impactos y las comprobaciones de economía/progresión que bloquean pruebas fiables.
2. **Simulación controlable:** inicio y reinicio completos, paso fijo, reloj, semillas, observaciones y órdenes. Estas herramientas sirven también para validar las mecánicas de juego.
3. **Primera entrega de diez y mapa:** cerrar dos kits por rol junto a objetos, invocadores, visión, economía, oleadas, jungla y estructuras; ejecutar partidas completas de prueba sin campeones duplicados.
4. **Plantel de quince y evaluación:** incorporar el tercer campeón de cada rol, mantener regresiones de sus interacciones y variar rivales, composiciones y escenarios. Separar las combinaciones de entrenamiento y evaluación y medir generalización dentro del plantel.
5. **Escala local y aprendizaje:** medir rendimiento y paralelismo, conectar políticas sencillas de evaluación y después iniciar los experimentos de redes y autojuego sobre el alcance validado.

El primer hito útil es una batería de partidas locales 5v5 con los diez primeros campeones y reglas comprobadas, con reinicio y trazas repetibles. El cierre del plantel previsto requiere los quince kits y sus interacciones comprobados. La meta es un entorno fiable que permita investigar aprendizaje, micro, macro y coordinación. Los resultados se atribuirán al alcance evaluado; la generalización a otros campeones y parches se medirá por separado. La elección de arquitectura, el entrenamiento competitivo y la posible ampliación a nube vendrán después de esta validación y de las mediciones locales.
