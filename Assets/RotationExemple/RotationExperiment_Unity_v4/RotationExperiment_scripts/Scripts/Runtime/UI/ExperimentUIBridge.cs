// =====================================================================================
//  ExperimentUIBridge — relie l'expérience à l'interface faite par le designer.
//  Deux façons de s'en servir (au choix, cumulables) :
//    1) glisser des TextMeshPro dans les champs "textes" ;
//    2) brancher les UnityEvent<string> sur n'importe quoi (UI custom, son, animation…).
//  Aucun texte n'est codé en dur ici : les messages viennent de l'ExperimentConfig.
// =====================================================================================
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace RotationExperiment
{
    public class ExperimentUIBridge : MonoBehaviour
    {
        [Header("Textes (optionnels) — vus par le participant dans le casque")]
        [Tooltip("Consigne principale.")]
        public TMP_Text instructionText;

        [Tooltip("Compteur 'Essai 3 / 5'.")]
        public TMP_Text trialCounterText;

        [Tooltip("Technique en cours ('Manette' / 'Main virtuelle').")]
        public TMP_Text techniqueText;

        [Header("Texte (optionnel) — infos expérimentateur (ex : écran miroir PC)")]
        public TMP_Text experimenterText;

        [Header("Objets à afficher selon la phase (optionnels)")]
        public GameObject showDuringSetup;
        public GameObject showDuringTraining;
        public GameObject showDuringRecording;
        public GameObject showWhenBlockFinished;
        public GameObject showWhenFinished;

        [Header("Événements")]
        public UnityEvent<string> onInstruction;
        public UnityEvent<string> onTrialCounter;
        public UnityEvent<string> onTechnique;
        public UnityEvent<string> onExperimenterStatus;
        public UnityEvent<ExperimentPhase> onPhaseChanged;
        [Tooltip("Appelé à la fin de chaque essai avec la précision obtenue (%).")]
        public UnityEvent<float> onTrialEnded;

        public void SetInstruction(string msg)
        {
            if (instructionText != null) instructionText.text = msg;
            onInstruction?.Invoke(msg);
        }

        public void SetTrialCounter(string msg)
        {
            if (trialCounterText != null) trialCounterText.text = msg;
            onTrialCounter?.Invoke(msg);
        }

        public void SetTechnique(string msg)
        {
            if (techniqueText != null) techniqueText.text = msg;
            onTechnique?.Invoke(msg);
        }

        public void SetExperimenterStatus(string msg)
        {
            if (experimenterText != null) experimenterText.text = msg;
            onExperimenterStatus?.Invoke(msg);
        }

        public void SetPhase(ExperimentPhase phase)
        {
            Toggle(showDuringSetup, phase == ExperimentPhase.Setup);
            Toggle(showDuringTraining, phase == ExperimentPhase.Training);
            Toggle(showDuringRecording, phase == ExperimentPhase.Recording || phase == ExperimentPhase.InterTrial);
            Toggle(showWhenBlockFinished, phase == ExperimentPhase.BlockFinished);
            Toggle(showWhenFinished, phase == ExperimentPhase.Finished);
            onPhaseChanged?.Invoke(phase);
        }

        public void NotifyTrialEnded(float precisionPct)
        {
            onTrialEnded?.Invoke(precisionPct);
        }

        private static void Toggle(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on) go.SetActive(on);
        }
    }
}
