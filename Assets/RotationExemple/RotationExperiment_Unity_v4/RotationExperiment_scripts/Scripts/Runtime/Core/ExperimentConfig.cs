// =====================================================================================
//  ExperimentConfig — TOUS les paramètres du protocole dans un seul asset.
//  Créer : clic droit dans Project > Create > Rotation Experiment > Experiment Config
//  (ou menu Tools > Rotation Experiment > Créer le rig d'expérience).
// =====================================================================================
using System.Collections.Generic;
using UnityEngine;

namespace RotationExperiment
{
    [CreateAssetMenu(menuName = "Rotation Experiment/Experiment Config", fileName = "ExperimentConfig")]
    public class ExperimentConfig : ScriptableObject
    {
        // ---------------------------------------------------------------- Participant
        [Header("Participant & contrebalancement")]
        [Tooltip("Préfixe de l'identifiant anonyme (P01, P02…).")]
        public string participantPrefix = "P";

        [Tooltip("Nombre de chiffres de l'identifiant (2 => P01).")]
        [Range(1, 4)] public int participantIdDigits = 2;

        [Tooltip("Attribution de l'ordre de passage. 'Auto' garantit exactement 50 % MM_MH / 50 % MH_MM.")]
        public OrderAssignment orderAssignment = OrderAssignment.AutoByParticipantNumber;

        [Tooltip("Incrémente automatiquement le numéro de participant à la fin d'une session (mémorisé sur l'appareil).")]
        public bool autoIncrementParticipant = true;

        // ---------------------------------------------------------------- Essais
        [Header("Essais")]
        [Tooltip("Aléatoire : à chaque essai, la pièce ET le fantôme prennent une nouvelle orientation aléatoire.")]
        public OrientationMode orientationMode = OrientationMode.Random;

        [Tooltip("Nombre d'essais enregistrés par technique (protocole : 5).")]
        [Range(1, 30)] public int trialsPerBlock = 5;

        [Header("Mode aléatoire")]
        [Tooltip("Écart angulaire MIN entre la pièce et le fantôme au début d'un essai (évite les essais trop faciles).")]
        [Range(0f, 180f)] public float minStartOffsetDeg = 30f;

        [Tooltip("Écart angulaire MAX entre la pièce et le fantôme au début d'un essai.")]
        [Range(0f, 180f)] public float maxStartOffsetDeg = 180f;

        [Tooltip("Coché (recommandé) : les deux techniques reçoivent le MÊME jeu de 5 orientations aléatoires (dans un ordre mélangé), " +
                 "pour que la difficulté soit identique entre Manette et Main. Décoché : tirages différents par bloc.")]
        public bool sameOrientationsForBothTechniques = true;

        [Tooltip("Graine aléatoire = numéro du participant (reproductible, notée dans session.json). Décoché = graine différente à chaque lancement.")]
        public bool reproducibleRandom = true;

        [Header("Mode liste fixe")]
        [Tooltip("Une entrée = un essai : rotation appliquée à l'orientation initiale fixe pour obtenir le fantôme.")]
        public List<TrialDefinition> recordedTrials = new List<TrialDefinition>
        {
            new TrialDefinition(90f,  new Vector3(0, 1, 0)),
            new TrialDefinition(180f, new Vector3(1, 0, 0)),
            new TrialDefinition(45f,  new Vector3(0, 0, 1)),
            new TrialDefinition(135f, new Vector3(1, 1, 0)),
            new TrialDefinition(180f, new Vector3(0, 1, 1)),
        };

        [Tooltip("Essais d'entraînement en mode liste fixe (en mode aléatoire, l'entraînement est aussi aléatoire).")]
        public List<TrialDefinition> trainingTrials = new List<TrialDefinition>
        {
            new TrialDefinition(60f,  new Vector3(0, 1, 0)),
            new TrialDefinition(120f, new Vector3(1, 0, 0)),
            new TrialDefinition(75f,  new Vector3(0, 0, 1)),
        };

        [Tooltip("Mode liste fixe : orientation de la pièce dans la scène = orientation initiale.")]
        public bool useSceneRotationAsInitial = true;

        [Tooltip("Mode liste fixe : orientation initiale (angles d'Euler, repère du parent) si la case ci-dessus est décochée.")]
        public Vector3 initialEulerAngles = Vector3.zero;

        [Header("Ordre des essais")]
        public TrialOrderMode trialOrder = TrialOrderMode.ShufflePerBlock;

        [Header("Entraînement (essais NON enregistrés)")]
        [Tooltip("0 = l'expérimentateur termine l'entraînement (protocole). >0 = fin auto après N essais validés.")]
        [Min(0)] public int trainingAutoEndAfterTrials = 0;

        // ---------------------------------------------------------------- Symétries
        [Header("Symétries de la pièce")]
        [Tooltip("Rotations LOCALES qui laissent la pièce visuellement identique (symétries). " +
                 "Ex : pièce symétrique à 180° autour de Y => (0,180,0). Laisser vide si la pièce n'a pas de symétrie.")]
        public List<Vector3> symmetryEulerAngles = new List<Vector3>();

        // ---------------------------------------------------------------- Validation
        [Header("Fin d'essai / validation")]
        [Tooltip("Bouton uniquement (défaut) : l'essai suivant démarre dès que le participant valide (zone / bouton A-X).")]
        public ValidationMode validationMode = ValidationMode.ButtonOnly;

        [Tooltip("Sert UNIQUEMENT au mode 'relâcher' et à la couleur d'aide du fantôme en entraînement. N'apparaît pas dans les données.")]
        [Range(0.5f, 45f)] public float alignmentToleranceDeg = 10f;

