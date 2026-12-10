// =====================================================================================
//  RotationGrabber — saisie "rotation seule", identique pour la manette et la main.
//
//  Un RotationGrabber par main/manette (donc 4 dans une scène typique :
//  Manette G, Manette D, Main G, Main D). Chacun a :
//    * une technique (Manette / Main virtuelle) -> activé seulement pendant le bon bloc ;
//    * un GrabSignal (gâchette ou pincement) ;
//    * une "rotationSource" : le Transform dont la rotation pilote la pièce
//      (l'ancre de la manette, ou le poignet/la paume pour la main).
//
//  Mapping 1:1 (isomorphe) : la pièce subit exactement la même rotation que la
//  main/manette depuis le début de la saisie. Le pivot reste fixe (position verrouillée).
//  => les deux conditions ne diffèrent QUE par la technique, pas par le mapping.
// =====================================================================================
using UnityEngine;
using UnityEngine.Events;

namespace RotationExperiment
{
    public class RotationGrabber : MonoBehaviour
    {
        [Header("Identité")]
        public Technique technique = Technique.Controller;
        public HandSide side = HandSide.Right;

        [Header("Références")]
        [Tooltip("Signal de saisie (gâchette, pincement…). Vide = cherché sur ce GameObject.")]
        public GrabSignal signal;

        [Tooltip("Transform dont la ROTATION pilote la pièce : ancre de la manette, ou poignet/paume de la main. Vide = ce Transform.")]
        public Transform rotationSource;

        [Tooltip("Pièce manipulée. Vide = trouvée automatiquement dans la scène.")]
        public ManipulatedPiece piece;

        [Header("Saisie")]
        [Tooltip("Distance max (m) entre le point de saisie et la surface de la pièce pour pouvoir la saisir.")]
        [Range(0f, 0.5f)] public float grabRadius = 0.06f;

        [Tooltip("Décoché = saisie possible à n'importe quelle distance (à éviter pour l'expérience).")]
        public bool requireProximity = true;

        [Tooltip("Lissage de la rotation (0 = aucun, recommandé). Si utilisé, le mettre IDENTIQUE pour les deux techniques.")]
        [Range(0f, 0.95f)] public float rotationSmoothing = 0f;

        [Tooltip("Petite vibration à la saisie (manettes uniquement). Laisser décoché pour ne pas avantager une technique.")]
        public bool hapticOnGrab = false;

        [Header("Événements (visuels de survol, sons…)")]
        public UnityEvent<bool> onCanGrabChanged;
        public UnityEvent onGrab;
        public UnityEvent onRelease;

        public bool IsHolding { get; private set; }
        public bool CanGrab { get; private set; }

        private bool _wasPressed;
        private Quaternion _sourceAtGrab;
        private Quaternion _pieceAtGrab;

        public Transform Source => rotationSource != null ? rotationSource : transform;

        private void Awake()
        {
            if (signal == null) signal = GetComponent<GrabSignal>();
            if (piece == null) piece = SceneQuery.FindAny<ManipulatedPiece>();
        }

        private void OnDisable()
        {
            if (IsHolding) ForceRelease();
            SetCanGrab(false);
            _wasPressed = false;
        }

        // LateUpdate : les poses XR sont à jour, et on écrit la rotation avant le rendu.
        private void LateUpdate()
        {
            if (signal == null || piece == null) return;

            bool tracked = signal.IsTracked;
            bool pressed = tracked && signal.IsPressed;

            if (!IsHolding)
            {
                bool canGrab = tracked && piece.InteractionEnabled && piece.CurrentGrabber == null && !piece.IsGrabbed && IsCloseEnough();
                SetCanGrab(canGrab);

                // Saisie uniquement sur front montant : il faut (re)fermer la main / (ré)appuyer.
                if (pressed && !_wasPressed && canGrab) BeginHold();
            }
            else
            {
                if (!tracked)
                {
                    piece.NotifyTrackingLost();
                    EndHold();
                }
                else if (!pressed || !piece.InteractionEnabled) EndHold();
                else ApplyRotation();
            }

            _wasPressed = pressed;
        }

        private bool IsCloseEnough()
        {
            if (!requireProximity) return true;
            Vector3 p = signal.TryGetGrabPoint(out var gp) ? gp : Source.position;
            return piece.DistanceTo(p) <= grabRadius;
        }

        private void BeginHold()
        {
            IsHolding = true;
            SetCanGrab(false);
            _sourceAtGrab = Source.rotation;
            _pieceAtGrab = piece.Rotation;
            piece.CurrentGrabber = this;
            piece.NotifyGrab();
            if (hapticOnGrab && technique == Technique.Controller) XRControllerInput.SendHaptic(side, 0.3f, 0.05f);
            onGrab?.Invoke();
        }

        private void ApplyRotation()
        {
            // Rotation relative de la source depuis la saisie, appliquée en repère monde.
            Quaternion delta = Source.rotation * Quaternion.Inverse(_sourceAtGrab);
            Quaternion target = delta * _pieceAtGrab;
            if (rotationSmoothing > 0f)
            {
                // Lissage indépendant du framerate.
                float k = 1f - Mathf.Pow(rotationSmoothing, Time.deltaTime * 90f);
                target = Quaternion.Slerp(piece.Rotation, target, k);
            }
            piece.SetRotation(target);
        }

        private void EndHold()
        {
            if (!IsHolding) return;
            IsHolding = false;
            if (piece.CurrentGrabber == this) piece.CurrentGrabber = null;
            piece.NotifyRelease();
            onRelease?.Invoke();
        }

        /// <summary>Appelé par la pièce / le manager pour forcer le relâchement.</summary>
        public void ForceRelease()
        {
            EndHold();
            // Empêche une re-saisie immédiate si la gâchette est toujours enfoncée.
            _wasPressed = true;
        }

        private void SetCanGrab(bool value)
        {
            if (CanGrab == value) return;
            CanGrab = value;
            onCanGrabChanged?.Invoke(value);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = technique == Technique.Controller ? new Color(0.3f, 0.6f, 1f, 0.7f) : new Color(1f, 0.5f, 0.8f, 0.7f);
            Vector3 p = Source.position;
            if (signal != null && signal.TryGetGrabPoint(out var gp)) p = gp;
            Gizmos.DrawWireSphere(p, grabRadius);
        }
    }
}
