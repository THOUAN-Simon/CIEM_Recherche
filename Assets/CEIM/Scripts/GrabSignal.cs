using UnityEngine;

namespace CEIM
{
    /// <summary>
    /// Base commune des signaux de saisie : « est-ce que la personne saisit, et où ? »
    /// Deux versions : ControllerGrabSignal (gâchette latérale) et PinchGrabSignal (pincement).
    /// Le RotationGrabber ne connaît que cette base : la saisie est traitée de la même façon en MM et en MH.
    /// </summary>
    public abstract class GrabSignal : MonoBehaviour
    {
        /// <summary>Faux si la manette ou la main n'est pas suivie.</summary>
        public abstract bool IsTracked { get; }

        /// <summary>Vrai tant que le geste de saisie est maintenu.</summary>
        public abstract bool IsPressed { get; }

        /// <summary>Point (monde) utilisé pour savoir si on est assez près de la pièce.</summary>
        public abstract Vector3 GrabPoint { get; }

        /// <summary>
        /// Vrai quand le geste de relâchement a commencé sans être terminé : la pièce ne doit plus tourner.
        /// Utilisé par le pincement (décision n° 24) ; faux par défaut (manette).
        /// </summary>
        public virtual bool IsReleasing => false;
    }
}
