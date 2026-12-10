// =====================================================================================
//  ExperimenterControls — raccourcis clavier de l'expérimentateur + panneau d'infos
//  affiché sur l'écran du PC (Game view / fenêtre miroir avec Quest Link).
//  Le panneau OnGUI n'apparaît PAS dans le casque.
//
//  Par défaut :
//    Entrée        Avancer (démarrer / fin d'entraînement / bloc suivant / participant suivant)
//    Flèches ↑ ↓   Numéro de participant +1 / -1 (avant la session)
//    V             Valider l'essai en cours (dépannage)
//    R             Annuler et recommencer l'essai en cours (bug de tracking…)
//    C             Recentrer la station devant le participant
//    Échap x2      Interrompre la session
//    F1            Afficher / masquer le panneau
//
//  En build autonome sur Quest (sans PC) : utiliser des PokeButton (action "Avancer"),
//  ou config.trainingAutoEndAfterTrials pour terminer l'entraînement automatiquement.
// =====================================================================================
using UnityEngine;

namespace RotationExperiment
{
    public class ExperimenterControls : MonoBehaviour
    {
        public ExperimentManager manager;

        [Header("Touches")]
        public KeyCode advanceKey = KeyCode.Return;
        public KeyCode participantUpKey = KeyCode.UpArrow;
        public KeyCode participantDownKey = KeyCode.DownArrow;
        public KeyCode validateKey = KeyCode.V;
        public KeyCode restartTrialKey = KeyCode.R;
        public KeyCode recenterKey = KeyCode.C;
        public KeyCode abortKey = KeyCode.Escape;
        public KeyCode toggleOverlayKey = KeyCode.F1;

        [Header("Panneau (écran PC)")]
        public bool showOverlay = true;
        [Range(10, 40)] public int fontSize = 16;

        private float _abortArmedUntil = -1f;
        private GUIStyle _style;
        private string _flash = "";
        private float _flashUntil;

        private void Awake()
        {
            if (manager == null) manager = SceneQuery.FindAny<ExperimentManager>();
        }

        private void Update()
        {
            if (manager == null) return;

            if (KeyboardCompat.GetKeyDown(advanceKey) || KeyboardCompat.GetKeyDown(KeyCode.KeypadEnter)) manager.Advance();
            if (KeyboardCompat.GetKeyDown(participantUpKey)) manager.IncrementParticipant();
            if (KeyboardCompat.GetKeyDown(participantDownKey)) manager.DecrementParticipant();
            if (KeyboardCompat.GetKeyDown(validateKey)) manager.RequestValidation(ValidationSource.Keyboard);
            if (KeyboardCompat.GetKeyDown(restartTrialKey)) { manager.RestartCurrentTrial(); Flash("Essai recommencé"); }
            if (KeyboardCompat.GetKeyDown(recenterKey)) { manager.PlaceStationNow(); Flash("Station recentrée"); }
            if (KeyboardCompat.GetKeyDown(toggleOverlayKey)) showOverlay = !showOverlay;

            if (KeyboardCompat.GetKeyDown(abortKey))
            {
                if (Time.unscaledTime < _abortArmedUntil) { manager.AbortSession(); _abortArmedUntil = -1f; Flash("Session interrompue"); }
                else { _abortArmedUntil = Time.unscaledTime + 2f; Flash("Appuyer encore sur Échap pour interrompre la session"); }
            }
        }

        private void Flash(string msg) { _flash = msg; _flashUntil = Time.unscaledTime + 2.5f; }

        private void OnGUI()
        {
            if (!showOverlay || manager == null || manager.config == null) return;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, wordWrap = true, richText = false };
                _style.normal.textColor = Color.white;
            }
            _style.fontSize = fontSize;

            string text =
                $"EXPÉRIENCE ROTATION — {manager.Phase}\n" +
                $"Participant : {manager.ParticipantId}   " +
                (manager.Phase == ExperimentPhase.Setup ? $"Ordre prévu : {manager.PreviewOrder()}" : $"Ordre : {TechniqueLabels.Csv(manager.Order)}") + "\n" +
                (manager.HasTechnique ? $"Bloc {manager.BlockIndex + 1}/2 — {TechniqueLabels.Display(manager.CurrentTechnique)}\n" : "") +
                (manager.Phase == ExperimentPhase.Training ? $"Entraînement — essai {manager.TrialNumber}\n" : "") +
                (manager.Phase == ExperimentPhase.Recording || manager.Phase == ExperimentPhase.InterTrial ? $"Essai {manager.TrialNumber}/{manager.TrialsInBlock}\n" : "") +
                (manager.IsTrialActive ? $"Précision : {manager.CurrentPrecision:0.0} %   Temps : {manager.CurrentTrialTime:0.00} s   Saisies : {manager.piece.GrabCount}{(manager.piece.IsGrabbed ? "  [TENUE]" : "")}\n" : "") +
                (string.IsNullOrEmpty(manager.LastWarning) ? "" : manager.LastWarning + "\n") +
                "\nEntrée = avancer · ↑↓ = participant · V = valider · R = refaire l'essai · C = recentrer · Échap×2 = stop · F1 = masquer" +
                (Time.unscaledTime < _flashUntil ? "\n>> " + _flash : "");

            float w = Mathf.Min(Screen.width - 20, 760);
            float h = _style.CalcHeight(new GUIContent(text), w);
            GUI.Box(new Rect(10, 10, w, h + 10), text, _style);
        }
    }
}
