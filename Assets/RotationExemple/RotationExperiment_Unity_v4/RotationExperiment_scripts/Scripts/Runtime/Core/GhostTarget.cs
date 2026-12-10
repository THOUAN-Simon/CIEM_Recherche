// =====================================================================================
//  GhostTarget — la pièce fantôme qui montre l'orientation cible, placée à côté de la pièce.
//  Conseil : dupliquer la pièce (même modèle, même pivot) et lui mettre un matériau transparent.
//  Le script ne touche qu'à l'orientation (pas à la position) et, en option, à la couleur.
// =====================================================================================
using UnityEngine;

namespace RotationExperiment
{
    [DisallowMultipleComponent]
    public class GhostTarget : MonoBehaviour
    {
        [Tooltip("Transform qui prend l'orientation cible. Vide = ce GameObject.")]
        public Transform rotationRoot;

        [Tooltip("Objet visuel à masquer/afficher. Vide = ce GameObject.")]
        public GameObject visualRoot;

        [Header("Feedback d'alignement (optionnel)")]
        [Tooltip("Renderers à teinter. Vide = tous les renderers enfants.")]
        public Renderer[] renderers;

        [Tooltip("Nom de la propriété couleur du shader (URP Lit = _BaseColor, Built-in = _Color).")]
        public string colorProperty = "_BaseColor";

        public Color farColor = new Color(1f, 0.35f, 0.25f, 0.35f);
        public Color nearColor = new Color(1f, 0.85f, 0.2f, 0.35f);
        public Color alignedColor = new Color(0.25f, 1f, 0.4f, 0.45f);

        [Tooltip("En dessous de (tolérance × ce facteur), la couleur passe progressivement de 'far' à 'near'.")]
        [Range(1f, 10f)] public float nearFactor = 3f;

        private MaterialPropertyBlock _mpb;
        private int _colorId;
        private bool _feedbackActive;

        public Transform Root => rotationRoot != null ? rotationRoot : transform;
        public Quaternion TargetRotation { get; private set; }

        private void Awake()
        {
            if (renderers == null || renderers.Length == 0) renderers = GetComponentsInChildren<Renderer>(true);
            _mpb = new MaterialPropertyBlock();
            _colorId = Shader.PropertyToID(colorProperty);
            TargetRotation = Root.rotation;
        }

        public void Show(Quaternion targetWorldRotation)
        {
            TargetRotation = targetWorldRotation;
            Root.rotation = targetWorldRotation;
            SetVisible(true);
        }

        public void Hide() => SetVisible(false);

        public void SetVisible(bool visible)
        {
            var go = visualRoot != null ? visualRoot : gameObject;
            // Si le script est sur l'objet visuel lui-même, on cache seulement les renderers (sinon le script se désactive).
            if (go == gameObject)
            {
                foreach (var r in renderers) if (r != null) r.enabled = visible;
            }
            else go.SetActive(visible);
        }

        /// <summary>Met à jour la couleur selon l'erreur. enabled=false => couleur d'origine du matériau.</summary>
        public void SetAlignmentFeedback(bool enabled, float errorDeg, float toleranceDeg)
        {
            if (renderers == null) return;
            if (!enabled)
            {
                if (_feedbackActive)
                {
                    foreach (var r in renderers) if (r != null) r.SetPropertyBlock(null);
                    _feedbackActive = false;
                }
                return;
            }

            Color c;
            if (errorDeg <= toleranceDeg) c = alignedColor;
            else
            {
                float t = Mathf.InverseLerp(toleranceDeg * nearFactor, toleranceDeg, errorDeg);
                c = Color.Lerp(farColor, nearColor, t);
            }

            foreach (var r in renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(_colorId, c);
                if (_colorId != Shader.PropertyToID("_Color")) _mpb.SetColor("_Color", c);
                r.SetPropertyBlock(_mpb);
            }
            _feedbackActive = true;
        }
    }
}
