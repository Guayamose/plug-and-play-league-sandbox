# Morellonomicon 4.20: ruta terminada de AP y maná

Alcance: **3165**. Completa la ruta de daño mágico, regeneración de maná y reducción de enfriamiento para Annie, Brand y Veigar; añade una respuesta contra curación. No añade políticas, entrenadores ni recompensas.

La referencia primaria es [Riot Data Dragon 4.20.1](https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/item.json), conservada como selección independiente en `tools/StrategicItemTests/Mage/sources/riot-3165-4.20.1.json`. La copia local original y cada snapshot tienen SHA-256 en `sources/sha256.json`. Riot especifica 80 AP, 100% de regeneración base de maná, 20% de reducción de enfriamiento, coste total 2100 y venta 1470. El CDR es un atributo ordinario por copia; el inventario lo importa junto a AP y regeneración. La pasiva se instala una vez por propietario aunque existan dos copias.

El daño mágico a un campeón enemigo que queda bajo el 40% de su vida máxima aplica cuatro segundos de Heridas Graves: reduce a la mitad la curación y regeneración recibidas. El control de umbral ocurre tras descontar la vida del impacto. Exactamente 40% no cumple la condición. La referencia de 4.20 especifica **50% durante cuatro segundos**; no se usan los valores de versiones modernas. El buff renueva su duración ante impactos posteriores y utiliza la composición de reducciones del motor para evitar que dos Heridas Graves se sumen.

El cliente antiguo `3165.lua` de BrokenWings/skelsoft, revisión `ea2c203afb329360c8ea81b084aab55fca6b48af`, aún contiene la mecánica anterior RitualStaff/FiendishCodex. Se conserva como snapshot **rechazado** para esta implementación; no se toma su código ni se usa para afirmar fidelidad a 4.20. Data Dragon contiene directamente los números y las condiciones necesarios para esta pasiva.

`tools/StrategicItemTests/Mage` usa tienda y reloj reales, lanzamientos reales de Disintegrate de Annie, daño nativo, curación propia/externa y regeneración natural observada. Comprueba el cruce del umbral, su límite exacto, duración, tipos de daño, equipos, campeón frente a súbdito, duplicados, venta y mejora desde Fiendish Codex. Sus expectativas numéricas se fijan desde la selección primaria, no desde los scripts del servidor. Cada resultado registra el SHA-256 de la biblioteca realmente cargada. Los escenarios no demuestran todos los cruces de kits ni una partida continua completa.

Después de la compilación común coordinada:

```powershell
& $dotnet build tools/StrategicItemTests/Mage/StrategicMageItemTests.csproj -c Release -p:BuildProjectReferences=false
& $dotnet tools/StrategicItemTests/Mage/bin/Release/net6.0/StrategicMageItemTests.dll tools/FinishedAttackItemTests/config.json $results 64470
```

Aceptación final R5: **30/30 comprobaciones**, cero errores de scripts. Motor realmente cargado `3AE91AEC584B9572AEAE43BFC5FC8DE091C05A6253AFD9CB8DC8AC012B9711AB`. La atestación conserva antes/después los 6304 archivos de Content con huella `ede06674083d8b4d2f62fae9977175a98b71a3050960ed02e1153d281a3ec101`. Resultado: `work/league-sandbox/critical/final-r5/items-new-and-legacy/Mage/morello.json`; el envelope común conserva las comprobaciones por ID y el hash de la selección primaria. La interpretación del orden del umbral sigue explícita en la matriz de procedencia.
