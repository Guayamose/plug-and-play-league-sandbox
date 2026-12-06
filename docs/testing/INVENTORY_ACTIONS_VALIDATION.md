# Inventario y activos por slot

La aceptación usa `tools/InventoryActionTests`, un proceso nuevo de mapa 11 y semilla 420. Compra y vende mediante los handlers reales; usa `HandleCastSpell` y `HandleSwapItems`, además de verificar la ruta pública de `InventoryManager.SwapItems` sin repetir el owner. El JSON registra el SHA-256 de la DLL realmente cargada. Los casos no certifican todos los efectos de los 235 objetos inventariados.

La ejecución de aceptación D2 aprobó **36/36 comprobaciones**, salió con código cero y no registró errores de compilación ni de ejecución de scripts. El harness se compiló en Release con `--no-dependencies`; se comprobó que su DLL copiada y la DLL realmente cargada tenían SHA-256 `8638D00D55E4093D20A09D181C25D92AFD23F20B0B490E755241038D7E0CE917`. No fue necesario cambiar código después de esta ejecución; la ruta queda congelada en ese snapshot.

Evidencia del workspace de ejecución: `work/league-sandbox/inventory-actions-after-D2.json` y `inventory-actions-comparison.json`. La comparación conserva las catorce comprobaciones mecánicas que fallaban en D1 y pasan en D2. Los cuatro casos de Culinary se añadieron después de la ejecución anterior de 32 casos y pasan en D2.

## Defectos reproducidos

El snapshot anterior `D1E5240386C3D22DCD5E00BC7EE66DE362075496DDB60705F02750B9E00C9B16` pasó 17 de las 32 comprobaciones. Catorce fallos mecánicos mostraron asociación incorrecta de activos por nombre, metadatos de slot después del swap, listeners activos tras vender, estado heredado al recomprar y consumo incorrecto. La comprobación restante detectó errores de compilación de contenido nuevo contra esa DLL anterior; ese resultado global se considera inválido como aceptación, no una regresión atribuida al inventario.

Ejemplos concretos del antes:

- Comprar dos Ghostblade, ID 3142, descontaba correctamente 5400 de oro y añadía 60 de AD, pero el segundo slot no contenía su activo `YoumusBlade`. Una petición al segundo slot podía lanzar un `BaseSpell` sin efecto y bloquear el uso posterior.
- Mover el primer objeto al slot 4 dejaba su `CastInfo.SpellSlot` en 6. El swap directo del manager movía los objetos sin mover sus hechizos.
- Tras vender un activo, un listener de su script seguía ejecutándose. Tras vender la última copia, ocurría lo mismo con un listener del pasivo. Recomprar conservaba cooldown y cero cargas del activo anterior.
- Comprar dos pociones de salud y usar una consumía ambas: el script retiraba una en `PreCast` y el handler volvía a consumir por nombre.

La evidencia anterior se conserva en `work/league-sandbox/inventory-actions-before.json` dentro del workspace de ejecución.

## Contrato de la reparación

Cada objeto con activo instala una instancia de `Spell` y de script en su propio slot. La compra de otra copia no reutiliza una instancia encontrada por nombre. Añadir un stack a una instancia existente conserva su activo, cooldown y cargas.

El inventario recuerda su owner al recibirlo en una inserción. Sus swaps de slots ordinarios mueven tanto los objetos como las mismas instancias de hechizo, actualizan `CastInfo.SpellSlot` y mueven la máscara de habilitación. No recrean hechizos ni vuelven a activar scripts; conservan el owner, cooldown, ammo y estado. El handler delega esa operación una sola vez y rechaza slots de trinket, slots inválidos y peers desconocidos antes de mutar.

El uso de un activo se liga al objeto exacto del slot solicitado. Un contexto de duración limitada permite que los scripts heredados que llaman `Inventory.GetItem(spell.SpellName)` resuelvan ese objeto, incluso cuando hay otro con el mismo nombre. El handler consume sólo si el objeto sigue presente con el mismo número de stacks; no duplica una retirada ya hecha por el script. La retirada del hechizo se difiere hasta salir de `Cast`, evitando destruir su estado en mitad de `PreCast`.

Vender o consumir la última unidad sustituye su activo por `BaseSpell`, deshabilita el slot y desactiva su script y listeners. Un pasivo único por ID permanece mientras exista otra copia; retirar la última elimina sus listeners y su modificador. Los stats ordinarios se retiran por cada stack consumido o vendido.

