# Randuin y Spirit Visage 4.20

Ejecutar desde la raíz de GameServer después de la compilación común del núcleo:

```powershell
& $dotnet build tools/StrategicItemTests/Tank/Tank.csproj -c Release -p:BuildProjectReferences=false
& $dotnet tools/StrategicItemTests/Tank/bin/Release/net6.0/Tank.dll tools/StrategicItemTests/Tank/config.json $randuinResults 64370 randuin
& $dotnet tools/StrategicItemTests/Tank/bin/Release/net6.0/Tank.dll tools/StrategicItemTests/Tank/config.json $visageResults 64371 visage
```

Resultados: DLL cargada y SHA-256, referencia independiente y SHA-256, estadísticas y oro esperados de Riot, comprobaciones nombradas, errores del compilador de scripts y estado global. Los JSON fallidos deben conservarse separados de los finales.

`Run-Suite.ps1 -DotnetPath $dotnet -OutputDirectory $newDirectory -StartPort 64370 -ExpectedEngineSha256 $hash` compila únicamente el fixture en Release con `BuildProjectReferences=false`, verifica la DLL copiada y ejecuta ambos escenarios. Rechaza resultados existentes y devuelve error si falla cualquier escenario o hash. El directorio recibe `randuin.json`, `visage.json`, los logs y `suite.json`.

`sources/sha256.json` fija las copias primarias de Riot y los donantes antiguos. `docs/strategic-tank-420.md` documenta la inferencia histórica del tiempo de Cold Steel y por qué las curaciones de aliados no se amplifican antes de 5.13. Las pruebas usan tienda, ataques y activos reales, además de entradas nativas de daño y curación para aislar interacciones. No sustituyen la lógica de objetos por clases falsas ni incluyen sus constantes como referencia.
