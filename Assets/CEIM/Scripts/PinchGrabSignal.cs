using UnityEngine;
using UnityEngine.XR.Hands;

namespace CEIM
{
    /// <summary>
    /// Saisie à la main : pincement pouce-index, mesuré entre les os ThumbTip et IndexTip du visuel de main.
    /// Hystérésis : le pincement commence sous 'pinchOnDistance' et se termine au-dessus de 'pinchOffDistance'.
    /// Entre 'freezeDistance' et 'pinchOffDistance', les doigts s'ouvrent : la pièce est figée (IsReleasing),
    /// pour que le relâchement ne la déplace pas (décision n° 24).
    /// </summary>
    public class PinchGrabSignal : GrabSignal
    {
        [Tooltip("Composant XR Hand Tracking Events de la main (sur Left/Right Hand Quest Visual).")]
        [SerializeField] private XRHandTrackingEvents handTracking;

        [Tooltip("Os du bout du pouce : L_ThumbTip ou R_ThumbTip.")]
        [SerializeField] private Transform thumbTip;

        [Tooltip("Os du bout de l'index : L_IndexTip ou R_IndexTip.")]
        [SerializeField] private Transform indexTip;

        [Tooltip("Distance pouce-index (m) en dessous de laquelle le pincement commence.")]
        [SerializeField, Range(0.005f, 0.05f)] private float pinchOnDistance = 0.02f;

        [Tooltip("Distance (m) au-dessus de laquelle le pincement se termine (doit être plus grande).")]
        [SerializeField, Range(0.01f, 0.08f)] private float pinchOffDistance = 0.035f;

        [Tooltip("Pendant un pincement, au-dessus de cette distance (m) la pièce est figée : les doigts s'ouvrent. " +
                 "Entre 'Pinch On' et 'Pinch Off'.")]
        [SerializeField, Range(0.005f, 0.08f)] private float freezeDistance = 0.025f;

        [Header("État (lecture seule, pour le débogage)")]
        [SerializeField] private float currentDistance;
        [SerializeField] private bool pressed;
        [SerializeField] private bool tracked;
        [SerializeField] private bool releasing;

        public override bool IsTracked => tracked;
        public override bool IsReleasing => releasing;
        public override bool IsPressed => pressed;
        public override Vector3 GrabPoint => (thumbTip.position + indexTip.position) * 0.5f;

        private void Awake()
        {
            if (handTracking == null) Fail("Hand Tracking");
            else if (thumbTip == null) Fail("Thumb Tip");
            else if (indexTip == null) Fail("Index Tip");
            else if (freezeDistance < pinchOnDistance || freezeDistance >= pinchOffDistance)
                Debug.LogWarning($"[{name}] PinchGrabSignal : 'Freeze Distance' devrait être entre 'Pinch On' " +
                                 "et 'Pinch Off'.", this);
        }

        private void Fail(string field)
        {
            Debug.LogError($"[{name}] PinchGrabSignal : le champ '{field}' n'est pas assigné dans l'Inspector.", this);
            enabled = false;
        }

        private void OnDisable()
        {
            pressed = false;
            tracked = false;
            releasing = false;
        }

        private void Update()
        {
            tracked = handTracking.handIsTracked
                      && thumbTip.gameObject.activeInHierarchy
                      && indexTip.gameObject.activeInHierarchy;

            if (!tracked) { pressed = false; releasing = false; return; }

            currentDistance = Vector3.Distance(thumbTip.position, indexTip.position);
            if (!pressed && currentDistance <= pinchOnDistance) pressed = true;
            else if (pressed && currentDistance >= pinchOffDistance) pressed = false;
            releasing = pressed && currentDistance > freezeDistance;
        }
    }
}