        [Tooltip("Mode 'relâcher' : la pièce doit rester relâchée ET dans la tolérance pendant ce temps (s) pour valider. " +
                 "Le temps d'exécution enregistré s'arrête au moment du relâchement, pas à la fin de cette attente.")]
        [Range(0f, 3f)] public float autoValidateDwellSec = 0.75f;

        [Tooltip("Ignorer la validation tant que la pièce n'a jamais été saisie (le chrono n'a pas démarré).")]
        public bool requireGrabBeforeValidation = true;

        [Tooltip("Durée max d'un essai après la première saisie (s). 0 = illimité. L'essai est alors clos avec la précision atteinte (FinEssai = Timeout).")]
        [Min(0f)] public float maxTrialDurationSec = 60f;

        [Tooltip("Pause entre deux essais (s).")]
        [Range(0f, 5f)] public float interTrialDelaySec = 1.5f;

        // ---------------------------------------------------------------- Clutching
        [Header("Reprises (clutching)")]
        [Tooltip("Décoché (défaut) : reprises = saisies - 1 (la 1re saisie n'est pas une reprise). Coché : reprises = nombre total de saisies.")]
        public bool clutchCountIncludesFirstGrab = false;

        [Tooltip("Un relâchement plus court que cette durée (s) est considéré comme un glitch de tracking et fusionné (pas compté comme reprise). " +
                 "Le nombre brut est quand même enregistré dans le journal étendu.")]
        [Range(0f, 0.5f)] public float regrabMergeWindowSec = 0.12f;

        // ---------------------------------------------------------------- Feedback
        [Header("Feedback visuel d'alignement (couleur du fantôme)")]
        [Tooltip("Aide visuelle pendant l'entraînement.")]
        public bool alignmentFeedbackInTraining = true;

        [Tooltip("Aide visuelle pendant les essais enregistrés. Le protocole dit 'aucune aide' : laisser décoché.")]
        public bool alignmentFeedbackInRecording = false;

        // ---------------------------------------------------------------- Données
        [Header("Enregistrement des données")]
        [Tooltip("Sous-dossier de Application.persistentDataPath.")]
        public string dataFolderName = "ExperimentData";

        [Tooltip("Séparateur de colonnes (le protocole utilise ';').")]
        public string columnSeparator = ";";

        [Tooltip("IMPORTANT pour Excel FR : avec 'Point', Excel en français peut lire 3.45 comme une date. " +
                 "Choisir 'Virgule' si l'analyse se fait dans un Excel configuré en français.")]
        public DecimalSeparator decimalSeparator = DecimalSeparator.Point;

        [Tooltip("Écrit un BOM UTF-8 (Excel ouvre alors correctement les accents).")]
        public bool writeUtf8Bom = true;

        [Tooltip("Ajoute aussi chaque essai dans un fichier global ALL_trials.csv (tous participants).")]
        public bool appendToGlobalFile = true;

        [Tooltip("Enregistre la cinématique (orientation pièce, poses mains/manettes/tête) pendant les essais enregistrés.")]
        public bool logKinematics = true;

        [Range(5f, 120f)] public float kinematicsSampleRateHz = 30f;

        // ---------------------------------------------------------------- Messages
        [Header("Messages affichés au participant (UI)")]
        [TextArea] public string msgSetup = "Bienvenue. L'expérimentateur va lancer l'expérience.";
        [TextArea] public string msgTrainingController = "ENTRAÎNEMENT — Manette\nSaisissez la pièce (gâchette latérale) et alignez-la avec la pièce fantôme.";
        [TextArea] public string msgTrainingHand = "ENTRAÎNEMENT — Main virtuelle\nPincez la pièce (pouce + index) et alignez-la avec la pièce fantôme.";
        [TextArea] public string msgRecordingStart = "C'est parti ! Alignez la pièce avec le fantôme le plus rapidement et précisément possible.";
        [TextArea] public string msgTrialInstruction = "Alignez la pièce avec le fantôme, puis validez.";
        [TextArea] public string msgInterTrial = "Essai suivant…";
        [TextArea] public string msgBlock1Finished = "Bloc terminé.\nVous pouvez retirer le casque pour remplir le questionnaire (SUS + NASA-TLX).";
        [TextArea] public string msgBlock2Finished = "Bloc terminé.\nVous pouvez retirer le casque pour remplir le questionnaire (SUS + NASA-TLX + Incarnation).";
        [TextArea] public string msgFinished = "Expérience terminée. Merci beaucoup !\nQuestionnaire final (préférence) puis débriefing.";

        // ---------------------------------------------------------------- Helpers
        public string FormatParticipantId(int number)
        {
            return participantPrefix + Mathf.Max(0, number).ToString(new string('0', Mathf.Max(1, participantIdDigits)));
        }

        public List<Quaternion> GetSymmetryRotations()
        {
            var list = new List<Quaternion>(symmetryEulerAngles.Count);
            foreach (var e in symmetryEulerAngles) list.Add(Quaternion.Euler(e));
            return list;
        }

        public string DecimalSeparatorChar => decimalSeparator == DecimalSeparator.Comma ? "," : ".";

        private void OnValidate()
        {
            if (string.IsNullOrEmpty(columnSeparator)) columnSeparator = ";";
            if (decimalSeparator == DecimalSeparator.Comma && columnSeparator == ",")
            {
                Debug.LogWarning("[RotationExperiment] Séparateur de colonnes ',' incompatible avec la virgule décimale : remplacé par ';'.", this);
                columnSeparator = ";";
            }
            if (maxStartOffsetDeg < minStartOffsetDeg) maxStartOffsetDeg = minStartOffsetDeg;
            if (orientationMode == OrientationMode.FixedList && (recordedTrials == null || recordedTrials.Count == 0))
                Debug.LogWarning("[RotationExperiment] Mode liste fixe mais aucun essai défini dans la config.", this);
        }
    }
}
