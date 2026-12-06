# Pruebas de campeones de medio 4.20

Compilar una vez, en la ventana coordinada con las demás herramientas:

```powershell
dotnet build tools/ChampionTests/mid/MidChampionTests.csproj --configuration Release
```

Ejecutar la batería genera perfiles aislados de cuatro campeones, sin runas,
talentos ni oleadas. Las dos copias azules del campeón permiten comprobar que
las pasivas no comparten estado; los dos objetivos morados usan Ryze sin script
para evitar que una pasiva de regeneración contamine las medidas.

```powershell
./tools/ChampionTests/mid/Run-MidTests.ps1 -DotnetPath dotnet -ResultsDirectory ./tools/ChampionTests/mid/work
```

El script de ejecución no compila. Cada caso inicia un proceso y un único mundo
de servidor. La entrada directa es:

```text
MidChampionTests <config.json> <results.json> <port> [case]
```

El cuarto argumento `list` descubre los nombres de casos del campeón del perfil.
Sin cuarto argumento ejecuta `<campeón>.q`. El JSON contiene `checks`,
`failed_checks`, `passed_all`, tiempo simulado y lista de casos. Un fallo devuelve
código distinto de cero. Los errores de scripts capturados por log4net invalidan
el caso aunque la excepción haya sido absorbida por el motor.

Los helpers de preparación normalizan estadísticas y colocan unidades. Las
pruebas lanzan mediante `CastSpellRequest` y avanzan `Game.Update` en pasos de
25 ms, de modo que coste, enfriamiento, scripts, proyectiles, daño, muerte,
controles y temporizadores recorren el servidor real. `Learn` configura rangos
directamente como parte del fixture; estas pruebas no acreditan experiencia ni
la legalidad del proceso de aprendizaje. `Ready` reinicia enfriamiento y estado
únicamente cuando el caso declara preparar otra situación. `Place` no revive
ni elimina pasivas; `ClearTarget` desactiva buffs solamente para limpiar un dummy.

Los snapshots oficiales usados para las fórmulas están en `references`, junto
con sus URLs y hashes SHA-256. El manifiesto y las fichas de aceptación deben
distinguir casos ejecutados, fidelidad histórica contrastada y huecos pendientes.
Una prueba focal de habilidad no acredita una partida 5v5 completa.
