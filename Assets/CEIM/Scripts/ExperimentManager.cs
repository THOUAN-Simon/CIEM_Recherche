using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CEIM
{
    /// <summary>
    /// Machine à états de l'expérience. Un seul état à la fois, affiché dans l'Inspector :
    ///
    ///   Preparation → (validation de l'écran de préparation : n° de participant et ordre)
    ///   pour chaque technique, dans l'ordre choisi :
    ///     ConsigneBloc → (Continuer) → Entrainement (N essais) → AnnonceEssais → (Continuer)
    ///     → EssaisEnregistres (N essais) → Pause (questionnaire) → (Continuer)   [pas de pause après le dernier bloc]
    ///   Fin → (après 'Restart Delay', si 'Restart After End') → Preparation, pour le participant suivant
    ///
    /// Seuls les grabbers de la technique en cours sont actifs, et seulement pendant les essais.
    /// « Continuer » : contact avec la zone 'Continue Zone' (le bouton de la fenêtre flottante),
    /// ou appel de Continue().
    /// </summary>
    public class ExperimentManager : MonoBehaviour
    {
        public enum ExperimentState
        {
            Preparation, ConsigneBloc, Entrainement, AnnonceEssais, EssaisEnregistres, Pause, Fin
        }

        [SerializeField] private ExperimentSettings settings;
        [SerializeField] private TrialRunner trialRunner;

        [Tooltip("Grabbers des manettes : Grabber_Manette_G et Grabber_Manette_D.")]
        [SerializeField] private RotationGrabber[] grabbersMM;

        [Tooltip("Grabbers des mains : Grabber_Main_G et Grabber_Main_D.")]
        [SerializeField] private RotationGrabber[] grabbersMH;

        [Tooltip("Zone à toucher pour passer à l'état suivant : le TouchZone du bouton Continuer (FenetreBouton).")]
        [SerializeField] private TouchZone continueZone;

        [Tooltip("Pause (s) entre la fin d'un essai et le début du suivant.")]
        [SerializeField, Range(0f, 5f)] private float delayBetweenTrials = 1f;

        [Tooltip("Pause (s) après un essai terminé par le temps limité : le temps de lire le message.")]
        [SerializeField, Range(0f, 10f)] private float delayAfterTimeOut = 5f;

        [Header("Boucle de fin")]
        [Tooltip("Après l'état Fin, revenir à l'écran de préparation pour le participant suivant. " +
                 "Les fichiers de données sont fermés dès l'état Fin, avant ce délai.")]
        [SerializeField] private bool restartAfterEnd = true;
        [Tooltip("Délai (s) entre l'état Fin et le retour à l'écran de préparation.")]
        [SerializeField, Range(0f, 120f)] private float restartDelay = 15f;

        [Header("État (lecture seule, pour le débogage)")]
        [SerializeField] private ExperimentState state = ExperimentState.Preparation;
        [SerializeField] private string participantId;  // P01, P02…
        [SerializeField] private TechniqueOrder order;
        [SerializeField] private int block;            // 1 ou 2
        [SerializeField] private Technique technique;
        [SerializeField] private int trialNumber;      // 1, 2, 3… dans la série en cours

        public ExperimentState State => state;
        public string ParticipantId => participantId;
        public TechniqueOrder Order => order;
        public Technique CurrentTechnique => technique;
        public int TrialNumber => trialNumber;

        /// <summary>Date et heure du début de la passation (« Valider » dans l'écran de préparation).</summary>
        public DateTime SessionStart => sessionStart;

        /// <summary>
        /// Temps (s) écoulé depuis le début de la passation, horloge réelle. Base de temps commune
        /// aux fichiers d'événements et de cinématique.
        /// </summary>
        public double SessionTime => Time.realtimeSinceStartupAsDouble - sessionStartRealtime;

        /// <summary>Appelé à chaque changement d'état. Pour l'export CSV.</summary>
        public event Action<ExperimentState> StateChanged;

        /// <summary>Appelé quand la passation commence (participant et ordre fixés). Pour l'export CSV.</summary>
        public event Action SessionStarted;

        /// <summary>Appelé quand la passation se termine (état Fin). Pour l'export CSV.</summary>
        public event Action SessionEnded;

        /// <summary>Résultats des essais enregistrés (pas de l'entraînement), pour l'export CSV de l'étape 3.</summary>
        public IReadOnlyList<TrialResult> RecordedResults => recordedResults;

        private readonly List<TrialResult> recordedResults = new List<TrialResult>();
        private bool continueRequested;
        private bool setupValidated;
        private DateTime sessionStart;
        private double sessionStartRealtime;

        private void Awake()
        {
            if (settings == null) Fail("Settings");
            else if (trialRunner == null) Fail("Trial Runner");
            else if (!AllAssigned(grabbersMM)) Fail("Grabbers MM");
            else if (!AllAssigned(grabbersMH)) Fail("Grabbers MH");
            else if (continueZone == null) Fail("Continue Zone");
        }

        private static bool AllAssigned(RotationGrabber[] grabbers)
        {
            if (grabbers == null || grabbers.Length == 0) return false;
            foreach (var g in grabbers) if (g == null) return false;
            return true;
        }

        private void Fail(string field)
        {
            Debug.LogError($"[{name}] ExperimentManager : le champ '{field}' n'est pas assigné dans l'Inspector.", this);
            enabled = false;
        }

        private void Start()
        {
            if (!settings.enabled || !trialRunner.enabled)
            {
                Debug.LogError($"[{name}] ExperimentManager : ExperimentSettings ou TrialRunner est désactivé " +
                               "(voir l'erreur au-dessus).", this);
                enabled = false;
                return;
            }
            order = settings.DefaultOrderFor(settings.DefaultParticipant);
            participantId = FormatId(settings.DefaultParticipant);
            continueZone.Touched += Continue;
            EnableGrabbers(null);
            StartCoroutine(Run());
        }

        private void OnDestroy()
        {
            if (continueZone != null) continueZone.Touched -= Continue;
        }

        private static string FormatId(int number) => $"P{number:00}";

        /// <summary>Passe à l'état suivant quand l'état courant attend « Continuer ».</summary>
        public void Continue() => continueRequested = true;

        /// <summary>Appelé par l'écran de préparation (SetupPanel) : fixe le participant et l'ordre, puis démarre.</summary>
        public void ValidateSetup(int participantNumber, TechniqueOrder chosenOrder)
        {
            if (state != ExperimentState.Preparation || setupValidated) return;
            participantId = FormatId(participantNumber);
            order = chosenOrder;
            setupValidated = true;
            Debug.Log($"[{name}] Préparation validée : participant {participantId}, ordre {order}", this);
        }

        private IEnumerator Run()
        {
            while (true)
            {
                yield return RunSession();
                if (!restartAfterEnd) yield break;
                yield return new WaitForSeconds(restartDelay);
            }
        }

        // Une passation complète, de la préparation à la fin.
        private IEnumerator RunSession()
        {
            setupValidated = false;
            continueRequested = false;
            recordedResults.Clear();
            block = 1;
            trialNumber = 0;
            SetState(ExperimentState.Preparation);
            yield return new WaitUntil(() => setupValidated);
            sessionStart = DateTime.Now;
            sessionStartRealtime = Time.realtimeSinceStartupAsDouble;
            SessionStarted?.Invoke();

            for (block = 1; block <= 2; block++)
            {
                technique = TechniqueOfBlock(block);

                SetState(ExperimentState.ConsigneBloc);
                yield return WaitContinue();

                if (settings.TrialCount(TrialSeries.Entrainement) > 0)
                {
                    SetState(ExperimentState.Entrainement);
                    yield return RunSeries(TrialSeries.Entrainement);

                    SetState(ExperimentState.AnnonceEssais);
                    yield return WaitContinue();
                }

                SetState(ExperimentState.EssaisEnregistres);
                yield return RunSeries(TrialSeries.Enregistre);

                if (block == 1)
                {
                    SetState(ExperimentState.Pause);
                    yield return WaitContinue();
                }
            }

            block = 2; // la boucle s'arrête à 3 : on garde l'affichage du dernier bloc
            SetState(ExperimentState.Fin);
            Debug.Log($"[{name}] Fin : {participantId}, {recordedResults.Count} essai(s) enregistré(s).", this);
            SessionEnded?.Invoke();
        }

        private Technique TechniqueOfBlock(int b)
        {
            bool mmFirst = order == TechniqueOrder.MM_puis_MH;
            return (b == 1) == mmFirst ? Technique.MM : Technique.MH;
        }

        private IEnumerator RunSeries(TrialSeries series)
        {
            int n = settings.TrialCount(series);
            for (int i = 0; i < n; i++)
            {
                trialNumber = i + 1;
                trialRunner.StartTrial(technique, series, i);
                EnableGrabbers(technique);
                yield return new WaitUntil(() => trialRunner.State == TrialRunner.TrialState.Termine);
                EnableGrabbers(null);

                TrialResult result = trialRunner.LastResult;
                if (series == TrialSeries.Enregistre) recordedResults.Add(result);
                bool timedOut = result.EndCause == TrialEndCause.TempsEcoule;
                yield return new WaitForSeconds(timedOut ? delayAfterTimeOut : delayBetweenTrials);
            }
            trialNumber = 0;
        }

        // Attend un nouveau « Continuer » (une demande faite avant d'entrer dans l'état ne compte pas).
        private IEnumerator WaitContinue()
        {
            continueRequested = false;
            yield return new WaitUntil(() => continueRequested);
            continueRequested = false;
        }

        private void SetState(ExperimentState s)
        {
            state = s;
            Debug.Log($"[{name}] État : {s} | {participantId} | bloc {block} | technique {technique} | ordre {order}", this);
            StateChanged?.Invoke(s);
        }

        /// <summary>Active les grabbers de la technique indiquée, désactive tous les autres (null = aucun).</summary>
        private void EnableGrabbers(Technique? active)
        {
            foreach (var g in grabbersMM) g.enabled = active == Technique.MM;
            foreach (var g in grabbersMH) g.enabled = active == Technique.MH;
        }
    }
}
