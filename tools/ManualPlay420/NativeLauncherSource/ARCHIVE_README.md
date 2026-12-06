# Copia archivada del launcher nativo 4.20

Captura local del 6 de diciembre de 2026 de `C:\Users\Rafa Pradillo\Desktop\lol_bots\ManualPlay-4.20\Native`. Los siete archivos de la tabla son copias byte a byte; se conservan las rutas absolutas y el README de compilación originales. `Launcher/Source/README.md` describe la verificación realizada sobre la fuente original; esta captura no repite esa compilación ni abre la GUI.

Esta carpeta conserva fuentes para revisión e historial Git local. No sustituye el launcher activo ni es una distribución ejecutable. Ejecutar aquí `Start-NativePlay.ps1` daría otra interpretación de `$PSScriptRoot` y no reproduce el árbol activo. Están pendientes la portabilidad de rutas y el cierre reproducible de compilación y dependencias; los hashes de `native-pins.json` identifican binarios preparados fuera del repositorio y no garantizan una reconstrucción idéntica desde estas fuentes.

## Procedencia y SHA-256

Las rutas de esta tabla son relativas al directorio `Native` original y a esta copia:

| Archivo | SHA-256 |
| --- | --- |
| `Start-NativePlay.ps1` | `2EFC3C93784CA5686EF79DBE087BD04954D6C94734F69E8ED8AFAC4C596C7736` |
| `native-pins.json` | `453A7A01B1D2E581A3DB08E6663C1F653D97ADAE656FC5844278745839237F98` |
| `Launcher/Source/Directory.Build.props` | `141515361E65AE4832331F3E66BA4F2F82E6901FACBA1002D9E312E85862923D` |
| `Launcher/Source/NativeProgress.csproj` | `7AD055084CB6F1B242E5F9128F1DA536D36F83EA8D9437185C70AA3B8FDA8EEE` |
| `Launcher/Source/NuGet.Config` | `964302159308872B9729E1828A1BA897F30634F7BD751CDE11EA8E6FED8CFB97` |
| `Launcher/Source/Program.cs` | `DA6AA5A1F7BE7F2ED39302B0EA56CE0CD0382FE752190CEFE6B1DC4FAF91DF41` |
| `Launcher/Source/README.md` | `B59677E963326513325A3E6246556B8B0BCEAD2D653579CE6357BA01668D83A1` |

## Dependencias y límites

El árbol activo usa el SDK/runtime local de `C:\Users\Rafa Pradillo\Documents\Codex\2026-11-19\una\work\league-sandbox\dotnet-sdk`, PowerShell 7, Windows Desktop .NET 6 x64, el host de `ManualPlay-4.20/Runtime/host`, el catálogo de `tools/SharedContentTests` y los scripts `Common-Isolation.ps1` y `New-ManualProfile.ps1` del directorio padre. Las rutas permitidas siguen fijadas en `Common-Isolation.ps1`. La configuración original de NuGet no contiene fuentes remotas; no se ha verificado aquí el cierre de targeting packs ni de runtime.

No se incluyen ejecutables, DLL, assets del cliente, SDK/runtime, `artifacts`, `bin`, `obj`, sesiones, registros, manifiestos operativos ni JSON transitorios. `native-pins.json` se conserva como entrada de identidad estable del launcher. El `d3dx9_39.dll` app-local es una dependencia externa identificada en ese archivo; su binario no forma parte de la captura.

## Checkpoint y evidencia local

Guía del repositorio: [manual-native-420.md](../../../docs/manual-native-420.md). Estado general: [ENTORNO_BASELINE.md](../../../ENTORNO_BASELINE.md).

El checkpoint manual actual sigue en [CONTINUAR-DESPUES-REINICIO.md](</C:/Users/Rafa Pradillo/Documents/Codex/2026-11-19/una/work/manual-play420/CONTINUAR-DESPUES-REINICIO.md>). Las evidencias operativas permanecen fuera del repositorio: [aceptación nativa](</C:/Users/Rafa Pradillo/Desktop/lol_bots/ManualPlay-4.20/Native/native-graphical-acceptance.json>) y [prueba 4K](</C:/Users/Rafa Pradillo/Documents/Codex/2026-11-19/una/work/manual-play420/native-4k-proof.json>). Son enlaces locales de esta máquina, pendientes de portabilidad. El checkpoint headless `critical/ROOT_CHECKPOINT.json` pertenece a otro alcance histórico y no sustituye al manual.

La aceptación humana original corresponde a 720p. La corrección posterior a 3840 × 2160 y DPI tiene evidencia del agente; no se le atribuye una nueva aceptación humana. El cierre nativo normal y una partida nueva desde el acceso público no se repiten en esta captura.

## Fuentes externas que siguen fuera de esta captura

- La copia de desarrollo `work/manual-play420/NativeProgress` permanece fuera de Git; la fuente archivada procede de la copia publicada `Native/Launcher/Source`.
- `ManualPlay-4.20/Native/README.txt` y el acceso `lol_bots/Jugar LoL 4.20.lnk` son documentación/configuración operativa local y no se copian aquí.
- `ManualPlay-4.20/Jugar.ps1`, `ManualPlay-4.20/Sandbox/*.ps1`, `Sandbox/OwnedSandboxPackageContext.cs` y `Runtime/SoftwareViewer/Source` conservan la alternativa histórica LowIntegrity/VM y su visor. Se preservan donde están; no son requisitos del modo nativo ni se amplía aquí su alcance.
- Los diagnósticos y copias anteriores en `work/manual-play420`, incluido `SoftwareSandboxViewer`, permanecen locales. Este inventario enumera ubicaciones relevantes; no declara una auditoría exhaustiva de todas sus variantes.
