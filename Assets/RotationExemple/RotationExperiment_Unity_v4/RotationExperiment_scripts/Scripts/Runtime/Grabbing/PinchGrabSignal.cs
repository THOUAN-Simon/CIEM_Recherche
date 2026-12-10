// =====================================================================================
//  Fait partie de RotationExperiment — voir GrabSignal.cs pour la vue d'ensemble.
// =====================================================================================
using UnityEngine;

namespace RotationExperiment
{
    /// <summary>
    /// Pincement pouce-index à partir des Transforms des bouts de doigts.
    /// Si les Transforms ne sont pas assignés, ils sont cherchés automatiquement par nom
    /// sous "handRoot" (noms contenant "thumb"+"tip" et "index"+"tip").
    /// </summary>
    public class PinchGrabSignal : GrabSignal
    {
        [Tooltip("Racine du rig de la main (pour la recherche automatique des bouts de doigts).")]
        public Transform handRoot;

        public Transform thumbTip;
        public Transform indexTip;

        [Tooltip("Objet actif uniquement quand la main est suivie (ex : le visuel de la main). " +
                 "S'il est inactif => main non suivie. Vide = toujours considérée suivie si les doigts existent.")]
        public GameObject trackedIndicator;

        [Header("Seuils du pincement (hystérésis)")]
        [Tooltip("Distance pouce-index (m) en dessous de laquelle le pincement commence.")]
        [Range(0.005f, 0.05f)] public float pinchOnDistance = 0.02f;

        [Tooltip("Distance (m) au-dessus de laquelle le pincement se termine (doit être > pinchOnDistance).")]
        [Range(0.01f, 0.08f)] public float pinchOffDistance = 0.035f;

        [Tooltip("Debug : distance actuelle pouce-index (m).")]
        [SerializeField] private float currentDistance;

        private bool _pressed;
        private float _nextSearch;

        public override bool IsPressed => _pressed;

        public override bool IsTracked
        {
            get
            {
                if (thumbTip == null || indexTip == null) return false;
                if (!thumbTip.gameObject.activeInHierarchy || !indexTip.gameObject.activeInHierarchy) return false;
                return trackedIndicator == null || trackedIndicator.activeInHierarchy;
            }
        }

        public override bool TryGetGrabPoint(out Vector3 point)
        {
            if (thumbTip == null || indexTip == null) { point = default; return false; }
            point = (thumbTip.position + indexTip.position) * 0.5f;
            return true;
        }

        private void Update()
        {
            if ((thumbTip == null || indexTip == null) && Time.unscaledTime >= _nextSearch)
            {
                _nextSearch = Time.unscaledTime + 1f; // certains rigs créent les os au runtime
                AutoFindTips();
            }

            if (!IsTracked) { _pressed = false; return; }

            currentDistance = Vector3.Distance(thumbTip.position, indexTip.position);
            if (!_pressed && currentDistance <= pinchOnDistance) _pressed = true;
            else if (_pressed && currentDistance >= Mathf.Max(pinchOffDistance, pinchOnDistance + 0.002f)) _pressed = false;
        }

        private void OnDisable() { _pressed = false; }

        [ContextMenu("Chercher automatiquement les bouts de doigts")]
        public void AutoFindTips()
        {
            var root = handRoot != null ? handRoot : transform;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (!n.Contains("tip")) continue;
                if (thumbTip == null && n.Contains("thumb")) thumbTip = t;
                else if (indexTip == null && n.Contains("index")) indexTip = t;
            }
        }
    }
}
