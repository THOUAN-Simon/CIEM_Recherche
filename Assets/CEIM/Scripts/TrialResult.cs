using System.Globalization;
using UnityEngine;

namespace CEIM
{
    public enum TrialEndCause { Validation, TempsEcoule }

    /// <summary>Résultat d'un essai : ce qui ira dans le CSV à l'étape 3.</summary>
    public class TrialResult
    {
        public Technique Technique;
        public TrialSeries Series;
        public int TrialNumber;          // 1, 2, 3…
        public Quaternion GhostRotation; // orientation du fantôme (la cible) pendant l'essai
        public float InitialAngleDeg;    // écart pièce ↔ fantôme au départ
        public float FinalErrorDeg;      // écart à la fin (Quaternion.Angle)
        public float DurationS;          // de la 1re saisie à la fin
        public int GrabCount;            // nombre de saisies (reprises = GrabCount − 1)
        public TrialEndCause EndCause;

        public override string ToString() => string.Format(CultureInfo.InvariantCulture,
            "{0} {1} n°{2} | angle initial {3:0.0}° | écart final {4:0.00}° | temps {5:0.00} s | saisies {6} | fin : {7}",
            Technique, Series, TrialNumber, InitialAngleDeg, FinalErrorDeg, DurationS, GrabCount, EndCause);
    }
}
