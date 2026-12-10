// =====================================================================================
//  RotationExperiment — Types partagés
//  Protocole : comparaison Manette (MM) vs Main virtuelle (MH) pour la rotation
//  d'une pièce mécanique vers une orientation cible (pièce fantôme).
// =====================================================================================
using System;
using UnityEngine;

namespace RotationExperiment
{
    /// <summary>Variable indépendante VI1 : technique d'interaction.</summary>
    public enum Technique
    {
        [InspectorName("Manette (MM)")] Controller = 0,
        [InspectorName("Main virtuelle (MH)")] Hand = 1,
    }

    /// <summary>Ordre de passage (contrebalancement).</summary>
    public enum PassageOrder
    {
        [InspectorName("MM puis MH")] MM_MH = 0,
        [InspectorName("MH puis MM")] MH_MM = 1,
    }

    /// <summary>Comment l'ordre de passage est attribué au participant.</summary>
    public enum OrderAssignment
    {
        [InspectorName("Auto : impair = MM_MH, pair = MH_MM (50/50 exact)")] AutoByParticipantNumber = 0,
        [InspectorName("Forcer MM puis MH")] ForceMM_MH = 1,
        [InspectorName("Forcer MH puis MM")] ForceMH_MM = 2,
        [InspectorName("Aléatoire (pile ou face)")] Random = 3,
    }

    /// <summary>États de la machine à états de l'expérience.</summary>
    public enum ExperimentPhase
    {
        Setup = 0,          // saisie du participant, en attente du démarrage
        Training = 1,       // essais d'entraînement NON enregistrés
        Recording = 2,      // essais enregistrés
        InterTrial = 3,     // courte pause entre deux essais
        BlockFinished = 4,  // bloc terminé : retrait du casque + questionnaire 2
        Finished = 5,       // les deux blocs sont terminés : questionnaire 3 + débriefing
    }

    /// <summary>Comment un essai se termine.</summary>
    public enum ValidationMode
    {
        [InspectorName("Bouton / zone de validation uniquement")] ButtonOnly = 0,
        [InspectorName("Relâcher dans la tolérance uniquement")] ReleaseInTolerance = 1,
        [InspectorName("Relâcher dans la tolérance OU bouton")] ReleaseOrButton = 2,
    }

    /// <summary>Ordre des essais dans un bloc.</summary>
    public enum TrialOrderMode
    {
        [InspectorName("Ordre fixe (celui de la liste)")] Fixed = 0,
        [InspectorName("Mélangé par bloc (graine = participant)")] ShufflePerBlock = 1,
        [InspectorName("Même mélange pour les deux blocs")] SameShuffleBothBlocks = 2,
    }

    /// <summary>Cause de fin d'essai (journal étendu).</summary>
    public enum TrialEndReason
    {
        Validation = 0,          // bouton / zone / touche
        AutoRelease = 1,         // relâché dans la tolérance pendant le temps d'attente
        Timeout = 2,             // durée max dépassée
        Cancelled = 3,           // annulé (expérimentateur, pause casque…)
    }

    public enum ValidationSource
    {
        ControllerButton = 0,
        PokeZone = 1,
        Keyboard = 2,
        Script = 3,
    }

    public enum HandSide
    {
        [InspectorName("Gauche")] Left = 0,
        [InspectorName("Droite")] Right = 1,
    }

    public enum DecimalSeparator
    {
        [InspectorName("Point (3.45) — format du protocole")] Point = 0,
        [InspectorName("Virgule (3,45) — Excel en français")] Comma = 1,
    }

    /// <summary>Définition d'un essai : rotation cible = AngleAxis(angle, axe monde) * orientation initiale.</summary>
    [Serializable]
    public struct TrialDefinition
    {
        [Tooltip("Angle de la rotation cible, en degrés (colonne AngleCible_deg).")]
        public float angleDeg;

        [Tooltip("Axe de rotation en coordonnées MONDE (Y = vertical). Normalisé automatiquement.")]
        public Vector3 axis;

