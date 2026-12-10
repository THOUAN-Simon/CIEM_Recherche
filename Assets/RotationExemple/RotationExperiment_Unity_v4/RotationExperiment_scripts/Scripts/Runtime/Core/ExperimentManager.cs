// =====================================================================================
//  ExperimentManager — chef d'orchestre du protocole (machine à états).
//
//  Déroulé (cf. protocole) :
//    Setup ──Advance──► Bloc 1 : Entraînement (non enregistré) ──Advance──► 5 essais enregistrés
//          ──► BlockFinished (retrait casque, questionnaire 2) ──Advance──►
//          Bloc 2 : Entraînement ──Advance──► 5 essais ──► Finished (questionnaire 3, débriefing)
//
//  Un essai : la pièce manipulable ET le fantôme prennent chacun une nouvelle orientation
//  (aléatoire par défaut). Le chrono démarre à la PREMIÈRE saisie et s'arrête à la validation ;
//  l'essai suivant démarre aussitôt (après une courte pause) avec de nouvelles orientations.
//
//  Variables objectives enregistrées : temps d'exécution, précision (%), nombre de reprises.
//
//  "Advance" = une seule action pour avancer : touche Entrée (ExperimenterControls),
//  PokeButton (action Advance), bouton UI, ou bouton de l'inspecteur.
// =====================================================================================
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Events;

namespace RotationExperiment
{
    [DefaultExecutionOrder(-50)]
    public class ExperimentManager : MonoBehaviour
    {
        public const string NextParticipantPrefKey = "RotationExperiment.NextParticipant";

        [Header("Références (obligatoires)")]
        public ExperimentConfig config;
        public ManipulatedPiece piece;
        public GhostTarget ghost;

        [Header("Références (optionnelles — trouvées automatiquement si vides)")]
        public DataLogger dataLogger;
        public TechniqueSwitcher techniqueSwitcher;
        public ExperimentUIBridge ui;
        public StationPlacer stationPlacer;

        [Tooltip("Tête du participant pour la cinématique. Vide = Camera.main.")]
        public Transform head;

        [Header("Participant")]
        [Tooltip("Numéro du participant (1 => P01).")]
        [Min(0)] public int participantNumber = 1;

        [Tooltip("Au lancement, reprendre le numéro suivant mémorisé sur l'appareil (auto-incrément).")]
        public bool loadParticipantNumberFromDevice = true;

        [Header("Options")]
        [Tooltip("Lancer la session dès le démarrage (sinon attendre 'Advance').")]
        public bool startSessionAutomatically = false;

        [Tooltip("Placer la station devant la tête au démarrage de chaque bloc (nécessite un StationPlacer).")]
        public bool placeStationAtBlockStart = false;

        [Tooltip("Sur casque : si l'application passe en pause (casque retiré, menu système) pendant un essai, " +
                 "l'essai est annulé et recommencé à la reprise (le temps serait faussé sinon).")]
        public bool restartTrialAfterAppPause = true;

        [Header("Événements")]
        public UnityEvent<ExperimentPhase> onPhaseChanged;
        public UnityEvent<Technique> onTechniqueChanged;
        public UnityEvent onTrialStarted;
        public UnityEvent<TrialResult> onTrialRecorded;
        public UnityEvent onSessionStarted;
        public UnityEvent onSessionFinished;

        // ------------------------------------------------------------------ état public (lecture)
        public ExperimentPhase Phase { get; private set; } = ExperimentPhase.Setup;
        public PassageOrder Order { get; private set; }
        public int BlockIndex { get; private set; } = -1;
        public Technique CurrentTechnique { get; private set; }
        public bool HasTechnique => BlockIndex >= 0;
        /// <summary>Numéro de l'essai enregistré en cours (1..N), ou de l'essai d'entraînement.</summary>
        public int TrialNumber { get; private set; }
        public int TrialsInBlock => _blockSpecs.Count;
        public bool IsTrialActive => _trialActive;
        public bool IsTrainingTrial => _isTraining;
        public bool TimerStarted => _firstGrabTime >= 0;
        /// <summary>Précision actuelle (%) : 100 = parfaitement aligné avec le fantôme.</summary>
        public float CurrentPrecision => Precision.FromAngle(_currentAngle);
        public float CurrentTrialTime => TimerStarted ? (float)(Now - _firstGrabTime) : 0f;
        public string ParticipantId => config != null ? config.FormatParticipantId(participantNumber) : "P??";
        public bool SessionRunning => Phase != ExperimentPhase.Setup && Phase != ExperimentPhase.Finished;
        public IReadOnlyList<TrialResult> BlockResults => _blockResults;
        public string LastWarning { get; private set; } = "";

