using UnityEngine;
using UnityEngine.InputSystem;

namespace CEIM
{
    /// <summary>
    /// Saisie à la manette : gâchette latérale (Grip), avec un seuil d'appui et un seuil de relâchement.
    /// Les deux actions sont définies dans l'Inspector (chemins de binding visibles).
    /// </summary>
    public class ControllerGrabSignal : GrabSignal
    {
        [Tooltip("Valeur 0..1 de la gâchette latérale. Binding : <XRController>{LeftHand}/grip (ou {RightHand}).")]
        [SerializeField] private InputActionProperty grip =
            new InputActionProperty(new InputAction("Grip", InputActionType.Value, expectedControlType: "Axis"));

        [Tooltip("Manette suivie ou non. Binding : <XRController>{LeftHand}/isTracked (ou {RightHand}).")]
        [SerializeField] private InputActionProperty isTracked =
            new InputActionProperty(new InputAction("Is Tracked", InputActionType.Value, expectedControlType: "Button"));

        [Tooltip("Point de saisie : en général l'objet de la manette dans le rig (Left Controller / Right Controller).")]
        [SerializeField] private Transform grabPoint;

        [Tooltip("La saisie commence au-dessus de cette valeur de gâchette.")]
        [SerializeField, Range(0f, 1f)] private float pressThreshold = 0.6f;

        [Tooltip("La saisie se termine en dessous de cette valeur (doit être plus petite que le seuil d'appui).")]
        [SerializeField, Range(0f, 1f)] private float releaseThreshold = 0.4f;

        [Header("État (lecture seule, pour le débogage)")]
        [SerializeField] private float gripValue;
        [SerializeField] private bool pressed;
        [SerializeField] private bool tracked;

        public override bool IsTracked => tracked;
        public override bool IsPressed => pressed;
        public override Vector3 GrabPoint => grabPoint.position;

        private void Awake()
        {
            if (grabPoint == null)
            {
                Debug.LogError($"[{name}] ControllerGrabSignal : le champ 'Grab Point' n'est pas assigné dans l'Inspector.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            grip.action?.Enable();
            isTracked.action?.Enable();
        }

        private void OnDisable()
        {
            // Une action venant d'un asset partagé n'est pas désactivée ici (elle sert peut-être ailleurs).
            if (grip.reference == null) grip.action?.Disable();
            if (isTracked.reference == null) isTracked.action?.Disable();
            pressed = false;
            tracked = false;
        }

        private void Update()
        {
            tracked = isTracked.action != null && isTracked.action.ReadValue<float>() > 0.5f;
            gripValue = grip.action != null ? grip.action.ReadValue<float>() : 0f;

            if (!tracked) pressed = false;
            else if (!pressed && gripValue >= pressThreshold) pressed = true;
            else if (pressed && gripValue <= releaseThreshold) pressed = false;
        }
    }
}
