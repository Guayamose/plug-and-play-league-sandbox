# Reproducción e identidad del entorno 4.20

El contrato normal de esta fase es **4.20.0.315**, mapa **11**, modo **CLASSIC**, `MANACOSTS_ENABLED=true`, `COOLDOWNS_ENABLED=true`, `MINION_SPAWNS_ENABLED=true` y `CHEATS_ENABLED=false`. La plantilla no acredita por sí sola la configuración cargada. Un perfil de diagnóstico debe declararse `Diagnostic`, con sus diferencias explícitas; no acredita una partida normal. `Custom` identifica otros experimentos. El manifiesto conserva el perfil completo, incluidos jugadores, paquete, temporizador y opciones adicionales.

Esto identifica fuentes, contenido y entradas declaradas. No certifica compatibilidad completa con LoL 4.20, determinismo, reglas de juego correctas, diez jugadores ni cobertura de quince campeones. Las pruebas funcionales y el estado de cobertura se mantienen por separado.

## Crear una cápsula local

Se necesita PowerShell 7 y Git. La herramienta no compila, no restaura NuGet, no inicia el servidor y no cambia el checkout. El destino debe ser nuevo y estar fuera del repositorio. Detener escritores antes de una captura de referencia; si cambia Git o un archivo durante la copia, la herramienta rechaza la captura. Un directorio parcial sin `manifest.json` y `manifest.sha256` válidos no es una entrega.

```powershell
$repo = 'C:\ruta\GameServer'
$evidence = 'C:\ruta\evidencia\partida-001'
$profile = 'C:\ruta\perfiles\partida-001-effective.json'

# Usar el JSON exacto que recibirá GameServerLauncher, después de todos los overrides.
# CONTENT_PATH debe apuntar al Content de este checkout.
& "$repo\tools\EnvironmentManifest\New-EnvironmentManifest.ps1" `
  -RepositoryPath $repo -OutputDirectory $evidence `
  -EffectiveConfigPath $profile -Mode Normal -RunLabel 'partida-001' `
  -DotnetPath 'C:\ruta\sdk\dotnet.exe' `
  -RuntimeWorkingDirectory $repo

& "$repo\tools\EnvironmentManifest\Test-EnvironmentManifest.ps1" `
  -CapsuleDirectory $evidence