        public bool CanAdvance =>
            Phase == ExperimentPhase.Setup || Phase == ExperimentPhase.Training ||
            Phase == ExperimentPhase.BlockFinished || Phase == ExperimentPhase.Finished;

        // ------------------------------------------------------------------ état interne
        private static double Now => Time.realtimeSinceStartupAsDouble;

        private Quaternion _fixedInitialLocal;
        private List<Quaternion> _symmetries = new List<Quaternion>();
        private readonly List<TrialSpec> _blockSpecs = new List<TrialSpec>();
        private readonly List<TrialResult> _blockResults = new List<TrialResult>();
        private int _seed;
        private double _sessionStart;
        private System.Random _trainingRng;

        private bool _trialActive;
        private bool _isTraining;
        private TrialSpec _spec;
        private Quaternion _target;
        private float _currentAngle;
        private double _trialShownTime;
        private double _firstGrabTime = -1;
        private double _lastReleaseTime = -1;
        private float _dwell;
        private float _kinAccumulator;
        private float _statusTimer;
        private int _trainingCount;
        private int _trainingCompleted;
        private Coroutine _pending;
        private bool _restartOnResume;

        // ================================================================== cycle de vie
        private void Awake()
        {
            if (config == null)
            {
                Debug.LogError("[RotationExperiment] ExperimentManager : aucune ExperimentConfig assignée.", this);
                enabled = false;
                return;
            }
            if (piece == null) piece = SceneQuery.FindAny<ManipulatedPiece>();
            if (ghost == null) ghost = SceneQuery.FindAny<GhostTarget>();
            if (dataLogger == null) dataLogger = SceneQuery.FindAny<DataLogger>();
            if (dataLogger == null) dataLogger = gameObject.AddComponent<DataLogger>();
            if (techniqueSwitcher == null) techniqueSwitcher = SceneQuery.FindAny<TechniqueSwitcher>();
            if (ui == null) ui = SceneQuery.FindAny<ExperimentUIBridge>();
            if (stationPlacer == null) stationPlacer = SceneQuery.FindAny<StationPlacer>();

            if (piece == null) { Debug.LogError("[RotationExperiment] Aucune ManipulatedPiece dans la scène.", this); enabled = false; return; }
            if (ghost == null) Debug.LogWarning("[RotationExperiment] Aucun GhostTarget : la cible ne sera pas affichée.", this);

            if (loadParticipantNumberFromDevice && PlayerPrefs.HasKey(NextParticipantPrefKey))
                participantNumber = Mathf.Max(1, PlayerPrefs.GetInt(NextParticipantPrefKey));
        }

        private void OnEnable()
        {
            if (piece == null) return;
            piece.Grabbed += OnPieceGrabbed;
            piece.Released += OnPieceReleased;
            piece.TrackingLost += OnPieceTrackingLost;
        }

        private void OnDisable()
        {
            if (piece == null) return;
            piece.Grabbed -= OnPieceGrabbed;
            piece.Released -= OnPieceReleased;
            piece.TrackingLost -= OnPieceTrackingLost;
        }

        private void Start()
        {
            if (head == null && Camera.main != null) head = Camera.main.transform;
            _fixedInitialLocal = config.useSceneRotationAsInitial ? piece.Root.localRotation : Quaternion.Euler(config.initialEulerAngles);
            _symmetries = config.GetSymmetryRotations();
            piece.regrabMergeWindow = config.regrabMergeWindowSec;
            EnterSetup();
            if (startSessionAutomatically) StartSession();
        }

        // ================================================================== API publique (expérimentateur / UI)
        /// <summary>Action unique "suivant" : démarrer / terminer l'entraînement / bloc suivant / participant suivant.</summary>
        public void Advance()
        {
            switch (Phase)
            {
                case ExperimentPhase.Setup: StartSession(); break;
                case ExperimentPhase.Training: EndTrainingAndStartRecording(); break;
                case ExperimentPhase.BlockFinished: ContinueToNextBlock(); break;
                case ExperimentPhase.Finished: PrepareNextParticipant(); break;
                default: Debug.Log($"[RotationExperiment] Advance ignoré en phase {Phase}."); break;
            }
        }

