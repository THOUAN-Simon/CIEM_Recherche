// =====================================================================================
//  DesktopTestGrabber — tester TOUT le déroulé dans l'éditeur SANS casque.
//  Maintenir le clic DROIT = saisir la pièce ; bouger la souris = la faire tourner.
//  Relâcher le clic = relâcher la pièce. (Touche de validation : voir ExperimenterControls.)
//  À désactiver (ou supprimer) pour la vraie passation : par défaut il ne marche que dans l'éditeur.
// =====================================================================================
using UnityEngine;

namespace RotationExperiment
{
    public class DesktopTestGrabber : MonoBehaviour
    {
        public ManipulatedPiece piece;

        [Tooltip("Caméra de référence pour les axes de rotation. Vide = Camera.main.")]
        public Camera referenceCamera;

        [Tooltip("Degrés par pixel de souris.")]
        public float degreesPerPixel = 0.4f;

        [Tooltip("0 = gauche, 1 = droit, 2 = milieu.")]
        [Range(0, 2)] public int mouseButton = 1;

        [Tooltip("Maintenir cette touche + souris horizontale = rotation autour de l'axe de vue (roulis).")]
        public KeyCode rollModifier = KeyCode.LeftShift;

        [Tooltip("Actif seulement dans l'éditeur (sécurité pour les builds Quest).")]
        public bool editorOnly = true;

        private bool _holding;
        private Vector2 _lastMouse;

        private void Awake()
        {
            if (editorOnly && !Application.isEditor) { enabled = false; return; }
            if (piece == null) piece = SceneQuery.FindAny<ManipulatedPiece>();
        }

        private void Update()
        {
            if (piece == null) return;
            var cam = referenceCamera != null ? referenceCamera : Camera.main;
            bool down = KeyboardCompat.GetMouseButton(mouseButton);
            Vector2 mouse = KeyboardCompat.MousePosition;

            if (!_holding && down && piece.InteractionEnabled && !piece.IsGrabbed)
            {
                _holding = true;
                _lastMouse = mouse;
                piece.NotifyGrab();
            }
            else if (_holding && (!down || !piece.InteractionEnabled))
            {
                _holding = false;
                if (piece.IsGrabbed && piece.CurrentGrabber == null) piece.NotifyRelease();
            }

            if (_holding && cam != null)
            {
                Vector2 d = mouse - _lastMouse;
                _lastMouse = mouse;
                Quaternion q;
                if (KeyboardCompat.GetKey(rollModifier))
                    q = Quaternion.AngleAxis(-d.x * degreesPerPixel, cam.transform.forward);
                else
                    q = Quaternion.AngleAxis(-d.x * degreesPerPixel, cam.transform.up) *
                        Quaternion.AngleAxis(d.y * degreesPerPixel, cam.transform.right);
                piece.SetRotation(q * piece.Rotation);
            }
        }
    }
}