```

`EffectiveConfigPath` es obligatorio: no se deduce de una plantilla ni del último build. Si el lanzador modifica `forcedStart`, `CONTENT_PATH` o jugadores, pasar el perfil resultante. La precedencia del ejecutable es JSON de argumentos, archivo y recurso integrado; la captura no observa el proceso para verificar cuál eligió. El llamador debe vincular en sus resultados la ruta y SHA-256 de `manifest.json`, el comando ejecutado y la configuración realmente entregada. No incluir credenciales en una línea de comandos guardada.

Un `CONTENT_PATH` relativo exige `RuntimeWorkingDirectory`. La ruta debe existir y resolver a `Content` dentro del checkout; se rechaza contenido externo. No se intenta imitar la búsqueda de fallback de `Config.GetContentPath`: resolver la ruta antes y conservar ese perfil es inequívoco. Al restaurar en otra ubicación hay que ajustar esta ruta y crear una nueva cápsula; el perfil original se conserva sin modificar como evidencia.

Para identificar también los ejecutables utilizados, añadir `-RuntimeArtifactPath @('C:\ruta\GameServerLib.dll', 'C:\ruta\GameServerConsole.dll', 'C:\ruta\GameServerConsole.deps.json', 'C:\ruta\GameServerConsole.runtimeconfig.json')` y los demás ensamblados, bibliotecas nativas o archivos de lanzamiento relevantes. La lista es explícita: si se omiten, el manifiesto identifica las fuentes y no demuestra qué binarios se ejecutaron. Puede incluirse `GameServerSettings.json` de esta forma si interviene el lanzamiento del cliente. La herramienta nunca captura automáticamente variables de entorno, el cliente del juego ni toda la caché NuGet.

## Qué conserva

* Cada repositorio inicializado: HEAD, gitlink del índice del padre y estado antes/después. Recorre submódulos recursivamente; un submódulo sin inicializar o un índice en conflicto provoca error. Se guardan los bytes locales de cada submódulo, aunque su HEAD difiera del gitlink o tenga cambios locales.
* `source/`: archivos versionados presentes y archivos locales no ignorados, incluidos código, scripts, JSON y binarios versionados permitidos. Los archivos versionados borrados se enumeran en `trackedButAbsent`. Se copia el árbol de trabajo, incluidos cambios staged y unstaged tal como quedarían juntos; no se conserva la separación del índice.
* `configuration/effective-gameinfo.json`: copia exacta del perfil suministrado; referencia y hash en `effectiveConfiguration`. `mode`, `normalContract` y `contractDeviations` permiten distinguir normal/diagnóstico/custom.
* `runtime/`: solamente archivos solicitados mediante `RuntimeArtifactPath`.
* `manifest.json`: SHA-256 y tamaño de cada archivo, commits, proyectos/frameworks/PackageReference, salida de `dotnet --info` del ejecutable elegido, Git, PowerShell y plataforma. Si existen `obj/project.assets.json`, se registra su identidad y versiones/hashes de librerías resueltas como observación potencialmente obsoleta; no se copian esos artefactos de build.
* `manifest.sha256`: suma del manifiesto para detectar modificaciones accidentales. Guardar su valor por separado si se necesita una referencia confiable. Una suma al lado de los archivos no es una firma ni impide que un tercero reescriba ambos.

Las exclusiones están en `tools/EnvironmentManifest/Common.ps1` y se enumeran en `manifest.exclusions`: `.git`, `bin`, `obj`, caches, paquetes, logs, `work` y nombres habituales de credenciales como `.env`, `secrets`, `credentials`, claves privadas y certificados. También se omiten todos los archivos ignorados por Git salvo entradas explícitas de configuración/runtime. Los enlaces y reparse points se rechazan para evitar seguir contenido externo. No hay detector general de secretos: una clave dentro de un `.cs` o de un JSON ordinario no puede reconocerse por el nombre. Revisar la cápsula antes de compartirla. Cualquier dependencia real que esté ignorada o excluida debe hacerse explícita y preservarse por separado; la cápsula es un árbol filtrado, no una imagen completa del disco.

## Verificar y reconstruir

```powershell
& "$repo\tools\EnvironmentManifest\Restore-EnvironmentManifest.ps1" `
  -CapsuleDirectory $evidence -DestinationDirectory 'C:\ruta\restaurada-001'
```

La restauración exige un destino inexistente, valida primero todos los hashes y vuelve a comprobarlos después de copiar. El resultado contiene `source/`, configuración, binarios explícitos y manifiesto. La verificación rechaza archivos listados ausentes/alterados, rutas que escapen del destino, duplicados y archivos adicionales en los directorios de payload. No ejecuta código de la cápsula. En caso de fallo puede quedar un destino parcial; no se borra nada automáticamente.

El árbol `source/` permite recuperar los **bytes incluidos**, aun sin acceso al remoto o al commit original. No es un clon Git: omite metadatos, permisos Unix, enlaces y directorios vacíos, y no reconstituye el índice. Como se conservan archivos y no solamente hashes, los cambios locales y untracked incluidos sí son reconstruibles. Preservar juntos todos los archivos de la cápsula; conservar sólo `manifest.json` no conserva las fuentes.

Para volver a compilar hacen falta el SDK y paquetes compatibles; se registran sus identidades, pero no se distribuyen sus instaladores, caches o feeds. Un build posterior puede tener distintos timestamps (`BuildDateTimeAttribute`), herramientas, resolución NuGet y binarios. No se promete compilación offline ni igualdad binaria. La captura tampoco es una transacción del sistema de archivos: compara hashes al copiar y al finalizar, y HEAD/status, pero un escritor coordinado podría cambiar y restaurar datos entre comprobaciones. Las capturas de referencia requieren un árbol estable.

