# Investigación de entornos reutilizables de League of Legends

Fecha de revisión: 19 de noviembre de 2026.

## Alcance actual del proyecto

El alcance propuesto es un plantel de quince campeones, tres por rol con estilos distintos, con una primera entrega de diez, dos por rol. Los kits deben ser fiables para partidas 5v5 sin duplicados. Con quince se elegirán dos de tres por rol y se alternarán rivales, lados y compañeros; se reservarán composiciones, emparejamientos y condiciones para evaluación, fuera del entrenamiento correspondiente. El rival directo fijo es una limitación de la primera entrega de diez. La generalización a campeones nunca entrenados y la adaptación a parches se medirán por separado. Los recuentos de 122 campeones y las matrices completas se conservan como resultados de la investigación, no como una meta de implementación de todo el plantel. La implementación de este plan queda pendiente de la luz verde del usuario.

## Conclusión y recomendación

Hay código público que permite ahorrar una parte importante del trabajo pendiente. La búsqueda no ha identificado un entorno público de LoL 4.20 completo, coherente con esa versión y validado en partidas 5v5 que podamos adoptar directamente. Sí ha identificado mejoras reales y reproducibles, contenido aprovechable y alternativas de otra época.

La intuición de que investigar otros proyectos puede resolver parte de las reglas comunes es correcta: en Chronobreak se ha comprobado en un escenario local que la propiedad que habilita la tienda cambia al salir y volver a la fuente, y que se conserva el punto de habilidad tras una mejora inválida. Jorge/LeagueServer también aporta comportamientos de habilidades que faltan en el original. Sin embargo, los proyectos examinados conservan huecos y mezclas de versiones que impiden dar por resuelto el conjunto del juego.

Para mantener LoL 4.20 como referencia, recomiendo conservar nuestra copia como control reproducible, evaluar Jorge/LeagueServer como primera fuente de ampliación compatible y trasladar correcciones verificadas del motor de Chronobreak. La selección debe hacerse por comportamiento y versión de cada componente. Chronobreak merece seguir como candidato a sustituir el motor si demuestra una ventaja suficiente en una batería de partida completa; su mayor cantidad de código por sí sola no demuestra esa ventaja.

BrokenWings es un segundo candidato importante si se acepta trabajar con LoL de 2011. Su cambio de versión debe ser una decisión explícita del proyecto: un laboratorio potencialmente más completo de otra época no equivale a una implementación fiel de 4.20.

## Qué se ha revisado

La investigación abarca forks de League Sandbox, Chronobreak, BrokenWings, precursores C++/Lua, servidores experimentales más recientes, reconstrucción de cliente y adaptadores de aprendizaje. Se consultaron fuentes primarias, se compararon árboles de Git y clases de habilidades, y se compilaron y ejecutaron escenarios locales en los candidatos principales. No se han usado recursos de nube ni se han importado sus cambios al servidor original.

Conviene distinguir cinco tipos de evidencia:

1. El README anuncia una funcionalidad.
2. Existe código para ella y se han revisado sus rutas.
3. El código compila.
4. Un escenario de ejecución demuestra un comportamiento concreto.
5. Una partida completa y sus reglas se han validado.

En esta investigación se alcanzó el cuarto nivel para partes de LeagueServer y Chronobreak, y la compilación e inicialización para BrokenWings. No se validó una partida completa de ningún candidato. Las coincidencias de nombres de clase se mantienen separadas de las pruebas de comportamiento.

## Los candidatos con mayor utilidad

