# Contrato de implementación del plantel 4.20

La implementación está autorizada por el usuario desde el 19 de noviembre de 2026. El objetivo es Grieta 5v5 local con quince campeones, completando primero diez. La presencia de código no acredita un kit completo.

| Rol | Primera entrega | Ampliación prevista |
| --- | --- | --- |
| Top | Garen, Malphite | Darius |
| Jungla | Amumu, Warwick anterior al rediseño | Xin Zhao |
| Medio | Annie, Brand | Veigar anterior al rediseño |
| Tirador | Ezreal, Ashe con Frost Shot | Tristana con Detonating Shot |
| Apoyo | Leona, Janna | Blitzcrank |

## Referencia y procedencia

- Referencia del servidor: 4.20.0.315; los datos oficiales Data Dragon 4.20.1 sirven de contraste puntual, no contienen toda la lógica de cada habilidad.
- Fuente de datos local: `Content/LeagueSandbox-Default` fijada por el submódulo. Leer CharData y SpellData antes de introducir constantes o fórmulas.
- Donantes investigados: Jorge `74f9720dd1873385ecf3cf56cfaedad516b180f7` y Chronobreak `6dcac298fb641547f69d4a9d8c5160165484e7a2`.
- Conservar avisos de autoría y registrar archivos/fórmulas adaptados por campeón. Jorge tiene GPL-3.0-or-later en GameServerLib y carece de licencia independiente localizada para el paquete de scripts. Chronobreak declara AGPL v3 en raíz y licencias por componente. La procedencia de datos y scripts se registra por separado.
- Las referencias a Chronobreak Converted sí ejecutan mediante su contrato convertido. En esta base hay que adaptar explícitamente ese contrato; copiar nombres no basta.

## Propiedad de archivos y coordinación

Cada responsable modifica exclusivamente los directorios `Characters/<campeón>` y `Buffs/<campeón>`, pruebas propias bajo `tools/ChampionTests/<rol>` y su ficha `docs/champions/<rol>.md`. No modificar BaseSpell, APIs, Game, Champion, Spell, Buff ni clases comunes sin coordinar con el integrador.

Las compilaciones de proyectos con referencias al servidor comparten salidas. Coordinar una sola ventana de compilación con el integrador. No detener otros procesos ni revertir cambios de otros responsables.

## Contratos de comportamiento

- Pasivas por instancia, sin estado mutable estático compartido entre campeones o lanzamientos.
- Tiempo en milisegundos de `OnUpdate` o `CreateTimer` simulado; sin Task, Thread.Sleep o temporizadores de reloj real.
- Azar de juego a través de `ApiFunctionManager.RandomInt` o la fuente de Game, sin `new Random()` en scripts.
- Impactos mediante el contrato y listeners reales. `ApplyEffects` no es un callback automático de esta base.
- Usar `Buff.SetStatusEffect` para controles temporales; evitar reactivar flags globales al expirar un efecto mientras persisten otros controles.
- Escudos reales: el responsable del motor está incorporando `AttackableUnit.AddShield(amount, durationSeconds, ShieldType)` y `RemoveShield(handle)`. Coordinar la firma; una partícula no sustituye absorción de daño.
- Toda habilidad valida rango, nivel, objetivos y estados; no ejecutar un efecto dos veces por múltiples callbacks o sectores.
- Respetar muerte, limpieza de listeners, acumulaciones, renovaciones, interrupciones y expiración. Las discrepancias históricas se documentan como pendientes, sin etiquetarlas como verificadas.

## Evidencia de aceptación por campeón

1. Inventario de pasiva, Q/W/E/R, hechizos auxiliares y unidades invocadas, con fuentes y reglas por rango.
2. Compilación de scripts y ejecución mediante el servidor real, no solamente llamadas directas a funciones de daño.
3. Casos positivos y negativos de lanzamiento; coste, enfriamiento, objetivos, daño/curación/escudo/CC y expiración verificables.
4. Pasiva, varios lanzamientos e instancias, ataques potenciados, muerte y al menos las interacciones relevantes con otros efectos.
5. Mantener separados `implementado`, `probado` y `fidelidad histórica contrastada`; declarar huecos materiales restantes.

Las partidas completas con composiciones variadas y la batería cruzada cierran la integración posterior. Un duelo exitoso no certifica todas las interacciones de un kit.