        public void SetParticipantNumber(int number)
        {
            if (Phase != ExperimentPhase.Setup && Phase != ExperimentPhase.Finished) { Debug.LogWarning("[RotationExperiment] Numéro modifiable seulement avant/après une session."); return; }
            participantNumber = Mathf.Max(1, number);
            if (Phase == ExperimentPhase.Finished) EnterSetup();
            RefreshSetupStatus();
        }

        /// <summary>Après 'Finished' : revient au Setup avec le participant suivant.</summary>
        public void PrepareNextParticipant()
        {
            if (Phase != ExperimentPhase.Finished) return;
            if (config.autoIncrementParticipant) participantNumber++;
            EnterSetup();
        }

        public void IncrementParticipant() => SetParticipantNumber(participantNumber + 1);
        public void DecrementParticipant() => SetParticipantNumber(participantNumber - 1);

        public void StartSession()
        {
            if (Phase != ExperimentPhase.Setup) { Debug.LogWarning("[RotationExperiment] StartSession : la session est déjà lancée."); return; }

            Order = ResolveOrder(out string orderNote);
            _seed = config.reproducibleRandom ? participantNumber * 7919 + 17 : System.Environment.TickCount;
            _sessionStart = Now;
            dataLogger.BeginSession(config, ParticipantId, Order, _seed);
            Log(-1, "DebutSession", $"ordre={TechniqueLabels.Csv(Order)} {orderNote} graine={_seed} orientations={config.orientationMode}");
            onSessionStarted?.Invoke();
            StartBlock(0);
        }

        public void EndTrainingAndStartRecording()
        {
            if (Phase != ExperimentPhase.Training) { Debug.LogWarning("[RotationExperiment] Pas en phase d'entraînement."); return; }
            StopPending();
            if (_trialActive) CancelTrial("fin d'entraînement", restart: false);
            Log(-1, "FinEntrainement", $"essais={_trainingCount} valides={_trainingCompleted}");
            TrialNumber = 0;
            SetPhase(ExperimentPhase.Recording);
            SetInstruction(config.msgRecordingStart);
            StartNextRecordedTrial();
        }

        public void ContinueToNextBlock()
        {
            if (Phase != ExperimentPhase.BlockFinished) { Debug.LogWarning("[RotationExperiment] Le bloc n'est pas terminé."); return; }
            StartBlock(BlockIndex + 1);
        }

        /// <summary>Demande de validation (bouton manette, zone, clavier…).</summary>
        public void RequestValidation(ValidationSource source)
        {
            if (!_trialActive) return;

            bool experimenterOverride = source == ValidationSource.Keyboard || source == ValidationSource.Script;
            if (config.validationMode == ValidationMode.ReleaseInTolerance && !experimenterOverride)
            {
                Log(TrialNumber, "ValidationIgnoree", $"source={source} (mode relâchement uniquement)");
                return;
            }
            if (config.requireGrabBeforeValidation && !TimerStarted && !experimenterOverride)
            {
                Log(TrialNumber, "ValidationIgnoree", $"source={source} (pièce jamais saisie)");
                return;
            }
            EndTrial(TrialEndReason.Validation, source, Now);
        }

        /// <summary>Raccourci pour un bouton UI (Validate sans paramètre).</summary>
        public void ValidateFromUI() => RequestValidation(ValidationSource.Script);

        /// <summary>Annule l'essai en cours (non enregistré) et le recommence avec les mêmes orientations (ex : bug de tracking).</summary>
        public void RestartCurrentTrial()
        {
            if (!_trialActive) { Debug.LogWarning("[RotationExperiment] Aucun essai en cours à recommencer."); return; }
            CancelTrial("annulé par l'expérimentateur", restart: true);
        }

        /// <summary>Interrompt la session (les données déjà écrites sont conservées).</summary>
        public void AbortSession()
        {
            if (!SessionRunning) return;
            StopPending();
            if (_trialActive) CancelTrial("session interrompue", restart: false);
            Log(-1, "SessionInterrompue", "");
            dataLogger.EndSession("interrompue");
            EnterSetup();
        }

