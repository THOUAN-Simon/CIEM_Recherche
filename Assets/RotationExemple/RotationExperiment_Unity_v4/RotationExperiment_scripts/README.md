# Rotation Experiment : scripts Unity du protocole Manette (MM) vs Main virtuelle (MH)

Ce package contient tous les scripts du protocole : déroulé de l'expérience, contrebalancement, entraînement, 5 essais enregistrés par technique avec **orientations aléatoires à chaque essai**, mesure des 3 variables objectives (**temps, précision %, nombre de reprises**), validation et export CSV.

**Cible :** Unity 6 (testé à la compilation pour 6000.3 → 6000.6), Meta Quest 3, manettes + hand tracking.
**Aucune dépendance imposée :** le package marche avec XR Interaction Toolkit, avec le Meta XR SDK, ou avec les grabbers fournis. L'Input System (nouveau) et l'Input Manager (ancien) sont tous les deux gérés.

---

## 1. Installation (2 minutes)

1. Glisser le dossier `RotationExperiment` dans `Assets/`. On peut aussi faire *Assets > Import Package > Custom Package* et choisir `RotationExperiment.unitypackage`.
2. Prérequis normalement déjà présents dans un projet VR Unity 6 :
   - XR Plugin Management avec OpenXR (ou le plugin Meta/Oculus) configuré pour Quest ;
   - TextMeshPro, inclus dans `com.unity.ugui` sous Unity 6.
3. Menu **Tools > Rotation Experiment > Créer le rig d'expérience dans la scène**. Le menu *Tools* est ajouté par les scripts dans la barre du haut de l'éditeur, entre *Component* et *Window*. Il n'apparaît **que si les scripts compilent sans erreur** : en cas d'absence, ouvrir la Console (`Ctrl+Maj+C`) et regarder les erreurs rouges.
   Le menu crée :
   - `[Experiment System]`, avec le manager, le logger, le switcher de technique, le pont UI, les contrôles de l'expérimentateur, la validation par bouton A/X et le test à la souris ;
   - `Station`, avec une pièce provisoire, un fantôme provisoire et une zone de validation ;
   - l'asset `Assets/RotationExperiment/Config/ExperimentConfig.asset`, qui regroupe **tous les paramètres**.
4. Appuyer sur **Play** et tester sans casque : `Entrée` démarre, **clic droit maintenu + souris** fait tourner la pièce, `V` valide. Le panneau en haut à gauche de la Game view affiche l'état en direct.

L'inspecteur de `ExperimentManager` signale ce qui manque dans la scène. En Play, il affiche aussi des boutons de pilotage.

---

## 2. Remplacer les éléments provisoires par la conception

| Élément | Quoi faire |
|---|---|
| **Pièce** (`Station/Piece`) | Remplacer l'enfant `Model` par la vraie pièce mécanique. Garder des **colliders** (Box/Sphere/Capsule ou Mesh *convexe*) : ils servent à savoir si la main est assez proche pour saisir. Son orientation est tirée au hasard à chaque essai. Elle n'est utilisée telle quelle qu'en mode *liste fixe*. |
| **Fantôme** (`Station/Ghost`) | Mettre **le même modèle avec le même pivot** et un matériau transparent. Le placer à côté de la pièce. Le script ne modifie que son orientation, jamais sa position. Retirer ses colliders. |
| **Zone de validation** | Placer la sphère à portée de main, **assez loin de la pièce** pour éviter les validations accidentelles pendant la saisie. Le visuel est libre ; le collider sert de zone. |
| **Station** | Parent commun. Si les axes de rotation doivent suivre la station quand elle est tournée, les axes des essais sont exprimés **dans le repère du parent de la pièce**. Ce repère est le repère monde tant que la station n'est pas tournée. |

---

## 3. Brancher la saisie (choisir UN chemin)

### Chemin A (recommandé) : grabbers fournis
Avec ce chemin, la rotation appliquée est **strictement 1:1 et identique** pour MM et MH. Les deux conditions ne diffèrent donc que par la technique, ce qui est important pour la validité de la comparaison.

1. **Manettes** : sélectionner l'objet suivi de la manette gauche (ex. `Left Controller`, `LeftHandAnchor`), puis
   **GameObject > Rotation Experiment > Ajouter grabber MANETTE sur la sélection**. Refaire la même chose pour la droite.
   La saisie se fait par défaut avec la gâchette latérale (Grip). On peut choisir Trigger dans `ControllerButtonGrabSignal`.