## Responsabilidades al cambiar el entorno

| Responsable | Puede cambiar | Evidencia que debe renovar |
|---|---|---|
| Mantenimiento del motor | GameServerLib, GameServerCore, GameMaths, QuadTree y consola | Nuevo manifiesto, build identificado y pruebas del comportamiento afectado |
| Mantenimiento de contenido | Scripts y datos de Content; revisiones y cambios locales de LeagueSandbox-Default | Nuevo manifiesto, paquete y pruebas de campeones/mapa/sistemas afectados |
| Mantenimiento del protocolo | LeaguePackets y su revisión/gitlink | Nuevo manifiesto, binarios y pruebas de integración de paquetes |
| Responsable del experimento | Perfil efectivo, jugadores, semilla si existe, modo, flags, temporizador, launcher y comandos | Nueva cápsula y vínculo desde el resultado de la ejecución |
| Mantenimiento de evidencia | Herramientas EnvironmentManifest y este contrato | Renovar cápsula cuando cambie la herramienta; repetir integridad/restauración |

No sobrescribir una cápsula previa ni mezclar resultados de otra revisión/perfil. Un cambio de flags para acelerar un diagnóstico no actualiza el contrato normal; requiere otro modo y otro identificador. Este documento asigna responsabilidades por componente, no autoriza cambios fuera del alcance acordado para cada tarea.

## Validación de la implementación

Se comprobó la restauración de una fixture local con tres repositorios, ambos submódulos modificados, untracked de texto y binario, archivos versionados borrados y un `.env` excluido. Los siete archivos incluidos se restauraron con los mismos hashes; se registró el SDK 6.0.428 suministrado explícitamente. La fixture reutiliza objetos/índices Git existentes: no crea commits ni registra worktrees.

La verificación rechazó seis alteraciones independientes: binario modificado, archivo ausente, archivo adicional, manifiesto modificado, ruta con `..` aunque se recalculara la suma del manifiesto y entrada duplicada también con suma recalculada. `Normal` rechazó un perfil con cheats activos antes de crear el destino. Dos capturas del checkout de desarrollo durante ediciones paralelas se rechazaron al cambiar el estado Git, en lugar de presentar una cápsula parcial como válida. Estos controles prueban integridad y reconstrucción de los bytes seleccionados; no prueban una ejecución del servidor.

## Perfil local recomendado

El generador y el lanzador están en `tools/EnvironmentProfiles`; véase `docs/LOCAL_ENVIRONMENT_420.md`. El perfil de reglas normales, las páginas legales seleccionadas y el catálogo estricto son entradas distintas. Guardar `launch.json` y capturar su `effective-gameinfo.json` exacto mediante `EffectiveConfigPath`. Añadir como artefactos explícitos el catálogo copiado, `launch.json` y todos los DLL/deps/runtimeconfig utilizados, además de conservar sus fuentes. La semilla y el reloj fijo del worker están en `launch.json`, no en el JSON del motor.

La aceptación de los objetos se conserva por familia y ligada a un mismo hash del motor. La revisión del catálogo contiene sólo los IDs con evidencia combinada; la auditoría histórica provisional de 219 objetos no autoriza su uso. El manifiesto de fuentes conserva también cambios locales del submódulo Default, incluidas las correcciones de rango 4252/4311.


## Prueba de captura real conservada (línea base D2c)

La cápsula `outputs/entorno-420-capsula` del workspace fue verificada y restaurada por completo: 7.718 archivos (7.555 fuentes, 162 artefactos runtime/evidencia y una configuración), tres repositorios y 48 proyectos. El manifiesto SHA-256 es `7035ffe1e455da3384ce68adfb92af5312ca1a631a46e357ee81e7573b447759`; `outputs/entorno-420-capsula-verificacion.json` conserva el resultado. Esta prueba real complementa la fixture anterior. Es una identidad histórica D2c, anterior a las reparaciones críticas en curso; no se atribuye al árbol actual ni acredita preparación para entrenamiento.