        public void PlaceStationNow()
        {
            if (stationPlacer == null) return;
            stationPlacer.Place();
            piece.RefreshLockedPosition();
        }

        // ================================================================== blocs
        private void StartBlock(int blockIndex)
        {
            BlockIndex = blockIndex;
            CurrentTechnique = TechniqueLabels.TechniqueForBlock(Order, blockIndex);
            if (techniqueSwitcher != null) techniqueSwitcher.Apply(CurrentTechnique);
            onTechniqueChanged?.Invoke(CurrentTechnique);
            if (ui != null) ui.SetTechnique(TechniqueLabels.Display(CurrentTechnique));
            if (placeStationAtBlockStart) PlaceStationNow();

            BuildBlockSpecs(blockIndex);
            dataLogger.SetBlockInfo(blockIndex, CurrentTechnique, _blockSpecs);
            _blockResults.Clear();
            _trainingRng = new System.Random(_seed + 7 + 131 * blockIndex);

            Log(-1, "DebutBloc", $"technique={TechniqueLabels.Csv(CurrentTechnique)}");
            EnterTraining();
        }

        /// <summary>Prépare les N essais du bloc (orientations de la pièce et du fantôme).</summary>
        private void BuildBlockSpecs(int blockIndex)
        {
            var baseSpecs = new List<TrialSpec>();
            if (config.orientationMode == OrientationMode.Random)
            {
                int genSeed = config.sameOrientationsForBothTechniques ? _seed : _seed + 1000 * (blockIndex + 1);
                var rng = new System.Random(genSeed);
                for (int i = 0; i < config.trialsPerBlock; i++) baseSpecs.Add(RandomSpec(rng, i));
            }
            else
            {
                for (int i = 0; i < config.recordedTrials.Count; i++) baseSpecs.Add(FixedSpec(config.recordedTrials[i], i));
            }

            var order = new List<int>();
            for (int i = 0; i < baseSpecs.Count; i++) order.Add(i);
            switch (config.trialOrder)
            {
                case TrialOrderMode.ShufflePerBlock: Shuffle(order, new System.Random(_seed + 1000 * (blockIndex + 1) + 1)); break;
                case TrialOrderMode.SameShuffleBothBlocks: Shuffle(order, new System.Random(_seed + 1)); break;
            }

            _blockSpecs.Clear();
            foreach (int i in order) _blockSpecs.Add(baseSpecs[i]);
        }

        private void EnterTraining()
        {
            SetPhase(ExperimentPhase.Training);
            _trainingCount = 0;
            _trainingCompleted = 0;
            SetInstruction(CurrentTechnique == Technique.Controller ? config.msgTrainingController : config.msgTrainingHand);
            Log(-1, "DebutEntrainement", "");
            bool noTraining = config.orientationMode == OrientationMode.FixedList &&
                              (config.trainingTrials == null || config.trainingTrials.Count == 0);
            if (noTraining)
            {
                EndTrainingAndStartRecording();
                return;
            }
            StartNextTrainingTrial();
        }

        private void StartNextTrainingTrial()
        {
            TrialSpec spec;
            if (config.orientationMode == OrientationMode.Random) spec = RandomSpec(_trainingRng, _trainingCount);
            else
            {
                int i = _trainingCount % config.trainingTrials.Count;
                spec = FixedSpec(config.trainingTrials[i], i);
            }
            _trainingCount++;
            TrialNumber = _trainingCount;
            StartTrial(spec, training: true);
        }

        private void StartNextRecordedTrial()
        {
            TrialNumber++;
            if (TrialNumber > _blockSpecs.Count) { FinishBlock(); return; }
            StartTrial(_blockSpecs[TrialNumber - 1], training: false);
        }

        private void FinishBlock()
        {
            _trialActive = false;
            piece.SetInteractionEnabled(false);
            if (ghost != null) ghost.Hide();
            dataLogger.WriteBlockSummary(ParticipantId, Order, CurrentTechnique, BlockIndex, _blockResults);
            Log(-1, "FinBloc", $"technique={TechniqueLabels.Csv(CurrentTechnique)} essais={_blockResults.Count}");

            if (BlockIndex == 0)
            {
                SetPhase(ExperimentPhase.BlockFinished);
                SetInstruction(config.msgBlock1Finished);
            }
            else FinishSession();
        }

