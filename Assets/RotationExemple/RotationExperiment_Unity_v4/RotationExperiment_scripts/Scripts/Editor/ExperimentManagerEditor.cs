// =====================================================================================
//  Inspecteur de l'ExperimentManager :
//   * en édition : vérifie la scène (références manquantes, grabbers, zone de validation…)
//   * en Play : état en direct + boutons (Avancer, Valider, Refaire l'essai, Interrompre…)
// =====================================================================================
using UnityEditor;
using UnityEngine;

namespace RotationExperiment.EditorTools
{
    [CustomEditor(typeof(ExperimentManager))]
    public class ExperimentManagerEditor : Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            var m = (ExperimentManager)target;

            if (Application.isPlaying) DrawRuntimePanel(m);
            else DrawSceneChecks(m);

            EditorGUILayout.Space(6);
            DrawDefaultInspector();
        }

        private static void DrawRuntimePanel(ExperimentManager m)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("État en direct", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Phase", m.Phase.ToString());
            EditorGUILayout.LabelField("Participant", m.ParticipantId);
            EditorGUILayout.LabelField("Ordre", m.Phase == ExperimentPhase.Setup ? m.PreviewOrder() + " (prévu)" : TechniqueLabels.Csv(m.Order));
            if (m.HasTechnique) EditorGUILayout.LabelField("Bloc / technique", $"{m.BlockIndex + 1}/2 — {TechniqueLabels.Display(m.CurrentTechnique)}");
            if (m.IsTrialActive)
            {
                EditorGUILayout.LabelField("Essai", m.IsTrainingTrial ? $"entraînement #{m.TrialNumber}" : $"{m.TrialNumber}/{m.TrialsInBlock}");
                EditorGUILayout.LabelField("Précision", $"{m.CurrentPrecision:0.0} %");
                EditorGUILayout.LabelField("Temps", m.TimerStarted ? $"{m.CurrentTrialTime:0.00} s" : "(pas encore saisie)");
                if (m.piece != null) EditorGUILayout.LabelField("Saisies", $"{m.piece.GrabCount} (brut {m.piece.RawGrabCount}){(m.piece.IsGrabbed ? "  — TENUE" : "")}");
            }
            if (!string.IsNullOrEmpty(m.LastWarning)) EditorGUILayout.HelpBox(m.LastWarning, MessageType.Warning);

            EditorGUILayout.Space(4);
            using (new EditorGUI.DisabledScope(!m.CanAdvance))
            {
                string label;
                switch (m.Phase)
                {
                    case ExperimentPhase.Setup: label = "▶ Démarrer la session"; break;
                    case ExperimentPhase.Training: label = "▶ Fin d'entraînement → essais enregistrés"; break;
                    case ExperimentPhase.BlockFinished: label = "▶ Bloc suivant"; break;
                    case ExperimentPhase.Finished: label = "▶ Participant suivant"; break;
                    default: label = "▶ Avancer"; break;
                }
                if (GUILayout.Button(label, GUILayout.Height(28))) m.Advance();
            }
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(!m.IsTrialActive))
            {
                if (GUILayout.Button("Valider l'essai")) m.RequestValidation(ValidationSource.Keyboard);
                if (GUILayout.Button("Refaire l'essai")) m.RestartCurrentTrial();
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(m.Phase != ExperimentPhase.Setup))
            {
                if (GUILayout.Button("Participant −")) m.DecrementParticipant();
                if (GUILayout.Button("Participant +")) m.IncrementParticipant();
            }
            if (GUILayout.Button("Recentrer station")) m.PlaceStationNow();
            EditorGUILayout.EndHorizontal();
            using (new EditorGUI.DisabledScope(!m.SessionRunning))
            {
                if (GUILayout.Button("Interrompre la session")) m.AbortSession();
            }
            if (m.dataLogger != null && !string.IsNullOrEmpty(m.dataLogger.SessionDirectory))
            {
                if (GUILayout.Button("Ouvrir le dossier de la session")) EditorUtility.RevealInFinder(m.dataLogger.SessionDirectory);
            }
            EditorGUILayout.EndVertical();
        }

        private static void DrawSceneChecks(ExperimentManager m)
        {
            int issues = 0;
            void Warn(string msg, MessageType t = MessageType.Warning) { EditorGUILayout.HelpBox(msg, t); issues++; }

            if (m.config == null) Warn("Assigner une ExperimentConfig (Tools > Rotation Experiment > Créer le rig…).", MessageType.Error);
            if (m.piece == null && SceneQuery.FindAny<ManipulatedPiece>() == null) Warn("Aucune ManipulatedPiece dans la scène.", MessageType.Error);
            if (m.ghost == null && SceneQuery.FindAny<GhostTarget>() == null) Warn("Aucun GhostTarget (pièce fantôme) dans la scène.");

            var grabbers = SceneQuery.FindAll<RotationGrabber>();
            bool hasCtrl = false, hasHand = false;
            foreach (var g in grabbers)
            {
                if (g.technique == Technique.Controller) hasCtrl = true; else hasHand = true;
                if (g.signal == null && g.GetComponent<GrabSignal>() == null) Warn($"RotationGrabber '{g.name}' n'a pas de GrabSignal.");
            }
            var piece = m.piece != null ? m.piece : SceneQuery.FindAny<ManipulatedPiece>();
            bool externalPath = piece != null && piece.toolkitComponentsToToggle.Count > 0;
            if (!externalPath)
            {
                if (!hasCtrl) Warn("Aucun RotationGrabber 'Manette'. (Ignorer si la saisie passe par XRI/Meta SDK et NotifyGrab/NotifyRelease.)", MessageType.Info);
                if (!hasHand) Warn("Aucun RotationGrabber 'Main virtuelle'. (Ignorer si la saisie passe par XRI/Meta SDK.)", MessageType.Info);
            }

            bool hasValidateZone = false;
            foreach (var p in SceneQuery.FindAll<PokeButton>())
                if (p.action == PokeAction.Validate) hasValidateZone = true;
            if (m.config != null && m.config.validationMode != ValidationMode.ReleaseInTolerance && !hasValidateZone)
                Warn("Aucun PokeButton 'Valider' : en Main virtuelle, le participant ne pourra pas valider ses essais.");

            if (SceneQuery.FindAny<ExperimentUIBridge>() == null) Warn("Aucun ExperimentUIBridge : aucune consigne ne sera affichée.", MessageType.Info);
            if (SceneQuery.FindAny<TechniqueSwitcher>() == null) Warn("Aucun TechniqueSwitcher : les deux techniques resteront actives en même temps.", MessageType.Info);

            if (issues == 0) EditorGUILayout.HelpBox("Scène OK ✔", MessageType.None);
        }
    }
}
