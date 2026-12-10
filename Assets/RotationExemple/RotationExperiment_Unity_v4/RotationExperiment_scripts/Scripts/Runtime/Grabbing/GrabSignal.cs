// =====================================================================================
//  Signaux de saisie — "est-ce que l'utilisateur est en train de saisir ?"
//  Un RotationGrabber lit un GrabSignal. Trois implémentations :
//
//   * ControllerButtonGrabSignal : gâchette d'une manette Quest (Grip ou Trigger).
//   * PinchGrabSignal            : pincement pouce/index calculé à partir de deux Transforms
//                                  (bouts des doigts) -> marche avec n'importe quel rig de mains
//                                  (XR Hands / XRI, Meta Interaction SDK, OVRSkeleton…).
//   * ExternalGrabSignal         : piloté de l'extérieur (UnityEvents, autre script).
// =====================================================================================
using UnityEngine;

namespace RotationExperiment
{
    public abstract class GrabSignal : MonoBehaviour
    {
        /// <summary>Vrai tant que l'utilisateur maintient le geste de saisie.</summary>
        public abstract bool IsPressed { get; }

        /// <summary>Faux si la main/manette n'est pas suivie (tracking perdu).</summary>
        public virtual bool IsTracked => true;

        /// <summary>Point de saisie (ex : milieu du pincement). False = utiliser la pose du grabber.</summary>
        public virtual bool TryGetGrabPoint(out Vector3 point)
        {
            point = default;
            return false;
        }
    }
}