2. **Mains** : sélectionner la racine du rig de la main gauche (celle qui contient les os des doigts), puis
   **GameObject > Rotation Experiment > Ajouter grabber MAIN (pincement) sur la sélection**. Refaire la même chose pour la droite.
   - Le script cherche tout seul `thumb…tip` / `index…tip` et `wrist` pour la rotation. Sur certains rigs, les os ne sont créés qu'au lancement : ils sont alors cherchés à ce moment-là.
   - Remplir `Tracked Indicator` avec l'objet visuel de la main (celui qui se désactive quand la main est perdue). Cela permet de compter les **pertes de tracking**.
3. Dans `TechniqueSwitcher`, ajouter pour chaque technique :
   - les objets à n'afficher **que** pendant cette technique (modèles de manettes, mains, interactors du toolkit…) ;
   - `Left/Right Anchor` : les transforms enregistrés dans la cinématique (manettes ou poignets).

   Les `RotationGrabber` de l'autre technique sont désactivés automatiquement : le participant ne peut pas « tricher ».
4. Si le rig contient déjà des interactors de saisie (XRI/Meta), **les désactiver** pour la pièce, ou les mettre dans `TechniqueSwitcher` pour qu'ils ne saisissent pas en double.

### Chemin B : XR Interaction Toolkit (XRGrabInteractable)
Sur la pièce :
1. `XRGrabInteractable` : **Track Position = décoché**, Track Rotation = coché.
2. *Interactable Events > Select Entered*, choisir `ManipulatedPiece > NotifyGrab()`.
   *Select Exited*, choisir `ManipulatedPiece > NotifyRelease()`.
3. `ManipulatedPiece > Toolkit Components To Toggle`, ajouter le `XRGrabInteractable`. Il sera désactivé entre les essais, ce qui force le relâchement.

### Chemin C : Meta Interaction SDK
Sur la pièce :
1. `Grabbable` + un transformer **de rotation seule** (ex. `OneGrabRotateTransformer`), avec `HandGrabInteractable` / `GrabInteractable`.
2. Ajouter `InteractableUnityEventWrapper` : *When Select*, choisir `NotifyGrab()` ; *When Unselect*, choisir `NotifyRelease()`.
3. Ajouter les composants Meta dans `Toolkit Components To Toggle`.

> Avec les chemins B et C, le mapping de rotation dépend du toolkit. **Vérifier qu'il est le même pour la manette et la main**, ou le signaler dans la méthode de l'article.

---

## 4. Essais et validation

**Orientations aléatoires (défaut)** : à chaque nouvel essai, la pièce manipulable **et** le fantôme prennent une nouvelle orientation tirée au hasard.
- L'orientation de départ de la pièce est uniformément aléatoire en 3D.
- Le fantôme est obtenu en la faisant tourner d'un angle tiré entre `minStartOffsetDeg` et `maxStartOffsetDeg` (30–180° par défaut), autour d'un axe aléatoire. Cela évite les essais trop faciles, où la pièce serait déjà presque alignée.
- `sameOrientationsForBothTechniques` (coché par défaut) : la Manette et la Main reçoivent **le même jeu de 5 orientations**, dans un ordre mélangé. La difficulté est donc identique entre les deux conditions, et la comparaison reste juste.
- La graine aléatoire dépend du numéro de participant : les tirages sont reproductibles. Ils sont notés dans `session.json` et dans `trials_extended.csv`.
- L'entraînement utilise lui aussi des orientations aléatoires, différentes de celles des essais enregistrés.
- Le mode *liste fixe* (ancienne version : orientation initiale fixe et rotations définies) reste disponible dans `orientationMode`.

**Validation** : avec `Validation Mode = Bouton uniquement` (défaut), l'essai se termine quand le participant valide. L'essai suivant démarre alors aussitôt, après `interTrialDelaySec`, avec de nouvelles orientations.
- `PokeButton` (action *Valider*) : on touche la zone avec le bout de l'index ou avec la manette. Les doigts et les manettes sont détectés automatiquement.
- `ControllerValidationInput` : bouton A/X, actif uniquement pendant le bloc Manette.
- Touche `V` ou bouton de l'inspecteur : forçage par l'expérimentateur, sert au dépannage.
- Les modes *Relâcher dans la tolérance* existent encore en option. Ils utilisent `alignmentToleranceDeg`, qui sert aussi à la couleur d'aide du fantôme en entraînement. Ce seuil n'apparaît **pas** dans les données.

---

## 5. Interface (UI)

`ExperimentUIBridge` ne contient **aucun texte en dur**. Les messages sont dans `ExperimentConfig > Messages`. Deux façons de l'utiliser :
- glisser des `TextMeshPro` dans *Instruction Text*, *Trial Counter Text*, *Technique Text* (participant) et *Experimenter Text* (écran PC) ;
- ou brancher les `UnityEvent<string>` (`onInstruction`, `onTrialCounter`…) sur l'UI maison.

