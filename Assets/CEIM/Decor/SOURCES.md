# Sources du décor de l'atelier

Toutes les ressources téléchargées viennent de **Poly Haven** (https://polyhaven.com), sous licence **CC0** (domaine public, sans attribution obligatoire). Résolution 1K.

| Fichier dans Unity | Ressource Poly Haven |
|---|---|
| `Models/Perceuse.fbx` | old_drill_press |
| `Models/Coffre_Outils.fbx` | metal_tool_chest |
| `Models/Etagere.fbx` | steel_frame_shelves_01 |
| `Models/Fut.fbx` | Barrel_01 (variante oxide_green) |
| `Models/Extincteur.fbx` | korean_fire_extinguisher_01 (étiquette : opacité placée dans l'alpha de `Extincteur_Etiquette_diff.png`) |
| `Textures/Sol_Beton_*` | garage_floor |
| `Textures/Brique_*` | factory_brick |
| `Textures/Enduit_*` | plastered_wall_04 |

Les textures `_ms` sont calculées à partir des cartes `arm` de Poly Haven (R = métal, A = 1 − rugosité) par `Tools/atelier_decor.py`, qui écrit aussi les matériaux et `Atelier.prefab`.
