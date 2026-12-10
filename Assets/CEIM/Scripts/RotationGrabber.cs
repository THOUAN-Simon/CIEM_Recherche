using UnityEngine;

namespace CEIM
{
    /// <summary>
    /// Saisie « rotation seule », identique pour la manette (MM) et la main (MH).
    /// Un RotationGrabber par manette et par main (4 dans la scène).
    ///
    /// Correspondance « le point saisi suit la main » (décision n° 11) :
    ///  1. Bascule : la pièce tourne autour de son centre pour que la direction centre → point de saisie
    ///     suive la main (la main descend, le point saisi descend).
    ///  2. Torsion : tourner le poignet autour de l'axe centre → main fait tourner la pièce autour de cet axe.
    /// La position de la pièce ne change jamais.
    /// Saisie seulement sur un nouvel appui ou pincement, près de la pièce, si personne ne la tient déjà.
    /// </summary>
    public class RotationGrabber : MonoBehaviour
    {
        [Tooltip("Signal de saisie : ControllerGrabSignal ou PinchGrabSignal.")]
        [SerializeField] private GrabSignal signal;

        [Tooltip("Transform dont on lit la torsion : la manette (Left/Right Controller) ou le poignet (L_Wrist / R_Wrist).")]
        [SerializeField] private Transform rotationSource;

        [Tooltip("La pièce manipulée (Station > Piece).")]
        [SerializeField] private ManipulatedPiece piece;

        [Tooltip("Distance max (m) entre le point de saisie et la surface de la pièce.")]
        [SerializeField, Range(0f, 0.3f)] private float grabRadius = 0.10f;

        [Tooltip("Distance min (m) entre le point de saisie et le centre de la pièce. En dessous, la bascule " +
                 "devient trop sensible : la saisie est refusée.")]
        [SerializeField, Range(0f, 0.1f)] private float minLever = 0.03f;

        [Header("État (lecture seule, pour le débogage)")]
        [SerializeField] private bool canGrab;
        [SerializeField] private bool isHolding;
        [SerializeField] private bool frozen; // relâchement commencé : la pièce ne tourne plus

        private bool wasPressed;
        private Quaternion sourceAtGrab;
        private Quaternion pieceAtGrab;
        private Vector3 leverAtGrab; // centre de la pièce → point de saisie, au moment de la saisie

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
            // À la réactivation (début d'essai), un appui déjà maintenu ne saisit pas : il faudra relâcher puis rappuyer.
            wasPressed = true;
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
                          && piece.DistanceTo(signal.GrabPoint) <= grabRadius
                          && Lever().magnitude >= minLever;

                // Front montant : il faut un nouvel appui (ou un nouveau pincement) pour saisir.
                if (pressed && !wasPressed && canGrab) Grab();
            }
            else
            {
                if (!pressed) Release(); // relâchement, ou perte du suivi
                else if (signal.IsReleasing) frozen = true;
                else
                {
                    // Les doigts se referment sans avoir relâché : on repart de la position actuelle, sans saut.
                    if (frozen) { TakeReferences(); frozen = false; }
                    ApplyRotation();
                }
            }

            wasPressed = pressed;
        }

        private Vector3 Lever() => signal.GrabPoint - piece.transform.position;

        private void ApplyRotation()
        {
            Vector3 lever = Lever();
            if (lever.magnitude < minLever) return; // main trop près du centre : on garde la dernière orientation

            // 1. Bascule : amène l'ancienne direction centre → main sur la nouvelle.
            Quaternion swing = Quaternion.FromToRotation(leverAtGrab, lever);

            // 2. Torsion : part de la rotation de la main autour de l'axe centre → main.
            Quaternion handDelta = rotationSource.rotation * Quaternion.Inverse(sourceAtGrab);
            Quaternion twist = TwistAround(handDelta, lever.normalized);

            piece.Rotation = twist * swing * pieceAtGrab;
        }

        /// <summary>Composante d'une rotation autour d'un axe donné (décomposition « swing-twist »).</summary>
        private static Quaternion TwistAround(Quaternion q, Vector3 axis)
        {
            Vector3 v = new Vector3(q.x, q.y, q.z);
            Vector3 p = Vector3.Project(v, axis);
            var twist = new Quaternion(p.x, p.y, p.z, q.w);
            float n = Mathf.Sqrt(twist.x * twist.x + twist.y * twist.y + twist.z * twist.z + twist.w * twist.w);
            if (n < 1e-6f) return Quaternion.identity; // rotation de 180° perpendiculaire à l'axe : pas de torsion
            return new Quaternion(twist.x / n, twist.y / n, twist.z / n, twist.w / n);
        }

        private void Grab()
        {
            if (!piece.TryTake(this)) return;
            isHolding = true;
            canGrab = false;
            frozen = false;
            TakeReferences();
        }

        /// <summary>Mémorise les orientations de la main et de la pièce, point de départ de la rotation.</summary>
        private void TakeReferences()
        {
            sourceAtGrab = rotationSource.rotation;
            pieceAtGrab = piece.Rotation;
            leverAtGrab = Lever();
        }

        /// <summary>
        /// Lâche la pièce sur demande (fin du temps limité). Pour la reprendre, il faudra un nouvel appui
        /// ou un nouveau pincement.
        /// </summary>
        public void ForceRelease() => Release();

        private void Release()
        {
            if (!isHolding) return;
            isHolding = false;
            frozen = false;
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