On peut aussi afficher des objets selon la phase (`Show During Setup/Training/Recording…`) et réagir à `onTrialEnded(précision)` en fin d'essai (son, effet…).

Des boutons dans la scène peuvent faire avancer l'expérience : un `PokeButton` avec l'action *Avancer*, ou un bouton UI qui appelle `ExperimentManager.Advance()`.

---

## 6. Déroulé d'une passation (côté expérimentateur)

L'idéal est de lancer via **Quest Link** depuis le PC pour avoir le clavier et le panneau d'infos.

| Touche | Action |
|---|---|
| `↑` / `↓` | Numéro de participant (avant de démarrer). Le prochain numéro est mémorisé automatiquement. |
| `Entrée` | **Avancer** : démarrer, puis fin d'entraînement vers les 5 essais, puis bloc suivant, puis participant suivant |
| `R` | Annuler et **refaire l'essai en cours**, avec les mêmes orientations (bug de tracking). C'est noté dans `events.csv`. |
| `C` | Recentrer la station devant le participant (hauteur adaptée) |
| `V` | Forcer la validation |
| `Échap` ×2 | Interrompre la session (les données déjà écrites sont gardées) |
| `F1` | Masquer/afficher le panneau |

1. **Setup** : régler le numéro, ce qui affiche l'ordre prévu. L'ordre est automatique : impair = MM→MH, pair = MH→MM, donc exactement 50/50. Appuyer sur `Entrée`.
2. **Bloc 1, entraînement** : essais non enregistrés, avec un fantôme coloré comme aide (désactivable). Quand la manipulation est fluide, appuyer sur `Entrée`.
3. **Bloc 1, 5 essais enregistrés**, sans aide visuelle. Après chaque validation, l'essai suivant démarre tout seul avec de nouvelles orientations.
4. **Bloc terminé** : retrait du casque et questionnaire 2. Puis `Entrée`.
5. **Bloc 2** : même déroulé, avec l'autre technique.
6. **Terminé** : questionnaire 3 et débriefing. `Entrée` passe au participant suivant.

