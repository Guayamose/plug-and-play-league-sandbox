# Zhonya y Locket: rama táctica 4.20

Implementación acotada de 3157 y 3190 para el motor local; no afirma fidelidad universal ni que el entorno esté preparado para entrenamiento 5v5 completo. No modifica algoritmos ni recompensas.

La referencia primaria es Riot DataDragon 4.20.1, conservada íntegra y como selección independiente en `tools/StrategicItemTests/Utility/sources/`. `sha256.json` fija todos los archivos y `provenance.json` identifica URL, donante y commit. El donante es Chronobreak `6dcac298fb641547f69d4a9d8c5160165484e7a2`, archivos de cliente 4.20, utilizados para cotejo de datos, no como oráculo de las pruebas.

| Objeto | Contrato primario 4.20 |
|---|---|
|3157 Zhonya|3300 oro, venta 2310, 120 AP, 50 armadura; estasis 2,5 s, invulnerable e intargeteable; impide movimiento, ataques, habilidades y otros objetos; 90 s de enfriamiento sin reducción por CDR.|
|3190 Locket|2800 oro, venta 1960, 400 HP, 20 MR, 10% CDR por copia; aura Legion 20 MR y 75% regeneración base en 1200 unidades; escudo 50 + 10 por nivel durante 5 s, 60 s de enfriamiento sin reducción por CDR.|

El aura se aplica al portador y unidades aliadas vivas, incluidos súbditos, y se retira al salir del alcance, morir o desaparecer la última fuente. No se duplica con varias fuentes. Las estadísticas planas por copia se conservan; el 10% CDR se carga mediante la corrección nativa de datos 3190 del motor común. El escudo usa instancias nativas que absorben daño real posterior a mitigación, caducan en tiempo simulado y preservan escudos ajenos. El buff de estasis posee sus estados, de modo que la caducidad no borra estados independientes aplicados por otros efectos.

Hay límites históricos explícitos. DataDragon no expresa el radio del activo de Locket: se implementan 600 unidades y se comprueba ese comportamiento, pero falta corroboración primaria independiente del radio efectivo. El cliente IronStylus contiene CastRadius700 junto con datos de Nidalee/Takedown claramente heredados y no se toma ese campo como prueba del radio real. Se implementa `max(nivel del portador,nivel del receptor)`, cambio histórico 4.10 cuyo original Riot no se pudo recuperar en esta ejecución; el texto 4.20 no especifica el sujeto del nivel. Las interacciones especiales históricas entre dos portadores de Legion y Aegis 3105 siguen sin validarse. Estas limitaciones impiden presentar todos los detalles de Locket como certificación histórica independiente.

`UtilityTests` ejercita compra/venta por handlers reales, lanzamientos, enfriamientos, daño, absorción/caducidad, bloqueo y recuperación de acciones, aura móvil, fuentes paralelas, súbditos, inventarios duplicados y retirada. Las expectativas de precio/estadísticas provienen de la selección primaria fijada, no del código del objeto. Cada resultado identifica ruta y SHA256 del ensamblado del motor realmente cargado, hashes de referencias y metadatos de expectativas. La aceptación final R5 figura abajo; los intentos fallidos permanecen separados.

Ejemplo desde la raíz del repositorio con el SDK fijado:

```
dotnet build tools/StrategicItemTests/Utility/UtilityTests.csproj -c Release -p:BuildProjectReferences=false
dotnet tools/StrategicItemTests/Utility/bin/Release/net6.0/UtilityTests.dll tools/StrategicItemTests/Utility/config.json utility-zhonya.json 64420 zhonya
```

Los argumentos finales deben separarse: ruta del resultado, puerto 64420 y escenario `zhonya` o `locket`. El motor común debe estar ya compilado para que la prueba use los mismos ensamblados finales.



La aceptación final R5 pasa **27 comprobaciones de Zhonya y 34 de Locket**, sin errores de scripts. Motor realmente cargado `3AE91AEC584B9572AEAE43BFC5FC8DE091C05A6253AFD9CB8DC8AC012B9711AB`. La atestación conserva antes/después los 6304 archivos de Content con huella `ede06674083d8b4d2f62fae9977175a98b71a3050960ed02e1153d281a3ec101`. Resultados: `work/league-sandbox/critical/final-r5/items-new-and-legacy/Utility/{zhonya.json,locket.json,suite-results.json}`, ligados al envelope común por comprobaciones nombradas y fuentes independientes. Los límites históricos indicados arriba siguen vigentes; los intentos previos permanecen separados.

`tools/StrategicItemTests/Utility/Run-Suite.ps1` ejecuta la familia completa mediante una sola invocación, exige una carpeta de salida nueva y verifica que el DLL copiado coincide con el motor común Release. Produce `zhonya.json`, `locket.json` y `suite-results.json`; falla si cualquiera de los procesos o comprobaciones falla. `check-id-map.json` asigna los nombres exactos de comprobaciones a cada ID y `expectations.json` conserva las expectativas primarias para el generador del catálogo.