        public TrialDefinition(float angleDeg, Vector3 axis)
        {
            this.angleDeg = angleDeg;
            this.axis = axis;
        }

        public Quaternion ToRotation()
        {
            Vector3 a = axis.sqrMagnitude < 1e-8f ? Vector3.up : axis.normalized;
            return Quaternion.AngleAxis(angleDeg, a);
        }

        public override string ToString() => $"{angleDeg:0.#}° autour de ({axis.x:0.##}, {axis.y:0.##}, {axis.z:0.##})";
    }

    /// <summary>Comment les orientations de chaque essai sont choisies.</summary>
    public enum OrientationMode
    {
        [InspectorName("Aléatoire à chaque essai (pièce ET fantôme)")] Random = 0,
        [InspectorName("Liste fixe (orientation initiale fixe + rotations de la liste)")] FixedList = 1,
    }

    /// <summary>Un essai prêt à jouer : orientation de départ de la pièce et orientation du fantôme
    /// (dans le repère du parent de la pièce).</summary>
    [Serializable]
    public struct TrialSpec
    {
        public Quaternion initialLocal;   // orientation de départ de la pièce manipulable
        public Quaternion targetLocal;    // orientation du fantôme
        public float offsetDeg;           // écart angulaire de départ entre les deux (difficulté)
        public Vector3 axis;              // axe de la rotation qui sépare les deux
        public int sourceIndex;           // index de génération (ou dans la liste fixe)

        public override string ToString()
        {
            Vector3 a = initialLocal.eulerAngles, b = targetLocal.eulerAngles;
            return $"#{sourceIndex} ecart={offsetDeg:0.#}° init=({a.x:0},{a.y:0},{a.z:0}) cible=({b.x:0},{b.y:0},{b.z:0})";
        }
    }

    /// <summary>Résultat d'un essai (une ligne du CSV). Variables objectives : temps, précision, reprises.</summary>
    [Serializable]
    public class TrialResult
    {
        public string participantId;
        public PassageOrder order;
        public Technique technique;
        public int blockIndex;            // 0 ou 1
        public int trialNumber;           // 1..N dans le bloc (EssaiNum)
        public TrialSpec spec;            // orientations de l'essai
        public float executionTimeSec;    // VD1 : première saisie -> validation
        public float precisionPct;        // VD2 : 100 % = parfaitement aligné avec le fantôme
        public int clutchCount;           // VD3 : NbReprises_Clutch
        public int grabCount;             // nombre de saisies (après fusion des glitchs)
        public int rawGrabCount;          // nombre brut de saisies
        public int trackingLossCount;     // pertes de tracking pendant une saisie
        public float totalGrabbedTimeSec; // temps cumulé où la pièce est tenue
        public TrialEndReason endReason;
        public ValidationSource validationSource;
        public string timestampIso;
    }

    public static class Precision
    {
        /// <summary>Précision (%) à partir de l'écart angulaire : 100 % = aligné, 0 % = orientation opposée (180°).</summary>
        public static float FromAngle(float angleDeg) => Mathf.Clamp(100f * (1f - angleDeg / 180f), 0f, 100f);
    }

    public static class TechniqueLabels
    {
        /// <summary>Libellé utilisé dans la colonne Technique du CSV (cf. protocole).</summary>
        public static string Csv(Technique t) => t == Technique.Controller ? "Manette" : "MainVirtuelle";

        /// <summary>Code court MM / MH.</summary>
        public static string Code(Technique t) => t == Technique.Controller ? "MM" : "MH";

        /// <summary>Libellé lisible pour l'interface.</summary>
        public static string Display(Technique t) => t == Technique.Controller ? "Manette" : "Main virtuelle";

        public static string Csv(PassageOrder o) => o == PassageOrder.MM_MH ? "MM_MH" : "MH_MM";

        public static Technique TechniqueForBlock(PassageOrder order, int blockIndex)
        {
            bool controllerFirst = order == PassageOrder.MM_MH;
            bool first = blockIndex == 0;
            return (controllerFirst == first) ? Technique.Controller : Technique.Hand;
        }
    }
}
