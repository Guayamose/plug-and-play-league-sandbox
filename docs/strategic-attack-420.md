# Rutas físicas terminadas 4.20

Trinity Force (3078) y Blade of the Ruined King (3153) amplían las rutas de los quince campeones. Son implementaciones originales del conjunto acotado descrito aquí; no certifican equivalencia completa con Riot.

## Fuentes retenidas

La autoridad numérica es [Riot Data Dragon 4.20.1](https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/item.json), conservada completa y por IDs en `tools/StrategicItemTests/Attack/sources/`. `sha256.json` fija las copias originales y seleccionadas. Trinity: 30 AD, 30 AP, 30% AS, 10% crítico, 8% MS, 250 HP, 200 maná; precio 3703 y venta mostrada 2592. BotRK: 25 AD, 40% AS, 10% lifesteal; precio 3200 y venta 2240.

La ventana Spellblade de 10 segundos y captura del AD base se contrastan con [BrokenWings/skelsoft](https://gitgud.io/skelsoft/brokenwings/-/tree/ea2c203afb329360c8ea81b084aab55fca6b48af), commit `ea2c203afb329360c8ea81b084aab55fca6b48af`, archivo 3078.cs retenido. Su ralentización aleatoria pertenece a otra época y se descarta frente a Rage oficial 4.20. Del archivo cliente [Chronobreak](https://github.com/Shadoukita/Chronobreak/tree/6dcac298fb641547f69d4a9d8c5160165484e7a2), commit `6dcac298fb641547f69d4a9d8c5160165484e7a2`, `ItemSwordOfFeastAndFamine.ini/.lua`, se conservan selección de campeón enemigo, alcance de 450 y supresión de disparo de habilidades. Su cooldown de 60 s es antiguo: se sustituye por 90 s oficiales. El rango de 450 es corroboración cliente histórica; DataDragon no declara el rango. Los donantes son contexto histórico secundario, nunca autoridad para contradecir 4.20.

## Comportamiento

Spellblade suma 200% AD base después de multiplicar crítico, con 1,5 segundos de cooldown compartido con Sheen. El marcador del cooldown sobrevive a venta/cambio de objeto durante su duración. Dos copias aportan atributos ordinarios pero un único proc; Trinity tiene prioridad sobre Sheen. Ezreal Q usa el evento nativo de onhit. La venta elimina preparación, listeners y Rage de la última copia. Rage da 20 MS en ataques y 60 al matar durante 2 segundos, mitad para ranged. Un ataque no reemplaza el beneficio de muerte por uno menor.

BotRK suma 8% de vida actual antes del ataque como daño físico adicional; máximo 60 contra minions/monsters; no aplica a edificios/wards. Se añade después del crítico y entra en mitigación y lifesteal nativos una vez. El activo hace 10% de vida máxima con mínimo 100 físico, cura el daño posterior a mitigación, ralentiza 25% y añade al propietario una cantidad plana igual al 25% de MS de la víctima al lanzar, durante 3 segundos. Cooldown de 90 s sin CDR. Los buffs usan los modificadores de movimiento y la cuantización temporal propios del motor. El cálculo de cura sigue la convención nativa posterior a mitigación, incluyendo absorción de escudos; no se afirma una reconstrucción independiente del caso histórico de escudos.

## Pruebas independientes en el motor

Compilar primero el binario común coordinado. Después `dotnet build tools/StrategicItemTests/Attack/Attack.csproj -c Release -p:BuildProjectReferences=false`. Ejecutar desde raíz `dotnet tools/StrategicItemTests/Attack/bin/Release/net6.0/Attack.dll tools/StrategicItemTests/Attack/config.json <resultado.json> <puerto> <trinity|q|botrk|rage> [Ezreal|Garen]`.

Los fixtures usan tienda, ataques/casts, proyectil Q, muerte de minion y reloj reales. Normalizan HP/AD/defensas/regen para contrastar números con DataDragon y fijan las expectativas de los casos, sin ejecutar un duplicado del algoritmo del objeto. Cada proceso escribe ruta/SHA256 del ensamblado realmente cargado, fuente numérica, errores de scripts y observaciones. `rage` requiere Garen. La venta de Trinity da 2592,1 por la convención fraccional del motor, tolerancia histórica documentada frente a 2592 mostrado. Los diagnósticos fallidos se conservan separados de aceptación.

No se modifica ningún algoritmo, entrenador ni recompensa.

El caso `ww` requiere Warwick. Comprueba los cinco onhits de R con armadura 100 y MR 0, y un único Spellblade físico en otra R. Si la habilidad que publica el onhit tiene daño mágico, los objetos emiten un paquete físico separado: no cambian su daño a mágico. El caso registra daño antes/después de mitigación observado por el motor. Se excluyen impactos fallidos y esquivados.

## Aceptación final R5

Seis procesos nuevos: Trinity 50, Ezreal Q 6, BotRK 38, Rage melee 10, Warwick R 9 y prioridad entre familias 17; total **130/130**, sin errores de scripts. Ensamblado realmente cargado: `3AE91AEC584B9572AEAE43BFC5FC8DE091C05A6253AFD9CB8DC8AC012B9711AB`. La atestación antes/después conserva los 6304 archivos de Content con huella `ede06674083d8b4d2f62fae9977175a98b71a3050960ed02e1153d281a3ec101`. Evidencia en `work/league-sandbox/critical/final-r5/items-new-and-legacy/Attack/suite.json`; el envelope común `family-acceptance.json` vincula cada ID a comprobaciones concretas y referencias independientes. Se mantienen los límites históricos descritos arriba.

`Run-Suite.ps1` recibe `-DotnetPath`, `-OutputDirectory`, `-StartPort` y `-ExpectedEngineSha256`, compila únicamente el fixture sin referencias y ejecuta los seis casos. Devuelve error si falla un caso o cambia el hash del motor. El cast exitoso del activo exige `TriggersSpellCasts=true` en este motor porque también gobierna el callback del propio script; el activo sigue sin preparar Spellblade, cuyos listeners observan exclusivamente las cuatro habilidades del campeón.
