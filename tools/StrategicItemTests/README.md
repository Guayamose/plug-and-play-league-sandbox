# Rutas de objetos terminados 4.20

Conjunto deliberadamente acotado: Trinity Force **3078**, Blade of the Ruined King **3153**, Randuin's Omen **3143**, Spirit Visage **3065**, Zhonya's Hourglass **3157**, Locket of the Iron Solari **3190** y Morellonomicon **3165**. Complementa el catálogo previamente aceptado para los quince campeones seleccionados. No intenta cubrir los 219 objetos históricos.

Las familias `Attack`, `Tank`, `Utility` y `Mage` conservan sus fuentes primarias independientes, hashes y pruebas funcionales. Las pruebas utilizan el servidor real, tienda, reloj y resolución nativa del daño. La compilación de cada fixture se realiza con `-p:BuildProjectReferences=false`, tras la compilación común coordinada. Cada ejecución registra la ruta y SHA-256 de la biblioteca cargada; los resultados de distintos runtimes no se mezclan.

Los documentos `docs/strategic-attack-420.md`, `docs/strategic-tank-420.md`, `docs/strategic-utility-420.md` y `docs/strategic-mage-420.md` especifican qué procede directamente de 4.20 y qué requiere inferencia histórica. Los candidatos sólo se incorporan al catálogo recomendado después de que las pruebas del runtime final y sus expectativas independientes pasen la aceptación. Bloodthirster **3072** sigue excluido por la incertidumbre histórica de su deterioro de escudo.

Ramas previstas: Spellblade/maná para Ezreal; daño por vida actual y robo de vida para Warwick, Xin Zhao y tiradores; vida/armadura y vida/MR como respuestas defensivas; stasis para magos; escudo de equipo para apoyo; AP/CDR/regeneración de maná y anticuración para magos. La disponibilidad de estas ramas no acredita por sí sola fidelidad completa ni preparación universal para entrenamiento 5v5.

La matriz de procedencia y límites está en `docs/testing/STRATEGIC_ITEMS_420.md`. Después de la congelación coordinada del runtime y todo Content:

```powershell
& tools/StrategicItemTests/Run-ContentBoundAcceptance.ps1 -DotnetPath $dotnet -OutputDirectory $newResults -ExpectedEngineSha256 $finalEngineHash -ContentIdentityPath $finalContentIdentity -IncludeLegacy
```

El comando emite aceptación de los siete IDs nuevos y dos aceptaciones separadas para las regresiones de Phantom Dancer/Sheen y Frozen Heart. No genera ni cambia el catálogo global o los perfiles.
