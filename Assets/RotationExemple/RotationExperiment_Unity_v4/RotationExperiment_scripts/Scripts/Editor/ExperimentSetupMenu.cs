// =====================================================================================
//  Menus d'installation rapide :
//    Tools > Rotation Experiment > Créer le rig d'expérience dans la scène
//    Tools > Rotation Experiment > Ouvrir le dossier des données
//    Tools > Rotation Experiment > Remettre le compteur de participants à 1
//    GameObject > Rotation Experiment > Ajouter grabber MANETTE sur la sélection
//    GameObject > Rotation Experiment > Ajouter grabber MAIN sur la sélection
// =====================================================================================
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RotationExperiment.EditorTools
{
    public static class ExperimentSetupMenu
    {
        private const string ConfigFolder = "Assets/RotationExperiment/Config";
        private const string ConfigPath = ConfigFolder + "/ExperimentConfig.asset";

        // ------------------------------------------------------------------ rig complet
        [MenuItem("Tools/Rotation Experiment/Créer le rig d'expérience dans la scène", priority = 0)]
        public static void CreateRig()
        {
            var config = FindOrCreateConfig();

            // --- Système
            var system = new GameObject("[Experiment System]");
            Undo.RegisterCreatedObjectUndo(system, "Créer rig expérience");
            var manager = system.AddComponent<ExperimentManager>();
            var logger = system.AddComponent<DataLogger>();
            var switcher = system.AddComponent<TechniqueSwitcher>();
            var ui = system.AddComponent<ExperimentUIBridge>();
            system.AddComponent<ExperimenterControls>();
            system.AddComponent<ControllerValidationInput>();
            var desktop = system.AddComponent<DesktopTestGrabber>();

            // --- Station (pièce + fantôme + zone de validation)
            var station = new GameObject("Station");
            Undo.RegisterCreatedObjectUndo(station, "Créer rig expérience");
            station.transform.position = new Vector3(0f, 1.1f, 0.45f);
            var placer = station.AddComponent<StationPlacer>();
            placer.stationRoot = station.transform;

            var pieceGo = new GameObject("Piece  (remplacer 'Model' par la pièce mécanique)");
            pieceGo.transform.SetParent(station.transform, false);
            var piece = pieceGo.AddComponent<ManipulatedPiece>();
            BuildPlaceholderModel(pieceGo.transform, keepColliders: true);

            var ghostGo = new GameObject("Ghost  (même modèle, matériau transparent)");
            ghostGo.transform.SetParent(station.transform, false);
            ghostGo.transform.localPosition = new Vector3(0.32f, 0f, 0f);
            var ghost = ghostGo.AddComponent<GhostTarget>();
            BuildPlaceholderModel(ghostGo.transform, keepColliders: false);

            var zone = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            zone.name = "ValidationZone  (toucher pour valider)";
            zone.transform.SetParent(station.transform, false);
            zone.transform.localPosition = new Vector3(-0.28f, -0.12f, -0.05f);
            zone.transform.localScale = Vector3.one * 0.07f;
            zone.GetComponent<Collider>().isTrigger = true;
            var poke = zone.AddComponent<PokeButton>();
            poke.action = PokeAction.Validate;
            poke.zoneCollider = zone.GetComponent<Collider>();
            poke.feedbackRenderer = zone.GetComponent<Renderer>();

            // --- Câblage
            manager.config = config;
            manager.piece = piece;
            manager.ghost = ghost;
            manager.dataLogger = logger;
            manager.techniqueSwitcher = switcher;
            manager.ui = ui;
            manager.stationPlacer = placer;
            desktop.piece = piece;
            poke.manager = manager;

            Selection.activeGameObject = system;
            EditorGUIUtility.PingObject(system);
            Debug.Log("[RotationExperiment] Rig créé. Étapes suivantes : remplacer les modèles, ajouter les grabbers sur les manettes/mains " +
                      "(GameObject > Rotation Experiment), brancher l'UI dans ExperimentUIBridge. Voir README.");
        }

        private static void BuildPlaceholderModel(Transform parent, bool keepColliders)
        {
            // Forme volontairement asymétrique pour voir l'orientation (corps + ergot + plaque).
            var model = new GameObject("Model");
            model.transform.SetParent(parent, false);
            AddBox(model.transform, "Corps", Vector3.zero, new Vector3(0.14f, 0.07f, 0.07f), keepColliders);
            AddBox(model.transform, "Ergot", new Vector3(0.05f, 0.06f, 0f), new Vector3(0.03f, 0.05f, 0.03f), keepColliders);
            AddBox(model.transform, "Plaque", new Vector3(-0.06f, 0f, 0.045f), new Vector3(0.02f, 0.09f, 0.02f), keepColliders);
        }

        private static void AddBox(Transform parent, string name, Vector3 pos, Vector3 scale, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        private static ExperimentConfig FindOrCreateConfig()
        {
            var guids = AssetDatabase.FindAssets("t:ExperimentConfig");
            if (guids.Length > 0)
                return AssetDatabase.LoadAssetAtPath<ExperimentConfig>(AssetDatabase.GUIDToAssetPath(guids[0]));

            if (!AssetDatabase.IsValidFolder("Assets/RotationExperiment")) AssetDatabase.CreateFolder("Assets", "RotationExperiment");
            if (!AssetDatabase.IsValidFolder(ConfigFolder)) AssetDatabase.CreateFolder("Assets/RotationExperiment", "Config");
            var cfg = ScriptableObject.CreateInstance<ExperimentConfig>();
            AssetDatabase.CreateAsset(cfg, ConfigPath);
            AssetDatabase.SaveAssets();
            return cfg;
        }

        // ------------------------------------------------------------------ grabbers
        [MenuItem("GameObject/Rotation Experiment/Ajouter grabber MANETTE sur la sélection", false, 10)]
        public static void AddControllerGrabber()
        {
            foreach (var go in Selection.gameObjects)
            {
                var side = GuessSide(go);
                var signal = Undo.AddComponent<ControllerButtonGrabSignal>(go);
                signal.hand = side;
                var g = Undo.AddComponent<RotationGrabber>(go);
                g.technique = Technique.Controller;
                g.side = side;
                g.signal = signal;
                g.rotationSource = go.transform;
                Debug.Log($"[RotationExperiment] Grabber Manette ({side}) ajouté sur '{go.name}'. Vérifier que c'est bien l'ancre suivie de la manette.", go);
            }
        }

        [MenuItem("GameObject/Rotation Experiment/Ajouter grabber MAIN (pincement) sur la sélection", false, 11)]
        public static void AddHandGrabber()
        {
            foreach (var go in Selection.gameObjects)
            {
                var side = GuessSide(go);
                var signal = Undo.AddComponent<PinchGrabSignal>(go);
                signal.handRoot = go.transform;
                signal.AutoFindTips();
                var g = Undo.AddComponent<RotationGrabber>(go);
                g.technique = Technique.Hand;
                g.side = side;
                g.signal = signal;
                g.rotationSource = FindByName(go.transform, "wrist") ?? FindByName(go.transform, "palm") ?? go.transform;
                g.grabRadius = 0.05f;
                string tips = (signal.thumbTip != null && signal.indexTip != null) ? "bouts de doigts trouvés" : "BOUTS DE DOIGTS NON TROUVÉS : les assigner à la main (ou ils seront cherchés au runtime)";
                Debug.Log($"[RotationExperiment] Grabber Main ({side}) ajouté sur '{go.name}' — {tips}. Source de rotation : '{g.rotationSource.name}'.", go);
            }
        }

        [MenuItem("GameObject/Rotation Experiment/Ajouter grabber MANETTE sur la sélection", true)]
        [MenuItem("GameObject/Rotation Experiment/Ajouter grabber MAIN (pincement) sur la sélection", true)]
        private static bool HasSelection() => Selection.gameObjects.Length > 0;

        private static HandSide GuessSide(GameObject go)
        {
            for (var t = go.transform; t != null; t = t.parent)
            {
                string n = t.name.ToLowerInvariant();
                if (n.Contains("left") || n.Contains("gauche") || n.StartsWith("l_") || n.EndsWith("_l") || n.Contains(" l ")) return HandSide.Left;
                if (n.Contains("right") || n.Contains("droite") || n.StartsWith("r_") || n.EndsWith("_r") || n.Contains(" r ")) return HandSide.Right;
            }
            return HandSide.Right;
        }

        private static Transform FindByName(Transform root, string part)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.ToLowerInvariant().Contains(part)) return t;
            return null;
        }

        // ------------------------------------------------------------------ données
        [MenuItem("Tools/Rotation Experiment/Ouvrir le dossier des données", priority = 20)]
        public static void OpenDataFolder()
        {
            string folder = "ExperimentData";
            var guids = AssetDatabase.FindAssets("t:ExperimentConfig");
            if (guids.Length > 0)
            {
                var cfg = AssetDatabase.LoadAssetAtPath<ExperimentConfig>(AssetDatabase.GUIDToAssetPath(guids[0]));
                if (cfg != null && !string.IsNullOrEmpty(cfg.dataFolderName)) folder = cfg.dataFolderName;
            }
            string path = Path.Combine(Application.persistentDataPath, folder);
            Directory.CreateDirectory(path);
            EditorUtility.RevealInFinder(path);
        }

        [MenuItem("Tools/Rotation Experiment/Remettre le compteur de participants à 1", priority = 21)]
        public static void ResetParticipantCounter()
        {
            if (!EditorUtility.DisplayDialog("Compteur de participants", "Remettre le prochain participant à P01 (sur cette machine) ?", "Oui", "Annuler")) return;
            PlayerPrefs.DeleteKey(ExperimentManager.NextParticipantPrefKey);
            PlayerPrefs.Save();
        }
    }
}