La compra tiene una entrada explícita `AddPurchasedItem`. Rechaza el `InStore=0` del template solicitado y transforma la poción 2003 al ID indicado por `Stats.HealthPotionUpgradeItemId`, si existe esa fuente. La tienda conserva el precio del objeto originalmente solicitado; añadir el modificador no entrega ningún objeto. `AddItem` sigue siendo la primitiva para colocaciones y grants del servidor y no implica una compra. La regla de Culinary usa 2010 y sus efectos residen en `ItemSpells.ItemMiniRegenPotion`, no en el contenedor de inventario. `InStore` no se considera por sí solo prueba de pertenencia al catálogo SR 4.20: las exclusiones de objetos retirados requieren la evidencia del catálogo.

## Casos y límites

La batería compra dos Ghostblade y lanza cada activo mientras el otro está en cooldown. Verifica swap con slot vacío, swap entre copias y la ruta directa del manager, incluyendo identidad, metadatos, cooldown, ammo y máscara. Un fixture de ammo cero comprueba conservación de un estado válido de agotamiento; no afirma que Ghostblade tenga un sistema histórico de varias cargas.

La prueba de consumo apilado usa compras normales de pociones. La prueba con dos instancias consumibles del mismo nombre utiliza además `AddItemToSlot`, la API explícita de colocación del servidor: comprueba la asociación por slot, sin afirmar que la tienda normal permita dividir ese stack de esa forma.

La batería también comprueba callbacks después de venta, retirada del pasivo al vender la última copia, recompra fresca, inventario lleno, oro insuficiente y rechazo de un activo vacío. Captura errores de ejecución y compilación de scripts; cualquiera de ellos invalida la ejecución.

Se añadieron cuatro comprobaciones de la ruta de compra transformada: ausencia de objetos gratuitos al aplicar la fuente, conservación del precio original de la poción, rechazo de la compra directa de 2009/2010 y retorno a la poción normal al retirar la fuente. Estos cuatro casos amplían a 36 la batería; la ejecución anterior de 32 casos corresponde al estado anterior a esta integración.

No se han implementado aquí efectos de contenido ausentes, grupos de cooldown compartidos entre objetos, ni reglas de unicidad distintas del pasivo por ID ya existente. El catálogo y su fidelidad histórica se mantienen por separado. Tampoco se migra una partida guardada con aliases de hechizos creados por una versión anterior: las pruebas y episodios crean mundos nuevos.

## Catálogo histórico visible

El guard `InStore` expresa el dato cargado, no una reconstrucción completa de disponibilidad en SR 4.20. La política auditada `tools/SharedContentTests/scope-overrides-420.json` mantiene separados:

- Retirados confirmados o reemplazados como familia por las notas oficiales: 1057, 3005, 3123, 3131, 2037 y 2039. Algunos datos locales aún conservan `InStore=1`.
- Árbol de jungla anterior, clasificado como reemplazado mediante la inferencia explícita del overhaul: 1080, 3106, 3154, 3160, 3205, 3206, 3207 y 3209.
- Adquisición SR no confirmada: 2009, 2050 y 2052. El rechazo de compra directa de 2009 se prueba por `InStore=0`; no se inventa una concesión gratuita.

Esta reparación no añade un bloqueo por esa lista ni borra entradas del inventario auditado. Tampoco convierte los resultados de QA en algoritmos, recompensas o políticas de entrenamiento: las acciones y sus resultados permanecen como datos observables para el usuario.

## Límite del reembolso de venta

La tienda conserva el cálculo fraccional `TotalPrice * SellBackModifier`. No se ha acreditado una regla histórica única para convertirlo al entero mostrado por Data Dragon: los casos auditados incluyen 875 × 0,7 = 612,5 frente a 613 publicados y 325 × 0,7 = 227,5 frente a 227 publicados. En esos ejemplos la diferencia es de 0,5 de oro; la presentación entera puede diferir en una unidad según cómo se muestre el saldo. Es una limitación de fidelidad declarada, sin garantía general de redondeo ni afirmación de equivalencia exacta con el servidor de Riot. Los tests de transacción comprueban el cálculo local y la retirada del objeto; no convierten los valores enteros publicados en una regla de motor inventada.

La corrección de Doran's Ring (1056) elimina una bonificación manual redundante: el dato `FlatMPRegenMod=0.6` ya aporta la regeneración. La regresión de carga y compra comprueba 0,6 por copia y 1,2 con dos copias; no modifica Doran's Shield (1054).