        private void FinishSession()
        {
            SetPhase(ExperimentPhase.Finished);
            SetInstruction(config.msgFinished);
            Log(-1, "FinSession", "");
            dataLogger.EndSession("terminée");
            if (config.autoIncrementParticipant)
            {
                PlayerPrefs.SetInt(NextParticipantPrefKey, participantNumber + 1);
                PlayerPrefs.Save();
            }
            onSessionFinished?.Invoke();
        }

        private void EnterSetup()
        {
            StopPending();
            _trialActive = false;
            BlockIndex = -1;
            TrialNumber = 0;
            piece.SetInteractionEnabled(false);
            piece.SetRotation(ParentRotation * _fixedInitialLocal);
            if (ghost != null) ghost.Hide();
            if (techniqueSwitcher != null && techniqueSwitcher.bothActiveDuringSetup) techniqueSwitcher.ApplyBoth();
            SetPhase(ExperimentPhase.Setup);
            SetInstruction(config.msgSetup);
            if (ui != null) { ui.SetTrialCounter(""); ui.SetTechnique(""); }
            RefreshSetupStatus();
        }

        // ================================================================== génération des orientations
        private TrialSpec RandomSpec(System.Random rng, int index)
        {
            Quaternion init = RandomRotation(rng);
            float min = Mathf.Clamp(config.minStartOffsetDeg, 0f, 180f);
            float max = Mathf.Clamp(Mathf.Max(config.maxStartOffsetDeg, min), 0f, 180f);
            float angle = Mathf.Lerp(min, max, (float)rng.NextDouble());
            Vector3 axis = RandomUnitVector(rng);
            Quaternion target = Quaternion.AngleAxis(angle, axis) * init;
            return new TrialSpec
            {
                initialLocal = init,
                targetLocal = target,
                offsetDeg = EffectiveAngle(init, target),
                axis = axis,
                sourceIndex = index,
            };
        }

        private TrialSpec FixedSpec(TrialDefinition def, int index)
        {
            Quaternion init = _fixedInitialLocal;
            Quaternion target = def.ToRotation() * init;
            return new TrialSpec
            {
                initialLocal = init,
                targetLocal = target,
                offsetDeg = EffectiveAngle(init, target),
                axis = def.axis.sqrMagnitude < 1e-8f ? Vector3.up : def.axis.normalized,
                sourceIndex = index,
            };
        }

        /// <summary>Orientation 3D uniformément aléatoire (méthode de Shoemake), reproductible via la graine.</summary>
        private static Quaternion RandomRotation(System.Random rng)
        {
            double u1 = rng.NextDouble(), u2 = rng.NextDouble(), u3 = rng.NextDouble();
            double a = System.Math.Sqrt(1 - u1), b = System.Math.Sqrt(u1);
            double t2 = 2 * System.Math.PI * u2, t3 = 2 * System.Math.PI * u3;
            return new Quaternion((float)(a * System.Math.Sin(t2)), (float)(a * System.Math.Cos(t2)),
                                  (float)(b * System.Math.Sin(t3)), (float)(b * System.Math.Cos(t3)));
        }

        private static Vector3 RandomUnitVector(System.Random rng)
        {
            float z = (float)(rng.NextDouble() * 2 - 1);
            float phi = (float)(rng.NextDouble() * 2 * System.Math.PI);
            float r = Mathf.Sqrt(1 - z * z);
            return new Vector3(r * Mathf.Cos(phi), r * Mathf.Sin(phi), z);
        }

        /// <summary>Écart angulaire entre deux orientations, minimal sur les symétries de la pièce.</summary>
        private float EffectiveAngle(Quaternion pieceRot, Quaternion targetRot)
        {
            float best = Quaternion.Angle(pieceRot, targetRot);
            foreach (var s in _symmetries)
            {
                float e = Quaternion.Angle(pieceRot * s, targetRot);
                if (e < best) best = e;
            }
            return best;
        }

