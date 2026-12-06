# Objetos de jungla 4.20

El catálogo de esta familia contiene exactamente **1039, 3706, 3707, 3709 y 3710**. Los componentes ordinarios de las recetas se validan en el catálogo compartido. Los IDs de otras familias de jungla no se incluyen en este perfil.

| ID | Objeto | Efectos |
| --- | --- | --- |
| 1039 | Hunter's Machete | 30 de daño mágico a monstruos en 2 s; 7 de vida/s y 3 de maná/s en combate con monstruos. |
| 3706 | Stalker's Blade | 45 de daño mágico en 2 s; 10 de vida/s y 5 de maná/s; Chilling Smite. |
| 3707 | Warrior sobre Stalker | Pasivas de Stalker; 45 AD, 10% CDR, 10 penetración plana de armadura. |
| 3709 | Juggernaut sobre Stalker | Pasivas de Stalker; 500 de vida, 10% CDR, 35% tenacidad. La tenacidad de objetos con el mismo nombre no se acumula con Mercury's Treads. |
| 3710 | Devourer sobre Stalker | Pasivas de Stalker; 50% velocidad de ataque; 40 de daño mágico al impacto, +1 por monstruo grande/épico y +2 por muerte o asistencia de campeón. |

La regeneración tiene una ventana de 3 s desde la última interacción válida con un monstruo, respaldada por `Effect5Amount` de los datos 4.20.1. El daño periódico propio no renueva esa ventana. La venta y la muerte retiran la regeneración. Las mejoras conservan el tiempo restante y aplican las cantidades del objeto nuevo.

Chilling Smite usa la misma instancia de `SummonerSmite`, consultando el inventario antes de lanzar. Contra un campeón enemigo inflige `20 + 8 × nivel` de daño verdadero y una ralentización del 50% durante 2 s, sujeta a la resistencia al control del objetivo. No concede velocidad al lanzador. Smite conserva una sola disponibilidad y 90 s de enfriamiento, sin reducción por CDR. Comprar, mejorar, vender y morir conservan la instancia y su enfriamiento. La variante de dos cargas pertenece a una versión posterior y no se usa aquí.

Devourer conserva su contador y sus estadísticas al morir y reaparecer; venderlo elimina el contador. Una nueva compra empieza en cero. Las muertes y asistencias proceden de los eventos reales del servidor; el objeto no duplica el oro de los monstruos.

La tienda exige Smite y limita la familia `JungleItems` a un objeto; admite consumir el componente de la misma familia en una mejora. Las restricciones se comprueban antes de gastar oro o retirar componentes.

Fuentes históricas conservadas: notas oficiales de Riot 4.20 (`work/league-sandbox/shared-content/patch-4.20-official-20141121.{html,txt}`), Data Dragon `item-4.20.1.json` y `summoner-4.20.1.json`. Extractos y hashes en `tools/JungleItemTests/sources/`.

## Validación reproducible

`tools/JungleItemTests/Program.cs` ejecuta compras/ventas/mejoras, ataques reales, daño, control, muertes, asistencias y reapariciones mediante el motor. Los casos son `buy`, `machete`, `blue`, `stats`, `devourer`, `respawn`, `smite` y `upgrade`, y aceptan Amumu, Warwick o XinZhao. Usar un proceso y puerto propios por caso.

Compilar el proyecto de pruebas contra el binario común ya validado con `-p:BuildProjectReferences=false`; después ejecutar `dotnet tools/JungleItemTests/bin/Release/net6.0/JungleItemTests.dll tools/JungleItemTests/config.json <resultado.json> <puerto> <caso> <campeón>` desde la raíz del repositorio.

Aceptación runtime D2b: **24/24 escenarios y 429/429 comprobaciones** (8 casos con cada uno de Amumu, Warwick y XinZhao), sin errores de scripts. Motor SHA-256 `0fb1e79f3b662b4ef74ed62b472b277e06d6cad64816df2053a4d31c0c8c67f7`. Evidencias y hashes: `work/league-sandbox/resume/jungle/acceptance-summary.json`, `family-acceptance.json` y `accepted/`. Cada resultado individual registra el hash del motor cargado.

La fixture marca los actores como conectados para evitar la protección normal de clientes desconectados en fuente. Espera al procesamiento de muerte en el siguiente tick antes de comprobar sus eventos; filtra contadores ya expirados y conserva el crecimiento legítimo de estadísticas por experiencia. Los intentos anteriores se conservan en `initial/`, `fixture-v2/` y `smite-diagnostic.*`. Sus fallos no se agregan a la aceptación final. Los archivos `provisional-*` anteriores a D2b registran fallos de carga de scripts contra el núcleo previo y tampoco certifican esta implementación.