Si le casque est retiré pendant un essai (l'application passe en pause), l'essai est **annulé puis recommencé** à la reprise, pour ne pas fausser le temps.

**Sans PC (build autonome)** : mettre des `PokeButton` *Avancer* dans la scène. On peut aussi régler `trainingAutoEndAfterTrials` (ex. 3) pour que l'entraînement se termine automatiquement.

---

## 7. Données produites

Emplacement : `Application.persistentDataPath/ExperimentData/`
- **Éditeur / PC** : menu *Tools > Rotation Experiment > Ouvrir le dossier des données*
- **Quest** : `/sdcard/Android/data/<package.name>/files/ExperimentData/`
  Récupération avec Meta Quest Developer Hub (onglet *Device Manager > Files*), avec SideQuest, ou avec :
  `adb pull /sdcard/Android/data/<package.name>/files/ExperimentData ./ExperimentData`

| Fichier | Contenu |
|---|---|
| `trials.csv` | **Les 3 variables objectives** : `ParticipantID;OrdrePassage;Technique;EssaiNum;TempsExecution_s;Precision_pct;NbReprises_Clutch` |
| `trials_extended.csv` | Les mêmes colonnes, plus : bloc, écart de départ, orientations initiale et cible (Euler), saisies (fusionnées / brutes), pertes de tracking, temps tenu, cause de fin, source de validation |
| `events.csv` | Journal horodaté : début/fin d'essai, chaque saisie/relâchement, validations ignorées, pertes de tracking, pauses… |
| `kinematics.csv` | 30 Hz pendant les essais enregistrés : orientation de la pièce, précision instantanée, pose de la tête et des manettes/poignets. Sert à repérer les contorsions du poignet. |
| `summary.csv` | Moyennes et écarts-types (n−1) du temps, de la précision et des reprises, par technique |
| `session.json` | Métadonnées : appareil, versions, ordre, graine, orientations de chaque essai, **copie de toute la config** |
| `ALL_*.csv` (dossier parent) | Tous les participants à la suite, prêts pour Excel |

Exemple de `trials.csv` :
```
ParticipantID;OrdrePassage;Technique;EssaiNum;TempsExecution_s;Precision_pct;NbReprises_Clutch
P01;MM_MH;Manette;1;3.450;98.67;1
P01;MM_MH;Manette;2;5.120;96.22;2
```

**Définitions des variables objectives (à reporter dans la méthode) :**
- *TempsExecution_s* : de la **première saisie** à la validation.
- *Precision_pct* : degré d'alignement de la pièce avec le fantôme au moment de la validation, `100 × (1 − écart / 180°)`. L'écart est le plus petit angle de rotation entre les deux orientations (0–180°). Donc 100 % = parfaitement alignée, 50 % = 90° d'écart, 0 % = orientation opposée. Si la pièce a des symétries (`symmetryEulerAngles`), c'est l'orientation équivalente la plus proche qui compte.
- *NbReprises_Clutch* : saisies − 1 (la première prise n'est pas une reprise). Une option permet de compter toutes les saisies. Un relâchement de moins de `regrabMergeWindowSec` (0,12 s) est traité comme un glitch de tracking : il n'est **pas** compté, mais il reste visible dans `NbSaisiesBrutes`.

⚠️ **Excel en français** : avec le séparateur décimal *Point*, Excel FR peut lire `3.45` comme une date. Il faut soit régler `decimalSeparator = Virgule` dans la config, soit importer avec *Données > À partir d'un fichier texte* en choisissant « . » comme séparateur décimal.

Les questionnaires (SUS, NASA-TLX, VEQ) restent sur Google Forms. Il faut utiliser **le même identifiant P01, P02…** dans les formulaires pour pouvoir joindre les données.

---

## 8. Paramètres à valider pendant les essais pilotes

Tous ces paramètres sont dans `ExperimentConfig`, ou sur les composants indiqués :
- `minStartOffsetDeg` / `maxStartOffsetDeg` (30–180°) : écart de départ entre la pièce et le fantôme ;
- `trialsPerBlock` (5) et `sameOrientationsForBothTechniques` ;
- `maxTrialDurationSec` (60 s) : temps au-delà duquel l'essai est clos avec la précision atteinte ;
- `interTrialDelaySec` (1,5 s) : pause avant l'essai suivant ;
- `RotationGrabber.grabRadius` (6 cm manette, 5 cm main) ;
- `PinchGrabSignal.pinchOnDistance` / `pinchOffDistance` (2 / 3,5 cm) ;
- position de la zone de validation et hauteur de la station (`StationPlacer.heightOffset`).

---

## 9. Liste des scripts

| Script | Rôle |
|---|---|
| `Core/ExperimentConfig` | Tous les paramètres du protocole (asset) |
| `Core/ExperimentManager` | Machine à états : Setup, Entraînement, Essais, Pause bloc, Fin |
| `Core/ManipulatedPiece` | Pièce : saisies, reprises, verrouillage de position, écart avec le fantôme (précision) |
| `Core/GhostTarget` | Fantôme : orientation cible et couleur d'aide optionnelle |
| `Core/ExperimentTypes` | Enums et structures (Technique, résultats…) |
| `Grabbing/RotationGrabber` | Saisie rotation seule, 1:1, commune MM/MH |
| `Grabbing/ControllerButtonGrabSignal` | Gâchette manette (API XR native, sans toolkit) |
| `Grabbing/PinchGrabSignal` | Pincement pouce-index (n'importe quel rig de main) |
| `Grabbing/ExternalGrabSignal` | Signal piloté par un autre script ou un UnityEvent |
| `Grabbing/DesktopTestGrabber` | Test souris dans l'éditeur |
| `Interaction/PokeButton` | Zone de validation / boutons 3D au toucher |
| `Interaction/ControllerValidationInput` | Validation par A/X |
| `Interaction/TechniqueSwitcher` | Active la bonne technique par bloc |
| `Interaction/StationPlacer` | Place la station devant le participant |
| `Interaction/ExperimenterControls` | Raccourcis clavier et panneau PC |
| `Input/InputCompat` | Clavier/souris (ancien et nouveau systèmes) et boutons XR |
| `Data/DataLogger` | Écriture CSV / JSON |
| `UI/ExperimentUIBridge` | Lien avec l'UI du designer |
| `Editor/*` | Menus de création, inspecteur avec vérifications et boutons |

---

## 10. Dépannage

- **La pièce ne se saisit pas** : vérifier les colliders de la pièce et le `grabRadius`. Sélectionner le grabber pour voir sa sphère dans la vue Scene. En Main, regarder `currentDistance` dans le `PinchGrabSignal` pendant un pincement.
- **La pièce bouge de place** : `ManipulatedPiece.lockPosition` doit être coché. En XRI, décocher *Track Position*.
- **Les deux techniques marchent en même temps** : il manque un `TechniqueSwitcher`, ou des interactors du toolkit ne sont pas listés dedans.
- **Validation accidentelle** : éloigner la zone de la pièce, et augmenter `cooldownSec` sur le `PokeButton` si besoin.
- **« Des données existent déjà pour P0X »** : le numéro de participant est déjà utilisé. Changer de numéro avec ↑/↓.
- **Remettre le compteur à P01** : *Tools > Rotation Experiment > Remettre le compteur de participants à 1*. Sur le casque, effacer les données de l'application.