        // ================================================================== essais
        private void StartTrial(TrialSpec spec, bool training)
        {
            StopPending();
            _spec = spec;
            _isTraining = training;

            piece.SetInteractionEnabled(false);              // force le relâchement
            piece.SetRotation(ParentRotation * spec.initialLocal);
            piece.ResetCounters();
            piece.regrabMergeWindow = config.regrabMergeWindowSec;

            _target = ParentRotation * spec.targetLocal;
            if (ghost != null) ghost.Show(_target);

            _trialShownTime = Now;
            _firstGrabTime = -1;
            _lastReleaseTime = -1;
            _dwell = 0f;
            _kinAccumulator = 0f;
            _currentAngle = piece.AngularErrorTo(_target, _symmetries);
            _trialActive = true;
            piece.SetInteractionEnabled(true);

            if (!training) SetPhase(ExperimentPhase.Recording);
            if (ui != null)
                ui.SetTrialCounter(training ? $"Entraînement — essai {TrialNumber}" : $"Essai {TrialNumber} / {_blockSpecs.Count}");
            if (!training && TrialNumber > 1) SetInstruction(config.msgTrialInstruction);

            Log(TrialNumber, "DebutEssai", $"{(training ? "entrainement" : "enregistre")} {spec} precisionInitiale={CurrentPrecision:0.0}");
            onTrialStarted?.Invoke();
        }

        private void Update()
        {
            if (_trialActive) TickTrial();

            _statusTimer -= Time.unscaledDeltaTime;
            if (_statusTimer <= 0f)
            {
                _statusTimer = 0.1f;
                if (ui != null) ui.SetExperimenterStatus(BuildStatus());
            }
        }

        private void TickTrial()
        {
            _currentAngle = piece.AngularErrorTo(_target, _symmetries);
            float tol = config.alignmentToleranceDeg;

            if (ghost != null)
                ghost.SetAlignmentFeedback(_isTraining ? config.alignmentFeedbackInTraining : config.alignmentFeedbackInRecording, _currentAngle, tol);

            // Validation automatique (si activée) : relâchée + alignée pendant 'autoValidateDwellSec'.
            if (TimerStarted && config.validationMode != ValidationMode.ButtonOnly && !piece.IsGrabbed && _currentAngle <= tol)
            {
                _dwell += Time.unscaledDeltaTime;
                if (_dwell >= config.autoValidateDwellSec)
                {
                    double end = _lastReleaseTime >= 0 ? _lastReleaseTime : Now;
                    EndTrial(TrialEndReason.AutoRelease, ValidationSource.Script, end);
                    return;
                }
            }
            else _dwell = 0f;

            // Durée max.
            if (TimerStarted && config.maxTrialDurationSec > 0f && Now - _firstGrabTime >= config.maxTrialDurationSec)
            {
                EndTrial(TrialEndReason.Timeout, ValidationSource.Script, _firstGrabTime + config.maxTrialDurationSec);
                return;
            }

            // Cinématique (essais enregistrés uniquement).
            if (!_isTraining && config.logKinematics)
            {
                _kinAccumulator += Time.unscaledDeltaTime;
                float period = 1f / Mathf.Max(1f, config.kinematicsSampleRateHz);
                if (_kinAccumulator >= period)
                {
                    _kinAccumulator %= period;
                    var profile = techniqueSwitcher != null ? techniqueSwitcher.Profile(CurrentTechnique) : null;
                    dataLogger.AddKinematicSample(ParticipantId, CurrentTechnique, BlockIndex, TrialNumber,
                        (float)(Now - _trialShownTime), piece.IsGrabbed, CurrentPrecision, piece.Rotation,
                        head, profile?.leftAnchor, profile?.rightAnchor);
                }
            }
        }

