using System;
using UnityEngine;

namespace CEIM
{
    /// <summary>
    /// Déroule UN essai :
    ///   1. oriente le fantôme (fixe, ou enchaîné : voir ExperimentSettings.ChainGhost), puis place la pièce
    ///      à son orientation de départ (OrientationSeries) ;
    ///   2. attend la 1re saisie, qui lance le chrono ;
    ///   3. termine quand la pièce est relâchée et que le bouton Valider est touché (nouveau contact),
    ///      ou quand le temps limité est écoulé (la dernière orientation de la pièce est mesurée) ;
    ///   4. mesure l'écart pièce ↔ fantôme et produit un TrialResult.
    /// La fenêtre du bouton Valider n'est visible que pendant l'essai (de l'étape 1 à la fin).
    /// L'enchaînement des essais est fait par ExperimentManager.
    /// </summary>
    public class TrialRunner : MonoBehaviour
    {
        public enum TrialState { Inactif, AttentePremiereSaisie, EnCours, Termine }

        [SerializeField] private ExperimentSettings settings;
        [SerializeField] private ManipulatedPiece piece;

        [Tooltip("Le fantôme (Station > Fantome) : son orientation est la cible.")]
        [SerializeField] private Transform ghost;

        [Tooltip("La zone à toucher pour valider : le TouchZone du bouton Valider (Station > FenetreValider > BoutonValider).")]
        [SerializeField] private TouchZone validationZone;

        [Tooltip("Fenêtre du bouton Valider (Station > FenetreValider) : visible seulement pendant un essai.")]
        [SerializeField] private GameObject validationWindow;

        [Header("État (lecture seule, pour le débogage)")]
        [SerializeField] private TrialState state = TrialState.Inactif;
        [SerializeField] private float elapsed;
        [SerializeField] private float remaining;
        [SerializeField] private float currentErrorDeg;

        /// <summary>Appelé au début de chaque essai, une fois la pièce placée (angle initial connu).</summary>
        public event Action<TrialResult> Started;

        /// <summary>Appelé à la fin de chaque essai.</summary>
        public event Action<TrialResult> Finished;

        public TrialState State => state;

        /// <summary>Résultat du dernier essai terminé.</summary>
        public TrialResult LastResult => current;

        /// <summary>Temps restant (s) si le temps limité est activé, sinon -1. Pour l'interface (étape 2d).</summary>
        public float Remaining => settings.UseTimeLimit ? remaining : -1f;

        private TrialResult current;
        private float startTime;
        private float timeLimit; // durée limite de l'essai en cours (dépend de la série)
        private bool wasTouched;
        private Quaternion baseGhostRotation; // orientation réglée sur Station > Fantome (1er essai de chaque série)

        private void Awake()
        {
            if (settings == null) Fail("Settings");
            else if (piece == null) Fail("Piece");
            else if (ghost == null) Fail("Ghost");
            else if (validationZone == null) Fail("Validation Zone");
            else if (validationWindow == null) Fail("Validation Window");
            else if (!validationZone.transform.IsChildOf(validationWindow.transform))
            {
                Debug.LogError($"[{name}] TrialRunner : 'Validation Zone' doit se trouver dans 'Validation Window' " +
                               "(sinon le bouton resterait actif quand la fenêtre est masquée).", this);
                enabled = false;
            }
            if (enabled)
            {
                validationWindow.SetActive(false); // masquée hors des essais
                baseGhostRotation = ghost.rotation;
            }
        }

        private void Fail(string field)
        {
            Debug.LogError($"[{name}] TrialRunner : le champ '{field}' n'est pas assigné dans l'Inspector.", this);
            enabled = false;
        }

        private void OnEnable() => piece.Taken += OnPieceTaken;
        private void OnDisable() => piece.Taken -= OnPieceTaken;

        private void Start()
        {
            if (!settings.enabled)
            {
                Debug.LogError($"[{name}] TrialRunner : ExperimentSettings est désactivé (voir l'erreur au-dessus).", this);
                enabled = false;
            }
        }

        /// <summary>Prépare et lance l'essai 'index' (0 = premier) de la série indiquée.</summary>
        public void StartTrial(Technique technique, TrialSeries series, int index)
        {
            float angle = settings.Angle(series, index);
            Vector3 axis = OrientationSeries.Axis(settings.Seed, technique, series, index);
            ghost.rotation = settings.ChainGhost
                ? OrientationSeries.GhostRotation(baseGhostRotation, settings, technique, series, index)
                : baseGhostRotation;
            piece.Rotation = OrientationSeries.StartRotation(ghost.rotation, angle, axis);
            piece.ResetGrabCount();

            current = new TrialResult
            {
                Technique = technique,
                Series = series,
                TrialNumber = index + 1,
                GhostRotation = ghost.rotation,
                InitialAngleDeg = Quaternion.Angle(piece.Rotation, ghost.rotation),
            };
            elapsed = 0f;
            timeLimit = settings.TimeLimit(series);
            remaining = timeLimit;
            validationWindow.SetActive(true);
            wasTouched = validationZone.IsTouched; // un contact déjà en cours ne compte pas
            state = TrialState.AttentePremiereSaisie;
            Started?.Invoke(current);
        }

        private void OnPieceTaken(RotationGrabber grabber)
        {
            if (state != TrialState.AttentePremiereSaisie) return;
            startTime = Time.time;
            state = TrialState.EnCours;
        }

        private void LateUpdate()
        {
            currentErrorDeg = Quaternion.Angle(piece.Rotation, ghost.rotation);

            bool touched = validationZone.IsTouched;
            bool newTouch = touched && !wasTouched;
            wasTouched = touched;

            if (state != TrialState.EnCours) return;
            elapsed = Time.time - startTime;
            remaining = Mathf.Max(0f, timeLimit - elapsed);

            if (settings.UseTimeLimit && elapsed >= timeLimit)
            {
                elapsed = timeLimit;
                piece.ForceRelease();
                Finish(TrialEndCause.TempsEcoule);
            }
            else if (newTouch && piece.CurrentGrabber == null) Finish(TrialEndCause.Validation);
        }

        private void Finish(TrialEndCause cause)
        {
            state = TrialState.Termine;
            validationWindow.SetActive(false);
            current.DurationS = elapsed;
            current.FinalErrorDeg = Quaternion.Angle(piece.Rotation, ghost.rotation);
            current.GrabCount = piece.GrabCount;
            current.EndCause = cause;
            Debug.Log($"[{name}] Essai terminé : {current}", this);
            Finished?.Invoke(current);
        }
    }
}
