// =====================================================================================
//  Fait partie de RotationExperiment — voir GrabSignal.cs pour la vue d'ensemble.
// =====================================================================================
using UnityEngine;

namespace RotationExperiment
{
    /// <summary>
    /// Signal piloté par d'autres scripts / UnityEvents.
    /// Ex. Meta : un "Selector" de pincement, un OVRHand, ou n'importe quel événement de toolkit.
    /// </summary>
    public class ExternalGrabSignal : GrabSignal
    {
        [SerializeField] private bool pressed;
        [SerializeField] private bool tracked = true;

        public override bool IsPressed => pressed;
        public override bool IsTracked => tracked;

        public void Press() => pressed = true;
        public void Release() => pressed = false;
        public void SetPressed(bool value) => pressed = value;
        public void SetTracked(bool value) => tracked = value;
    }
}