        private void EndTrial(TrialEndReason reason, ValidationSource source, double endTime)
        {
            if (!_trialActive) return;
            _trialActive = false;

            float precision = Precision.FromAngle(piece.AngularErrorTo(_target, _symmetries));   // avant le relâchement forcé
            piece.SetInteractionEnabled(false);
            if (ghost != null) ghost.SetAlignmentFeedback(false, 0, 0);

            float time = TimerStarted ? (float)System.Math.Max(0.0, endTime - _firstGrabTime) : 0f;
            int clutch = config.clutchCountIncludesFirstGrab ? piece.GrabCount : Mathf.Max(0, piece.GrabCount - 1);

            Log(TrialNumber, "FinEssai", $"cause={reason} source={source} temps={time:0.000} precision={precision:0.00} reprises={clutch}");
            if (ui != null) ui.NotifyTrialEnded(precision);

            if (_isTraining)
            {
                _trainingCompleted++;
                if (config.trainingAutoEndAfterTrials > 0 && _trainingCompleted >= config.trainingAutoEndAfterTrials)
                {
                    _pending = StartCoroutine(AfterDelay(config.interTrialDelaySec, EndTrainingAndStartRecording));
                    return;
                }
                SetInstruction(config.msgInterTrial);
                _pending = StartCoroutine(AfterDelay(config.interTrialDelaySec, () =>
                {
                    SetInstruction(CurrentTechnique == Technique.Controller ? config.msgTrainingController : config.msgTrainingHand);
                    StartNextTrainingTrial();
                }));
                return;
            }

            var result = new TrialResult
            {
                participantId = ParticipantId,
                order = Order,
                technique = CurrentTechnique,
                blockIndex = BlockIndex,
                trialNumber = TrialNumber,
                spec = _spec,
                executionTimeSec = time,
                precisionPct = precision,
                clutchCount = clutch,
                grabCount = piece.GrabCount,
                rawGrabCount = piece.RawGrabCount,
                trackingLossCount = piece.TrackingLossCount,
                totalGrabbedTimeSec = piece.TotalGrabbedTime,
                endReason = reason,
                validationSource = source,
                timestampIso = System.DateTime.Now.ToString("o", System.Globalization.CultureInfo.InvariantCulture),
            };
            dataLogger.FlushKinematics();
            dataLogger.WriteTrial(result);
            _blockResults.Add(result);
            onTrialRecorded?.Invoke(result);

            SetPhase(ExperimentPhase.InterTrial);
            if (TrialNumber < _blockSpecs.Count) SetInstruction(config.msgInterTrial);
            _pending = StartCoroutine(AfterDelay(config.interTrialDelaySec, StartNextRecordedTrial));
        }

        private void CancelTrial(string why, bool restart)
        {
            if (!_trialActive) return;
            _trialActive = false;
            piece.SetInteractionEnabled(false);
            if (ghost != null) ghost.SetAlignmentFeedback(false, 0, 0);
            dataLogger.FlushKinematics();
            Log(TrialNumber, "EssaiAnnule", why);
            if (restart) StartTrial(_spec, _isTraining);
        }

        // ================================================================== événements de la pièce
        private void OnPieceGrabbed(bool merged)
        {
            if (!_trialActive) return;
            if (_firstGrabTime < 0) _firstGrabTime = Now;
            _dwell = 0f;
            Log(TrialNumber, merged ? "SaisieFusionnee" : "Saisie",
                $"n={piece.GrabCount} brut={piece.RawGrabCount} grabber={(piece.CurrentGrabber != null ? piece.CurrentGrabber.name : "externe")} precision={CurrentPrecision:0.0}");
        }

        private void OnPieceReleased()
        {
            if (!_trialActive) return;
            _lastReleaseTime = Now;
            Log(TrialNumber, "Relachement", $"precision={Precision.FromAngle(piece.AngularErrorTo(_target, _symmetries)):0.0}");
        }

        private void OnPieceTrackingLost()
        {
            if (_trialActive) Log(TrialNumber, "PerteTracking", $"total={piece.TrackingLossCount}");
        }

        // ================================================================== pause casque
        private void OnApplicationPause(bool paused) => HandleAppSuspend(paused);

        private void OnApplicationFocus(bool focused) => HandleAppSuspend(!focused);

        private void HandleAppSuspend(bool suspended)
        {
            if (Application.isEditor || !restartTrialAfterAppPause) return;
            if (suspended && _trialActive)
            {
                Log(TrialNumber, "PauseApplication", "essai interrompu");
                CancelTrial("pause de l'application (casque retiré / menu)", restart: false);
                _restartOnResume = true;
            }
            else if (!suspended && _restartOnResume)
            {
                _restartOnResume = false;
                Log(TrialNumber, "RepriseApplication", "essai recommencé (mêmes orientations)");
                StartTrial(_spec, _isTraining);
            }
        }

        // ================================================================== utilitaires
        private Quaternion ParentRotation => piece.Root.parent != null ? piece.Root.parent.rotation : Quaternion.identity;

        private PassageOrder ResolveOrder(out string note)
        {
            switch (config.orderAssignment)
            {
                case OrderAssignment.ForceMM_MH: note = "(forcé)"; return PassageOrder.MM_MH;
                case OrderAssignment.ForceMH_MM: note = "(forcé)"; return PassageOrder.MH_MM;
                case OrderAssignment.Random:
                    note = "(aléatoire)";
                    return new System.Random(System.Environment.TickCount).Next(2) == 0 ? PassageOrder.MM_MH : PassageOrder.MH_MM;
                default:
                    note = "(auto par numéro)";
                    return (participantNumber % 2 == 1) ? PassageOrder.MM_MH : PassageOrder.MH_MM;
            }
        }

