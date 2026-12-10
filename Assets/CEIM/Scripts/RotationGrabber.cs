using UnityEngine;

namespace CEIM
{
    /// <summary>
    /// Saisie « rotation seule », identique pour la manette (MM) et la main (MH).
    /// Un RotationGrabber par manette et par main (4 dans la scène).
    ///
    /// Rotation 1:1 : pendant la saisie, la pièce subit exactement la même rotation que la source
    /// (manette ou poignet) depuis le début de la saisie. Sa position ne change pas.
    /// Saisie seulement sur un nouvel appui ou pincement, près de la pièce, si personne ne la tient déjà.
    /// </summary>
    public class RotationGrabber : MonoBehaviour
    {
        [Tooltip("Signal de saisie : ControllerGrabSignal ou PinchGrabSignal.")]
        [SerializeField] private GrabSignal signal;

        [Tooltip("Transform dont la rotation pilote la pièce : la manette (Left/Right Controller) ou le poignet (L_Wrist / R_Wrist).")]
        [SerializeField] private Transform rotationSource;

        [Tooltip("La pièce manipulée (Station > Piece).")]
        [SerializeField] private ManipulatedPiece piece;

        [Tooltip("Distance max (m) entre le point de saisie et la surface de la pièce.")]
        [SerializeField, Range(0f, 0.2f)] private float grabRadius = 0.06f;

        [Header("État (lecture seule, pour le débogage)")]
        [SerializeField] private bool canGrab;
        [SerializeField] private bool isHolding;

        private bool wasPressed;
        private Quaternion sourceAtGrab;
        private Quaternion pieceAtGrab;

        private void Awake()
        {
            if (signal == null) Fail("Signal");
            else if (rotationSource == null) Fail("Rotation Source");
            else if (piece == null) Fail("Piece");
        }

        private void Fail(string field)
        {
            Debug.LogError($"[{name}] RotationGrabber : le champ '{field}' n'est pas assigné dans l'Inspector.", this);
            enabled = false;
        }

        private void OnDisable()
        {
            Release();
            canGrab = false;
            wasPressed = false;
        }

        // LateUpdate : les poses des manettes et des mains sont à jour pour cette image.
        private void LateUpdate()
        {
            bool tracked = signal.IsTracked;
            bool pressed = tracked && signal.IsPressed;

            if (!isHolding)
            {
                canGrab = tracked
                          && piece.CurrentGrabber == null
                          && piece.DistanceTo(signal.GrabPoint) <= grabRadius;

                // Front montant : il faut un nouvel appui (ou un nouveau pincement) pour saisir.
                if (pressed && !wasPressed && canGrab) Grab();
            }
            else
            {
                if (!pressed) Release(); // relâchement, ou perte du suivi
                else piece.Rotation = (rotationSource.rotation * Quaternion.Inverse(sourceAtGrab)) * pieceAtGrab;
            }

            wasPressed = pressed;
        }

        private void Grab()
        {
            if (!piece.TryTake(this)) return;
            isHolding = true;
            canGrab = false;
            sourceAtGrab = rotationSource.rotation;
            pieceAtGrab = piece.Rotation;
        }

        private void Release()
        {
            if (!isHolding) return;
            isHolding = false;
            piece.Give(this);
        }

        private void OnDrawGizmosSelected()
        {
            if (signal == null) return;
            Gizmos.color = new Color(0.3f, 0.6f, 1f, 0.7f);
            bool live = Application.isPlaying && signal.enabled && signal.IsTracked;
            Gizmos.DrawWireSphere(live ? signal.GrabPoint : signal.transform.position, grabRadius);
        }
    }
}
