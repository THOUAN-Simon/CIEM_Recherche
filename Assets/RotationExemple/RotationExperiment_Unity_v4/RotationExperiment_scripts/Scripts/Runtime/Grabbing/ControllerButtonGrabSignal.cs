// =====================================================================================
//  Fait partie de RotationExperiment — voir GrabSignal.cs pour la vue d'ensemble.
// =====================================================================================
using UnityEngine;

namespace RotationExperiment
{
    /// <summary>Saisie avec la gâchette d'une manette (aucune dépendance au toolkit).</summary>
    public class ControllerButtonGrabSignal : GrabSignal
    {
        public HandSide hand = HandSide.Right;

        [Tooltip("Gâchette utilisée pour saisir.")]
        public ControllerButton button = ControllerButton.Grip;

        public HysteresisButton threshold = new HysteresisButton();

        public override bool IsPressed => threshold.IsPressed;
        public override bool IsTracked => XRControllerInput.IsControllerConnected(hand);

        private void Update()
        {
            threshold.Update(XRControllerInput.ReadValue(hand, button));
        }

        private void OnDisable() { threshold.Reset(); }
    }
}