        /// <summary>Ordre prévu pour le participant actuel (affichage en Setup).</summary>
        public string PreviewOrder()
        {
            switch (config.orderAssignment)
            {
                case OrderAssignment.ForceMM_MH: return "MM_MH";
                case OrderAssignment.ForceMH_MM: return "MH_MM";
                case OrderAssignment.Random: return "aléatoire";
                default: return participantNumber % 2 == 1 ? "MM_MH" : "MH_MM";
            }
        }

        private void RefreshSetupStatus()
        {
            LastWarning = "";
            try
            {
                string root = Path.Combine(Application.persistentDataPath, config.dataFolderName);
                if (Directory.Exists(root) && Directory.GetDirectories(root, ParticipantId + "_*").Length > 0)
                    LastWarning = $"ATTENTION : des données existent déjà pour {ParticipantId}.";
            }
            catch (System.Exception) { /* pas bloquant */ }
            if (!string.IsNullOrEmpty(LastWarning)) Debug.LogWarning("[RotationExperiment] " + LastWarning);
            if (ui != null) ui.SetExperimenterStatus(BuildStatus());
        }

        private string BuildStatus()
        {
            var sb = new System.Text.StringBuilder(256);
            sb.Append('[').Append(Phase).Append("]  ").Append(ParticipantId);
            if (Phase == ExperimentPhase.Setup)
            {
                sb.Append("  ordre prévu : ").Append(PreviewOrder()).Append("   (Entrée = démarrer)");
                if (!string.IsNullOrEmpty(LastWarning)) sb.Append('\n').Append(LastWarning);
                return sb.ToString();
            }
            sb.Append("  ordre ").Append(TechniqueLabels.Csv(Order));
            if (BlockIndex >= 0) sb.Append("  | bloc ").Append(BlockIndex + 1).Append("/2 ").Append(TechniqueLabels.Display(CurrentTechnique));
            if (Phase == ExperimentPhase.Training) sb.Append("  | ENTRAÎNEMENT essai ").Append(TrialNumber).Append("  Entrée = lancer le bloc");
            else if (Phase == ExperimentPhase.Recording || Phase == ExperimentPhase.InterTrial) sb.Append("  | essai ").Append(TrialNumber).Append('/').Append(_blockSpecs.Count);
            else if (Phase == ExperimentPhase.BlockFinished) sb.Append("  | questionnaire 2 — Entrée = bloc suivant");
            else if (Phase == ExperimentPhase.Finished) sb.Append("  | TERMINÉ — Entrée = participant suivant");
            if (_trialActive)
            {
                sb.Append("\nprécision ").Append(CurrentPrecision.ToString("0.0")).Append(" %  temps ").Append(CurrentTrialTime.ToString("0.00"))
                  .Append("s  saisies ").Append(piece.GrabCount).Append(piece.IsGrabbed ? "  [TENUE]" : "");
            }
            return sb.ToString();
        }

        private void SetPhase(ExperimentPhase p)
        {
            if (Phase == p) return;
            Phase = p;
            if (ui != null) ui.SetPhase(p);
            onPhaseChanged?.Invoke(p);
        }

        private void SetInstruction(string msg)
        {
            if (ui != null) ui.SetInstruction(msg);
        }

        private void Log(int trialNumber, string evt, string detail)
        {
            if (dataLogger == null || !dataLogger.SessionOpen) return;
            double trialTime = trialNumber > 0 ? Now - _trialShownTime : -1;
            dataLogger.LogEvent(ParticipantId, Order, HasTechnique ? CurrentTechnique : (Technique?)null, Phase, BlockIndex,
                trialNumber, Now - _sessionStart, trialTime, evt, detail);
        }

        private void StopPending()
        {
            if (_pending != null) { StopCoroutine(_pending); _pending = null; }
        }

        private IEnumerator AfterDelay(float seconds, System.Action action)
        {
            if (seconds > 0f) yield return new WaitForSecondsRealtime(seconds);
            _pending = null;
            action();
        }

        private static void Shuffle(List<int> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
