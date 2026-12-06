# Objetos de tanque terminados 4.20

Alcance deliberadamente limitado: **3110, Frozen Heart**. No incorpora entrenadores, políticas ni recompensas.

Fuentes: [Riot Data Dragon 4.20.1](https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/item.json), copia independiente en `work/league-sandbox/shared-content/item-4.20.1.json`, y datos versionados de `Content/LeagueSandbox-Default/Items/3110/3110.json` para `EffectRadius=700`. Riot describe +100 armadura, +400 maná, +20% reducción de enfriamiento y aura única que reduce 15% la velocidad de ataque enemiga. Coste total 2450; venta 1715.

El inventario aplica armadura y maná por copia. El script aplica una sola reducción de enfriamiento de 20% por propietario. Cada objetivo mantiene una sola aura; comprueba todas las fuentes vivas dentro de 700 unidades de centro a centro. Dos copias o dos propietarios no duplican el aura. Alejarse, vender el último objeto o morir elimina el efecto, manteniéndolo si queda otra fuente válida. Reaparece al volver al radio tras una reaparición. No afecta a aliados, torretas ni wards.

La prueba usa el servidor real, compra y venta mediante la tienda, ticks del juego, ataques normales y daño/muerte/reaparición del motor. Comprueba estadísticas, mejora desde Glacial Shroud, duplicados, dos fuentes, límites 699/701, equipos, venta y muertes. También mide intervalos entre ataques normales para comprobar que la reducción afecta a los ataques ejecutados.

Ejecutar desde la raíz del repositorio con el SDK portátil, después de la compilación común coordinada:

```powershell
& $dotnet build tools/FinishedTankItemTests/FinishedTankItemTests.csproj -c Release -p:BuildProjectReferences=false
& $dotnet tools/FinishedTankItemTests/bin/Release/net6.0/FinishedTankItemTests.dll tools/JungleItemTests/config.json $results 62410
```

`$dotnet` debe apuntar al `dotnet.exe` del SDK; `$results` al JSON de evidencia. La prueba registra la ruta y SHA-256 de la biblioteca realmente cargada y falla ante cualquier error de scripts. Los intentos fallidos iniciales se conservan en `work/league-sandbox/resume/finished-tank`.

Aceptación al reanudar: **26/26 comprobaciones**, cero errores de scripts, `results-05.json`; biblioteca D2b SHA-256 `0FB1E79F3B662B4EF74ED62B472B277E06D6CAD64816DF2053A4D31C0C8C67F7`. Intervalo real medido entre ataques: 1530 ms sin aura, 1790 ms con aura (tolerancia de cuantización de ticks). La prueba normaliza el crecimiento de velocidad de ataque por niveles ganados durante las muertes de sus fixtures; no modifica los atributos mientras hay buffs activos.

Esta ficha y su arnés conservan la aceptación histórica de la familia **3110**; no son las pruebas de Spirit Visage. En esa etapa Spirit Visage 3065 estaba excluido por la falta de una API de amplificación. Esa limitación ha quedado superada: el núcleo distingue autocuración de curación externa y la implementación está en `Content/LeagueSandbox-Scripts/Items/Passives/StrategicTank420.cs`, con sus pruebas propias en `tools/StrategicItemTests/Tank`. Amplifica autocuración, regeneración, robo de vida y vampirismo un 20% único, y conserva el CDR ordinario por copia; las curaciones de aliados no reciben el beneficio posterior de 5.13. Véanse `docs/strategic-tank-420.md` y `docs/testing/STRATEGIC_ITEMS_420.md` para fuentes, límites y estado de la aceptación ligada al runtime y Content finales. Warmog 3083 continúa fuera del catálogo; esta ampliación no lo implementa.

La migración actual de Frozen Heart al grupo nativo de ralentización conserva una sola aura por objetivo y permite composición multiplicativa con Cold Steel. La regresión final R5 pasa **26/26**, cero errores, sobre `3AE91AEC584B9572AEAE43BFC5FC8DE091C05A6253AFD9CB8DC8AC012B9711AB`, con Content estable `ede06674083d8b4d2f62fae9977175a98b71a3050960ed02e1153d281a3ec101`. Evidencia: `work/league-sandbox/critical/final-r5/items-new-and-legacy/legacy-tank-family-acceptance.json`. La prueba de 3110 no acredita el catálogo histórico completo ni todas las combinaciones posibles.