| Proyecto | Referencia | Aporte comprobado | Límite principal | Uso recomendado |
| --- | --- | --- | --- | --- |
| [Jorge / LeagueServer](https://github.com/jorge990125/LeagueServer/tree/74f9720dd1873385ecf3cf56cfaedad516b180f7) | Se presenta como 4.20; .NET 6 | Más clases de habilidades; compila, supera el escenario básico y mejora Garen R en la comparación controlada. | Algunas habilidades son de otra época; no se observó proyectil ni daño de Ezreal W en la escena probada; varias reglas comunes siguen pendientes. | Primera fuente de contenido para ampliar la base actual, con adaptación y pruebas. |
| [Chronobreak](https://github.com/Shadoukita/Chronobreak/tree/6dcac298fb641547f69d4a9d8c5160165484e7a2) | Protocolo y datos 4.20, con muchos scripts convertidos antiguos; .NET 8 | Mayor cobertura estructural; mejoras de motor; compila y permite ejecutar escenarios sin cliente mediante un adaptador temporal. | Desajustes entre scripts y datos, archivos base ausentes, maestrías incompatibles y errores de contenido en las pruebas. | Fuente importante de correcciones del motor y contenido; candidato a base tras una validación más amplia. |
| [BrokenWings](https://gitgud.io/skelsoft/brokenwings/-/tree/ea2c203afb329360c8ea81b084aab55fca6b48af) | 1.0.0.126, temporada 1; .NET 10 en la revisión examinada | Servidor orientado a temporada 1; compila y llega a inicializarse en local. Hay adaptadores RL públicos relacionados. | No es 4.20. El arranque probado registra incidencias; no se ejecutó una partida. El fork del servidor que enlaza Riftgym no tenía fuente accesible en la consulta realizada. | Segundo laboratorio para 2011 si ese cambio de referencia encaja en el objetivo. |
| [Fork RL de 2020](https://github.com/MiscellaneousStuff/LeagueSandbox-RL-Learning/tree/c5289e99a951bf8b779192706a41560f1ad5b793) | League Sandbox antiguo con interfaz RL | Once referencias concretas de proyectiles que ayudan a entender habilidades incompletas de la versión 2022. | Contrato de scripts antiguo y defectos en observaciones, visión y reaparición. | Recuperar piezas concretas; el servidor completo requiere una auditoría adicional. |
| [lucifer-G / LeagueSandbox](https://github.com/lucifer-G/LeagueSandbox/tree/ef316985a62edde05e1656ef0592d8a1d09361ca) | Se presenta como 4.20; .NET 10 | Añade clases para Anivia, Graves y Syndra respecto al original. | La muestra de Syndra W es una aproximación que omite la recogida y lanzamiento; persisten reglas comunes anteriores. | Fuente secundaria de ideas y código específico. |

## Comparación de cobertura estructural

Se usan los mismos 122 campeones base del paquete original y sus 488 nombres principales Q/W/E/R. Se excluyen formas alternativas y hechizos auxiliares del denominador. La comparación exige el nombre de clase exacto, con distinción de mayúsculas, y comprueba la herencia de la interfaz de habilidades.

En Chronobreak se contrastó además el inventario con el registro real de tipos tras cargar los ensamblados: las 332 coincidencias se encuentran en ese registro como clases concretas compatibles y con constructor público sin parámetros. Eso demuestra disponibilidad del tipo, no ejecución de sus efectos.

| Base examinada | Nombres Q/W/E/R con clase correspondiente, sobre 488 | Campeones con clase para las cuatro, sobre 122 |
| --- | ---: | ---: |
| League Sandbox original | 51 | 4 |
| Jorge / LeagueServer | 242 | 55 |
| Chronobreak | 332 | 79 |
| lucifer-G | 61 | 7 |
| MLXProjects / LSGameServer | 51 | 4 |
| cabeca1143 / GameServer | 51 | 4 |

Estos números no son porcentajes de completitud ni cantidades de campeones jugables. Por ejemplo:

- Jorge declara clases `SionQ` y `SionR`, pero implementa las habilidades antiguas Cryptic Gaze y Cannibalism. Los [datos oficiales de Riot para 4.20.1](https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/champion/Sion.json) describen Decimating Smash y Unstoppable Onslaught. La coincidencia del nombre de clase oculta una incompatibilidad de comportamiento.
- Chronobreak registra clases para las cuatro habilidades de Master Yi, Skarner y Teemo, pero en el contenido predeterminado de este clon faltan sus archivos base de personaje. En total se observaron cinco archivos base ausentes: también Aatrox y Rengar. El cargador puede recurrir a datos de personaje predeterminados.
- La E de Vel'Koz aparece como clase en Chronobreak, pero la ruta examinada no contiene daño ni control sustantivos; genera efectos y mensajes de depuración.

Las matrices detalladas guardan el resultado por campeón y habilidad. La comparación de forks usa análisis de sintaxis con Roslyn y resolución de herencia; parte de la resolución de clases base es aproximada. El registro cargado de Chronobreak aporta una comprobación superior de disponibilidad de tipos. Ninguno de estos métodos sustituye pruebas de los kits completos.

## Qué han demostrado las pruebas locales

### Escenario básico de recursos y oleadas

Jorge/LeagueServer compila en Release con SDK 6.0.428, con cero errores. Supera las mismas 14 comprobaciones del escenario de referencia: un Ezreal en el mapa 11, reglas activadas y pasos controlados de simulación sin cliente gráfico. Se observa consumo de 28 de maná en Q de nivel 1, enfriamiento de 6 segundos, rechazo por falta de recursos y durante el enfriamiento, recuperación posterior, oleada de 36 súbditos y desplazamiento.

Chronobreak compila en Release con SDK 8.0.428, con cero errores. El montaje de prueba adapta las interfaces internas mediante reflexión; no es una API oficial de entrenamiento. La ejecución reproduce los controles básicos de Q y oleadas. La cultura debe fijarse a invariante, tal como hace el ejecutable normal: una primera variante del montaje omitía ese paso y producía una lectura incorrecta de constantes decimales. Esos resultados anteriores no se utilizan para atribuir defectos al motor.

Los valores de Q de nivel 1, 28 de maná y 6 segundos, se contrastaron también con los [datos de Riot de Ezreal 4.20.1](https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/champion/Ezreal.json). Esa comprobación no valida el daño, las colisiones ni el resto del kit.

El arranque y la simulación instrumentada de Chronobreak registran 10 errores y 9.926 avisos. La comprobación global queda fallida por los errores registrados, aunque los controles de Q y oleadas pasan. Entre las entradas observadas figuran datos ausentes de unidades de jungla y variables globales de torres sin inicializar. Algunos errores de partículas pueden afectar solo a la presentación. Los avisos de scripts contienen muchas repeticiones y posibles alternativas de carga; su número bruto no equivale a igual número de defectos únicos. La prueba no acredita una partida limpia.

### Dos habilidades comparadas entre original y Jorge

Se usaron dos campeones separados por 200 unidades, los mismos datos y cinco segundos de simulación con pasos de 50 ms. Los niveles de habilidad se asignaron manualmente para aislar sus efectos; no se probó la progresión legítima de la partida.

| Habilidad y observación | Original | Jorge |
| --- | ---: | ---: |
| Garen R aceptada | Sí | Sí |
| Salud inicial del objetivo | 536,012 | 536,012 |
| Salud del objetivo al finalizar la escena de Garen R | 536,012 | 419,2486 |
| Proyectiles del lanzador observados en la escena de Ezreal W | 0 | 0 |
| Salud del objetivo al finalizar la escena de Ezreal W | 536,012 | 536,012 |

La comparación demuestra una mejora de Garen R en esa escena de Jorge. No certifica que su fórmula de daño sea la correcta para 4.20. La presencia de la clase de Ezreal W no produjo un proyectil ni daño observables en ninguno de esos dos escenarios.

### Reglas comunes comprobadas en Chronobreak

Con la cultura y el montaje corregidos, la propiedad que habilita la tienda está activa en la fuente, se desactiva al trasladar al campeón lejos y avanzar tres segundos, y vuelve a activarse al regresar. El código de compra exige esa propiedad. La prueba no es una transacción de compra realizada desde un cliente real.

El intento de subir la R de Ezreal al nivel 1 se rechaza y conserva el punto de habilidad, de uno a uno. Esta es una mejora concreta respecto a la ruta del original que resta el punto antes de saber si la mejora es válida.

Se examinó también el código de Flash: existe una discrepancia entre el ajuste del script y el enfriamiento de sus datos. Un intento de medirlo dinámicamente se rechazó porque el campeón aún tenía otra habilidad activa en el montaje. Por ello se mantiene como discrepancia estática, sin afirmar un fallo ejecutado de Flash.

### Compilación e inicialización de BrokenWings

Se recompiló desde fuente con SDK portátil oficial 10.0.404. La compilación terminó con cero errores y 2.178 advertencias. La consola cargó los ensamblados de scripts, el mapa 1 de esa versión y un Ezreal, y declaró estar lista.

La inicialización registró tres errores y 186 avisos: ausencia de `BuildingBlocksBase.opt.lua`, datos de personaje de `greatwraith` y una variable Lua de jungla `CAMPTYPE_OWLBEAR` sin inicializar. No se inició una partida ni se probaron recursos, combate u oleadas. El proceso de prueba terminó y el puerto quedó libre.

El resultado demuestra que el código público examinado es compilable y permite inicialización local, con incidencias visibles. No demuestra la cantidad de campeones funcionales que anuncia su documentación.

## Cuánto puede resolver de las reglas comunes

| Regla o sistema | Jorge / LeagueServer | Chronobreak | BrokenWings |
| --- | --- | --- | --- |
| Restricción de tienda | La ruta revisada conserva la ausencia de comprobación de zona. | Comprobación en código; propiedad de habilitación comprobada en la escena local. | Ruta de comprobación presente; no probada aquí. |
| Punto de habilidad tras mejora inválida | Mantiene el descuento previo a la validación. | Conservación del punto comprobada en ejecución. | Ruta corregida presente; no probada aquí. |
| Asistencias | Hay código añadido, pero no se encontró llamada a `ProcessKill` en la ruta normal revisada. | Gestión de muerte y recompensas con asistencias implementada; exactitud pendiente. | Ruta de asistencias implementada; exactitud pendiente. |
| Impactos y habilidades cargadas | Más habilidades, con carencias que siguen apareciendo en las escenas. | Contrato de impactos y actualización de habilidades cargadas más desarrollado. | Contrato de impactos presente; no probado aquí. |
| Oro de torres | Requiere validación de reglas. | Persiste una posible anomalía estática de reparto al incluir defensores en el divisor. | No evaluado funcionalmente. |
| Visión, sigilo y centinelas | Falta una batería funcional. | Hay una ruta de sigilo sospechosa por lectura y colisiones de nombres Lua; requieren reproducción específica. | Falta una batería funcional. |
| Coherencia con 4.20 | Mezcla observada de habilidades de distintas épocas. | Mezcla observada de datos 4.20 y scripts anteriores. | Objetivo distinto: 2011. |
| Paso, reinicio y semillas para RL | Conserva una entrada de actualización adaptable, sin demostrar reinicio completo ni determinismo. | Actualización interna y estado global; hace falta adaptador. | Bucle y estado global; hace falta adaptador. |

Por tanto, la reutilización puede evitar implementar de nuevo varias reglas comunes, pero la compatibilidad y la corrección deben demostrarse al integrar cada una. Tampoco se ha demostrado en estos candidatos una partida 5v5 completa, reproducible y libre de errores de simulación.

## Versiones de reglas y datos

Conectar un cliente 4.20 y utilizar sus nombres de habilidades no basta para reproducir su juego. Algunos proyectos incorporan scripts convertidos de versiones anteriores y los combinan con datos nuevos.

En Chronobreak se observaron ejemplos concretos:

- El Sion del paquete convertido tiene la pasiva y habilidades anteriores al rediseño, mientras los datos del personaje piden su kit renovado.
- El script de Flash ajusta el enfriamiento a 265 segundos, o 250 con una maestría antigua; los datos 4.20 incluidos indican 300. Smite también tiene un ajuste de 70 frente a 90 en sus datos. Estas discrepancias se identificaron en código; no se completó una prueba dinámica independiente de esos hechizos.
- Los 16 identificadores de maestrías de la plantilla no tienen una clase correspondiente localizada y el cargador usa un script vacío. Los numerosos scripts convertidos de maestrías usan identificadores de otra época.
- Annie dispone de pasiva y aturdimiento en el paquete convertido, pero sus bases de daño codificadas difieren de las del archivo de datos incluido. Es material reutilizable que necesita revisión numérica y funcional.

Las rutas y líneas exactas se conservan en las fichas de contenido. La referencia de validación debe ser una versión fijada de las reglas, con los datos oficiales disponibles y casos de comportamiento esperados.

## Adaptadores y precedentes de aprendizaje

### LoLGym y entrenamiento adversarial

[LoLGym](https://github.com/MiscellaneousStuff/lolgym/tree/3f72081cfb0ab61cc1c65406dca32b39247b57ce) es una envoltura Gym de PyLoL y del servidor LeagueSandbox-RL-Learning. Su revisión examinada es de octubre de 2021. Puede ser útil para aprender del diseño de acciones, observaciones, recompensas y episodios, pero hereda las mecánicas y carencias del servidor: no añade por sí mismo campeones, jungla ni reglas completas.

El entorno principal fija dos agentes y por defecto dos Ezreal. Los métodos `step` y `reset` delegan en PyLoL; en el servidor antiguo, el reinicio reaparece campeones sin reconstruir todo el mundo. Utiliza la API antigua de Gym y el entorno principal no declara los espacios estándar completos. Su vía prevista sin cliente gráfico es interesante para investigación local, aunque no se ha ejecutado este adaptador en esta revisión. El código configura el servidor y espera el puente Redis de su fork específico; necesita adaptación antes de conectarlo al servidor 2022.

La variante [jjlee0802cu/lolgym](https://github.com/jjlee0802cu/lolgym/tree/3dc1b8f07bec7da49fd40e38fe550744da30e0c8) incluye dos agentes PPO que se entrenan adversarialmente. Es un precedente práctico para una primera prueba de aprendizaje. El ejemplo inspeccionado es un duelo de Ezreal, no coordinación 5v5. Además, declara ocho acciones elegibles mientras el código para E ocupa índices posteriores que quedan fuera de ese espacio; no se observó una acción explícita de ataque básico en esa lista. Las victorias contra bots o humanos que anuncia el README son afirmaciones de sus autores, sin evaluación reproducida aquí.

### TLoL RL y cliente oficial

[TLoL-RL](https://github.com/MiscellaneousStuff/tlol-rl/tree/8b143d3bea91b379acf902f951e3f8550538573b) sigue otra vía: el adaptador Python se comunica con el cliente oficial mediante LCU, Redis y un proceso LView. Su revisión pública examinada es del 12 de febrero de 2023 y su autor lo sitúa en la temporada 13. El juego real aporta el motor y sus campeones; el repositorio no proporciona un simulador independiente ni un servidor 4.20. La compatibilidad con el cliente de 2026 no se ha comprobado.

El código público tiene carencias de la propia interfaz, además de depender del juego:

- El actor busca por defecto a Ezreal y un muñeco de entrenamiento. Extrae posiciones, pero `Features.transform_obs` solo entrega tiempo y acciones disponibles al agente.
- La disponibilidad de acciones se rellena con valores verdaderos fijos, sin comprobar los estados correspondientes.
- La orden `reset` del actor y el `restart` del controlador están vacíos. La recompensa de esa ruta se fija en cero y el ejemplo Gym utiliza un agente.
- El actor configura ocho observaciones por segundo. Eso no es una medición de latencia ni demuestra simulación acelerada o varios agentes coordinados.

El [scraper asociado](https://github.com/MiscellaneousStuff/tlol-scraper/blob/21a4c68f8f9b268b887ad6dec1e553dd1bf19d66/README.md) tiene fuente C++ pública y describe lectura externa de memoria. No se ha compilado ni ejecutado ese puente ni se ha iniciado sesión en ninguna cuenta para esta investigación. La integración técnica con el cliente oficial es una vía distinta que conviene explorar con Riot si llega a ser parte del proyecto.

La utilidad actual de TLoL-RL es servir de referencia de organización de la interfaz y de una posible conexión futura al juego real. No sustituye las mecánicas pendientes del Sandbox ni ofrece actualmente el control de tiempo, reinicio y observación que necesitamos para nuestro laboratorio autónomo.

### Otros precedentes y recuperación de habilidades

[PyLoL](https://github.com/MiscellaneousStuff/pylol) sirve para estudiar el puente de observaciones y acciones de un servidor antiguo. El código revisado se centra en dos jugadores y episodios cortos; no constituye una interfaz completa de 5v5. El reinicio del fork RL examinado reaparece campeones, sin reconstruir todo el mapa.

La lectura del fork RL de 2020 detecta defectos concretos: un filtro de visión comentado, resistencia mágica rellenada con armadura y maná de reaparición tomado de la vida máxima. El último está corregido en nuestro servidor posterior. Su contenido puede ayudar a completar habilidades, pero recuperar todo el motor reintroduciría problemas ya resueltos.

Se identificaron once pares de archivos con creación de proyectil en el código antiguo y una línea análoga comentada en el actual: Caitlyn R, Ezreal W, Gangplank Q, Kassadin Q, Lucian W, Lulu W, Nidalee Q, Olaf Q, Taric E, Teemo Q y Yasuo Q3. Son once candidatos de adaptación y prueba, no once arreglos automáticos; el contrato de eventos y los nombres de algunas habilidades también cambiaron.

[Riftgym](https://github.com/MiscellaneousStuff/riftgym/tree/d583a5dfb7109db936466c2c596e6cd7f954cec2) es una referencia pública más desarrollada para Gymnasium, TCP, PPO y partidas contra versiones anteriores del agente. El código publicado inspeccionado es de mayo de 2026, orientado a duelos y observaciones asíncronas: un paso puede devolver un estado anterior a la acción recién enviada. Varios duelos simultáneos no equivalen a coordinación de una partida 5v5.

Su autor describe después un [experimento 5v5 y simulación acelerada](https://miscellaneousstuff.github.io/2026/11/13/superhuman-league-of-legends-part-4-brokenwings-5v5.html) en un entorno de temporada 1 con restricciones. Es una pista relevante para nuestra investigación, pero los resultados son declarados por el autor y no se reprodujeron aquí. No se localizó el código público correspondiente al simulador rápido descrito en los repositorios consultados. El enlace anunciado al fork del servidor devuelve 404 sin credenciales; existe una imagen pública, pero sus publicaciones visibles de abril y mayo anteceden esos avances posteriores. No se descargó ni ejecutó esa imagen.

## Alternativas revisadas que no aportan una sustitución completa

| Proyecto | Resultado de la revisión |
| --- | --- |
| [MLXProjects / LSGameServer](https://github.com/MLXProjects/LSGameServer/tree/5fda44339fc7d68651ee449a2d07318df74307a6) | Sus árboles de reglas y scripts comparados son idénticos al original; no demuestra una ampliación de cobertura. |
| [cabeca1143 / GameServer](https://github.com/cabeca1143/GameServer/tree/8e6406ffa2889d1e383cc4b05f57f3e89a7d1b82) | Añade material de asistencias, con rutas de ejecución pendientes de verificar; elimina las referencias de los dos submódulos y las pruebas originales. |
| [Fefeyt / League_sandbox](https://github.com/Fefeyt/League_sandbox/tree/04b5d75411625667a7460d396cac352950600efc) | El cambio reciente observado afecta configuración, rutas y red; no añade la cobertura de campeones buscada. |
| [my-spells-testing](https://github.com/xxx3456789/my-spells-testing/tree/0f0a051d673b8cebbb4614ff73b1c8a4aa6adf44) y CustomLeagueSandbox | El envoltorio antiguo apunta a dependencias de microsoftv que devolvieron 404 en las consultas accesibles. No hay una base reproducible completa verificada por esa vía. |
| [Elyotna / IntWars](https://github.com/Elyotna/IntWars/tree/42ac75549f9837022a532c7d8c30a067209fdd38) | Conserva piezas Lua para 4.20, como Teemo W y Kassadin R, pero la cobertura es parcial y la API C++/Lua exige adaptación. Ezreal W y la pasiva examinadas tienen callbacks vacíos. |
| [Pazi / FoxEmu](https://github.com/mjssw/Pazi-s-League-of-Legends-Emulator/tree/a083006bf9a6d19e1570cb2ac85ef3af6ffa002c) | Ruta de prueba de un jugador fijo y cobertura de campeón muy escasa en el código examinado; no ofrece una ventaja demostrada para el juego completo. |
| [Nisalon / IntWars](https://github.com/Nisalon/IntWars/tree/399e96a8cb28901dd9d061627fa0dc20669ec9fd) | Base histórica de 2012, sin ventaja demostrada para nuestro objetivo. |
| [Skinz3 / Legends](https://github.com/Skinz3/Legends/tree/10f853c3b06da6ffeb47a8b2f64bfbd2e3034d83) | Prototipo 4.20 con scripts referenciados que no aparecen en el árbol inspeccionado y métodos de torres, súbditos o jungla pendientes. |
| [LeagueOfLegendsV2](https://github.com/Louisdelez/LeagueOfLegendsV2/tree/eae44f9e8cb8ac951622b6393de12ab2955f20c3) | Los 95 scripts de campeones de su carpeta 4.20 coinciden con el original; los 248 de contenido coinciden tras normalizar espacios. La configuración de esa carpeta declara 7.13 y los componentes de reglas comparados son idénticos entre ambas carpetas. La línea 16.6 admite limitaciones de paquetes de juego y simplifica habilidades. |
| [LeagueEmulatorJS](https://github.com/Karmel0x/LeagueEmulatorJS/tree/5ddbe5fd54bb489440ae496f23e86d7c8e78cbbb) | Servidor experimental en TypeScript; el README reconoce falta de flujo de juego y las muestras de coste, enfriamiento y habilidades usan pendientes o simplificaciones. |
| [RiotZed](https://riotzed.lol/progress/) | Reconstrucción del cliente Mac 4.17, no un servidor completo identificado. La coincidencia de funciones anunciada no acredita enlazado, ejecución ni juego funcional. |

Las revisiones y sus rutas quedan fijadas en los enlaces. La búsqueda no garantiza haber localizado todos los proyectos o ramas existentes; permite priorizar las alternativas públicas inspeccionadas sin confundir actividad reciente con madurez.

## Procedencia y condiciones de reutilización

Los proyectos declaran licencias distintas y algunos describen scripts originales extraídos o convertidos y antecedentes de filtraciones. Esa descripción procede de sus propios repositorios; esta investigación no determina los derechos sobre cada archivo.

Antes de convertir un paquete completo en la base compartida del proyecto, habrá que registrar la procedencia de motor, datos y scripts por separado. Tu contacto en Riot puede ayudar a aclarar qué materiales y entorno de investigación tendrían encaje para una colaboración. Esta cuestión no cambia los resultados técnicos observados, pero sí importa al decidir qué contenido incorporar.

## Próxima fase que justifica la investigación

El resultado aconseja una consolidación controlada de componentes. La referencia debe seguir siendo una versión concreta del juego, y cada mejora debe incorporarse junto a un caso que pruebe su comportamiento.

1. Crear una comparación de integración entre la copia actual y Jorge para un conjunto representativo de kits, conservando los datos 4.20 como referencia. Garen R es un primer caso demostrado; Sion es un caso que obliga a corregir o excluir contenido de otra época.
2. Trasladar las correcciones comprobadas de Chronobreak a las reglas compartidas y añadir casos de tienda, puntos, impactos, asistencia y recompensas. Probar también casos negativos y secuencias completas, no solo propiedades aisladas.
3. Resolver los desajustes de versión antes de ampliar el número de campeones: pasivas, maestrías, objetos, invocadores, datos base y hechizos auxiliares.
4. Validar primero diez kits, dos por rol, en partidas 5v5 sin duplicados, con jungla, visión, objetivos, muerte, reaparición y victoria por nexo. Incorporar después un tercero por rol hasta cerrar quince kits y sus interacciones. Variar rivales, composiciones, lados y compañeros, reservando condiciones para evaluación fuera del entrenamiento correspondiente.
5. Separar esa validación de juego del adaptador RL: paso fijo, observación filtrada por visión, acciones legales, reinicio completo, semillas y aislamiento entre partidas.

La elección definitiva de base se justifica cuando una alternativa supera esta batería con menos reparación y mantenimiento. El mayor ahorro identificado es reutilizar comportamientos concretos y contrastados; el mayor riesgo técnico es importar reglas de otra época bajo nombres que parecen correctos.

## Evidencia reproducible conservada

El proyecto conserva las revisiones, matrices, código de las pruebas y registros en su directorio de investigación local. Los resúmenes destinados a revisión se entregan junto a este informe como `evidencia-investigacion-entornos.json` y `comparativa-habilidades.json`.

Las pruebas usan SDK portátiles verificados contra metadatos oficiales y no requieren un cliente gráfico. Los procesos de servidor utilizados se detuvieron. No se ha medido entrenamiento, fuerza competitiva, rendimiento 5v5 representativo ni equivalencia completa con el servidor de Riot.