Las herramientas de captura son `tools/EnvironmentManifest/{Common,New-EnvironmentManifest,Test-EnvironmentManifest,Restore-EnvironmentManifest}.ps1`, incluidas entre las fuentes de la cápsula. El campo `files` fija sus bytes por ruta y hash; el esquema actual no contiene un campo separado llamado `toolsManifest`. Cualquier entrega posterior debe volver a capturar con escritores detenidos, verificar y restaurar sus propios bytes, conservando esta cápsula sin sobrescribirla.


## Identidad de Content en catálogo y pruebas

La revisión2 añade `content-path-sha256-v1` al catálogo y a la aceptación de familias. El digest ordena por comparación ordinal las rutas relativas de archivos de Content, normaliza separadores a `/` y concatena para cada archivo UTF-8 de `ruta + NUL + SHA-256 hexadecimal minúsculo + LF`; calcula SHA-256 del resultado. Excluye entradas `.git`, `bin` y `obj` sin distinguir mayúsculas, rechaza enlaces/reparse points y conserva todas las demás extensiones. El número de archivos también se comprueba. PowerShell y el helper C# del worker usan el mismo contrato.

Las atestaciones de prueba enlazan ese digest antes/después con un comando realmente ejecutado, su código de salida y archivos de resultado nuevos fijados por hash. La identidad de Content complementa el SHA del motor: el DLL puede conservarse mientras cambian scripts compilados en runtime. La cápsula posterior sigue siendo necesaria para recuperar los bytes; una identidad o una atestación no conserva por sí sola el contenido.


## Identidad de entrega R5 / catálogo revisión 2

La entrega acotada actual fija 74 IDs y el catálogo SHA-256 `a63f985f860cd50f6e4068ca5c4e2d57a745fe14e66906d8d86400aeee19e59d`. Motor `3ae91aec584b9572aeae43bfc5fc8de091c05a6253afd9cb8dc8ac012b9711ab`; Content `ede06674083d8b4d2f62fae9977175a98b71a3050960ed02e1153d281a3ec101`, 6.304 archivos. El manifiesto de Content SHA-256 es `8edeea633de9b966b9c9e195bf479fe1e50251c9e5343985443b38de934b71a6` y vive en `work/league-sandbox/critical/final-r5/content-identity.json`.

La prueba del lanzador real usa el runtime congelado `critical/runtime-r5-final`, worker SHA-256 `75511a166967cf319c087b6fde28ed1ae9619d07a3e91c444151f88773ec7733`. `critical/final-r5/launcher-custom-limit-episode/launch.json` conserva el argumento `--dll` exacto, su perfil, catálogo y límite seleccionado de 4.200.000 ms; el límite predeterminado del lanzador es 3.600.000 ms. La cápsula actual debe identificar esa disposición efectiva de archivos y sus pruebas finales, no asumir que se ejecutó el último `bin` del repositorio.

La cápsula D2c de 7.718 archivos y su restauración continúan como evidencia histórica. El cierre actual requiere una cápsula v2 nueva, con su verificación/restauración identificadas en el estado global; no se sobrescribe D2c. La aceptación de familias (`catalog.validation.full5v5Ready=false`) y la preparación global del entorno son contratos distintos: el estado global debe enlazar la aceptación integrada real con los mismos hashes de catálogo, motor, Content y worker. No se obtiene preparación de 5v5 sumando comprobaciones de objetos.

El índice integrado R5 `critical/integrated/r5-final-evidence-manifest.json`, SHA-256 `013c3a649e6a6f8a88bbb52cb52896948da0dea0b5bdb595e67abb36f71314f1`, fija su corpus y archivos de auditoría. El vínculo posterior del catálogo, SHA-256 `99a7a87046252ac9a167a5deac528346deb9b9af20a185b8ebea7d7449fdb482`, declara expresamente que la lista del worker no estuvo activa en esas partidas; su aplicación estricta se verifica por separado.
