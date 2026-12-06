# Ashe servidor real 4.20

Ejecutar desde la raíz del repositorio. Coordinar la compilación: comparte salidas de GameServerLib con otros probes.

```
dotnet build tools/ChampionTests/adc/ashe/AsheTests.csproj
dotnet tools/ChampionTests/adc/ashe/bin/Debug/net6.0/AsheTests.dll tools/ChampionTests/adc/ashe/config.json resultado.json 55220 w1
```

Cada caso de `cases.json` requiere un proceso nuevo. El launcher acepta `<config> <results> <port> [case]`. El JSON incluye `checks`, `failed_checks`, `passed_all`; el proceso termina con código distinto de cero ante fallo. El config requiere dos Ashe aliadas y dos enemigos, Grieta11 CLASSIC, maná/cooldowns activados. Ajustar `gameInfo.CONTENT_PATH` si cambia la ubicación local. El puerto debe estar libre y ser distinto del servidor interactivo.

Se preparan rangos/posiciones/estadísticas directamente para aislar comportamiento. Las habilidades usan `Spell.Cast`, los ataques usan órdenes reales y las comprobaciones avanzan `Game.Update` simulado. No se invocan directamente callbacks de habilidad. Focus comprueba acumulación e independencia de instancias, crítico de daño real y consumo único.

Casos q1..5: toggle gratuito, coste8/ataque, misil pagado que ralentiza tras apagar toggle, daño básico sin añadidoQ, expiración, maná7 desactivaQ. w1..5: siete misiles reales, daño40..80+ADtotal una vez por víctima, slow, costes y cooldowns. e1..5: región de visión real y consulta de visión de equipo, duración5s, coste/rango/cd por rango, oro3 en muerte real. r1..3: daño mágico/AP principal y mitad alrededor, stun mínimo, slow3s, recursos. Focus por instancia; casos negativos, stun solapado y dosR en vuelo.

Pendientes de validación más amplia: Focus niveles5/9/13/17 y wards; W contra múltiples víctimas y colisiones con minions; E visión en tránsito y arbustos; R máximo3.5s y todas las interacciones con escudos/inmunidades; desactivación/reconexión; partidas completas. Los números provisionales y la procedencia están en `docs/champions/adc-ashe.md`.
