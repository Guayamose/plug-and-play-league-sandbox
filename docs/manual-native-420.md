# Juego manual nativo 4.20

El modo manual actual ejecuta una copia separada del cliente 4.20 en Windows con permisos normales y un servidor local. El acceso operativo es `C:\Users\Rafa Pradillo\Desktop\lol_bots\Jugar LoL 4.20.lnk`, que apunta a `ManualPlay-4.20/Native/Start-NativePlay.ps1` mediante PowerShell 7. El [estado general y sus límites](../ENTORNO_BASELINE.md) recoge el checkpoint del entorno.

Las [fuentes archivadas](../tools/ManualPlay420/NativeLauncherSource/ARCHIVE_README.md) conservan exactamente el script activo, sus pins y el proyecto WinForms `NativeProgress`, incluidas sus rutas absolutas actuales. Es una captura para historial local: la portabilidad y el cierre reproducible de compilación y dependencias siguen pendientes. No debe ejecutarse el script desde la carpeta archivada porque interpreta sus dependencias respecto a `$PSScriptRoot`.

## Flujo y comprobaciones

El script verifica SHA-256 del host, motor, GUI, cliente, catálogo y `d3dx9_39.dll`; además exige firma Authenticode válida y versión de archivo 4.20 del cliente. El hash del cliente preparado es `402BF2B9D5F09B8DD4F20B312C533A764712F2912CC3807A10FD721638D37862`. `d3dx9_39.dll` se encuentra junto al ejecutable antiguo, app-local; no se instala globalmente. Su pin es `5D29988CAD858F754ECC62C3D30DE555F82CC21B5B26C448B890295E9B7BEE82`.

El servidor escucha en `127.0.0.1`, en un puerto libre de `63190..63199`. El launcher verifica la identidad de `ready.json`, la escucha UDP y los cuatro argumentos del cliente, incluidos tres argumentos vacíos. Cada sesión crea su perfil y registros bajo `ManualPlay-4.20/NativeSessions/<GUID>`. Las variables APPDATA, LOCALAPPDATA, TEMP y otras apuntan a datos de esa sesión; este modo no constituye una frontera de permisos del sistema operativo.

Tras limpiar el entorno del proceso hijo, el launcher añade `__COMPAT_LAYER=HIGHDPIAWARE` sólo al cliente antiguo. La corrección permite que su ventana sin bordes a 3840 × 2160 use coordenadas coherentes en el escritorio con escala del 250 %. No cambia el DPI global ni el registro. La configuración `Game.cfg` y los assets que permiten esa presentación son externos a esta captura de fuentes.

La GUI muestra progreso y errores. El launcher monitoriza los objetos de proceso que crea y solicita la parada de su propio host al terminar el cliente. La captura no inicia procesos, abre ventanas, reinicia partidas ni vuelve a comprobar el cierre normal.

## Evidencia y alcance

El checkpoint y los enlaces a aceptación nativa y prueba 4K están en el [README del archivo](../tools/ManualPlay420/NativeLauncherSource/ARCHIVE_README.md#checkpoint-y-evidencia-local). La aceptación humana original de gráficos, ratón y teclado pertenece a 720p; la corrección 4K tiene evidencia posterior del agente. No se atribuye una aceptación humana nueva a 4K. El cierre nativo normal y una nueva partida desde el acceso público siguen sin repetirse para preservar la sesión de juego.

Los binarios, cliente, SDK/runtime, JSON de sesión y evidencias operativas permanecen fuera de Git. La alternativa VM y sus fuentes históricas se conservan localmente; no son el acceso recomendado ni un requisito del modo nativo. El checkpoint headless histórico y las cápsulas de entrenamiento tienen un alcance separado. El inventario de fuentes externas no cubiertas figura en el README del archivo.
