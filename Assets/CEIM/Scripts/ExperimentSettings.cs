using UnityEngine;

namespace CEIM
{
    public enum Technique { MM, MH }

    public enum TechniqueOrder { MM_puis_MH, MH_puis_MM }

    public enum TrialSeries { Entrainement, Enregistre }

    /// <summary>
    /// Tous les réglages de l'expérience, regroupés sur l'objet 'Experience'.
    /// Les listes d'angles sont écrites dans l'ordre de présentation : aucun mélange caché.
    /// L'axe de chaque essai est tiré à partir de la graine (voir OrientationSeries).
    /// </summary>
    public class ExperimentSettings : MonoBehaviour
    {
        [Header("Valeurs par défaut de l'écran de préparation (modifiables dans le casque)")]
        [Tooltip("P impair → MM puis MH, P pair → MH puis MM. Décoché : 'Default Order' pour tous les participants.")]
        [SerializeField] private bool orderByParity = true;
        [Tooltip("Ordre proposé à tous les participants si 'Order By Parity' est décoché.")]
        [SerializeField] private TechniqueOrder defaultOrder = TechniqueOrder.MM_puis_MH;
        [SerializeField, Range(1, 99)] private int defaultParticipant = 1;

        [Header("Nombre d'essais par technique")]
        [SerializeField, Min(0)] private int trainingTrials = 2;
        [SerializeField, Min(1)] private int recordedTrials = 5;

        [Header("Écarts angulaires de départ (degrés), dans l'ordre de présentation")]
        [Tooltip("Entraînement : du plus facile au plus difficile.")]
        [SerializeField] private float[] trainingAngles = { 45f, 90f, 135f };

        [Tooltip("Essais enregistrés : ordre mélangé mais fixe. Mêmes angles pour MM et MH (axes différents). Éviter 180.")]
        [SerializeField] private float[] recordedAngles = { 90f, 30f, 160f, 60f, 120f };

        [Header("Axes de rotation")]
        [Tooltip("Graine fixe, indépendante du participant. La changer change tous les axes.")]
        [SerializeField] private int seed = 2026;

        [Header("Fantôme")]
        [Tooltip("Coché : au 1er essai de chaque série, le fantôme a l'orientation réglée sur Station > Fantome ; " +
                 "à l'essai suivant, il prend l'orientation de départ de la pièce de l'essai précédent. " +
                 "Décoché : le fantôme garde toujours l'orientation réglée.")]
        [SerializeField] private bool chainGhost = true;

        [Header("Temps limité (compté depuis la 1re saisie)")]
        [SerializeField] private bool useTimeLimit = false;
        [Tooltip("Durée (s) de chaque essai d'entraînement.")]
        [SerializeField, Min(1f)] private float trainingTimeLimit = 15f;
        [Tooltip("Durée (s) de chaque essai enregistré.")]
        [SerializeField, Min(1f)] private float recordedTimeLimit = 25f;
        [Tooltip("Afficher le temps restant au participant (utilisé par l'interface, étape 2d).")]
        [SerializeField] private bool showRemainingTime = true;

        public int DefaultParticipant => defaultParticipant;
        public bool OrderByParity => orderByParity;

        /// <summary>Ordre proposé pour ce numéro de participant : selon la parité, ou 'Default Order'.</summary>
        public TechniqueOrder DefaultOrderFor(int participant)
        {
            if (!orderByParity) return defaultOrder;
            return participant % 2 == 1 ? TechniqueOrder.MM_puis_MH : TechniqueOrder.MH_puis_MM;
        }
        public bool UseTimeLimit => useTimeLimit;

        /// <summary>Durée limite (s) d'un essai de la série indiquée.</summary>
        public float TimeLimit(TrialSeries series) =>
            series == TrialSeries.Entrainement ? trainingTimeLimit : recordedTimeLimit;
        public bool ShowRemainingTime => showRemainingTime;
        public int Seed => seed;

        public bool ChainGhost => chainGhost;

        public int TrialCount(TrialSeries series) =>
            series == TrialSeries.Entrainement ? trainingTrials : recordedTrials;

        /// <summary>Angle de départ de l'essai 'index' (0 = premier essai).</summary>
        public float Angle(TrialSeries series, int index) =>
            (series == TrialSeries.Entrainement ? trainingAngles : recordedAngles)[index];

        private void Awake()
        {
            Check(TrialSeries.Entrainement, trainingAngles);
            Check(TrialSeries.Enregistre, recordedAngles);
        }

        private void Check(TrialSeries series, float[] angles)
        {
            int n = TrialCount(series);
            if (angles == null || angles.Length < n)
            {
                Debug.LogError($"[{name}] ExperimentSettings : la liste d'angles '{series}' contient " +
                               $"{(angles == null ? 0 : angles.Length)} valeur(s) pour {n} essai(s).", this);
                enabled = false;
                return;
            }
            foreach (float a in angles)
                if (a <= 0f || a >= 180f)
                    Debug.LogWarning($"[{name}] ExperimentSettings : angle {a}° dans '{series}' " +
                                     "(attendu strictement entre 0 et 180).", this);
        }
    }
}
