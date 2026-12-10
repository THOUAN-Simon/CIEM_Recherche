// =====================================================================================
//  PokeButton — zone/bouton 3D qu'on "touche" avec le bout de l'index ou la manette.
//  Utilisé pour la ZONE DE VALIDATION (action = Validate), et pour d'éventuels boutons
//  dans la scène (« Commencer », « Bloc suivant »…).
//
//  Pas de physique nécessaire : test de distance entre des "pokers" (Transforms des
//  bouts de doigts / manettes) et la zone (sphère, ou collider s'il y en a un).
//  Recherche automatique des pokers : index des PinchGrabSignal + sources des RotationGrabber.
// =====================================================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace RotationExperiment
{
    public enum PokeAction
    {
        [InspectorName("Valider l'essai")] Validate = 0,
        [InspectorName("Avancer (démarrer / fin entraînement / bloc suivant)")] Advance = 1,
        [InspectorName("Aucune (seulement l'UnityEvent)")] None = 2,
    }

    public class PokeButton : MonoBehaviour
    {
        public PokeAction action = PokeAction.Validate;

        [Tooltip("Vide = trouvé automatiquement.")]
        public ExperimentManager manager;

        [Header("Pokers (bouts de doigts, manettes)")]
        public List<Transform> pokers = new List<Transform>();

        [Tooltip("Ajoute automatiquement : index des PinchGrabSignal et sources des RotationGrabber de la scène.")]
        public bool autoCollectPokers = true;

        [Header("Zone")]
        [Tooltip("Collider définissant la zone (trigger conseillé). Vide = sphère de rayon 'radius' autour de ce Transform.")]
        public Collider zoneCollider;

        [Range(0.005f, 0.3f)] public float radius = 0.05f;

        [Tooltip("Marge ajoutée autour du collider (épaisseur du doigt).")]
        [Range(0f, 0.05f)] public float pokerRadius = 0.01f;

        [Tooltip("Délai minimal entre deux appuis (s).")]
        public float cooldownSec = 0.6f;

        [Tooltip("Pour Validate : actif seulement pendant un essai (cache le visuel sinon).")]
        public bool onlyVisibleWhenUsable = false;

        [Tooltip("Objet visuel à afficher/masquer. Doit être un ENFANT (pas ce GameObject lui-même).")]
        public GameObject visual;

        [Header("Retour visuel (optionnel)")]
        public Renderer feedbackRenderer;
        public string colorProperty = "_BaseColor";
        public Color idleColor = new Color(0.2f, 0.5f, 1f);
        public Color hoverColor = new Color(0.4f, 0.8f, 1f);
        public Color pressedColor = new Color(0.2f, 1f, 0.4f);

        [Header("Événements")]
        public UnityEvent onPressed;

        private bool _inside;
        private bool _armed = true;
        private float _lastPress = -99f;
        private MaterialPropertyBlock _mpb;

        private void Awake()
        {
            if (manager == null) manager = SceneQuery.FindAny<ExperimentManager>();
            if (zoneCollider == null) zoneCollider = GetComponent<Collider>();
            _mpb = new MaterialPropertyBlock();
        }

        private void Start()
        {
            if (autoCollectPokers) CollectPokers();
            SetColor(idleColor);
        }

        [ContextMenu("Collecter les pokers automatiquement")]
        public void CollectPokers()
        {
            foreach (var p in SceneQuery.FindAll<PinchGrabSignal>())
                if (p.indexTip != null && !pokers.Contains(p.indexTip)) pokers.Add(p.indexTip);
            foreach (var g in SceneQuery.FindAll<RotationGrabber>())
                if (g.technique == Technique.Controller && !pokers.Contains(g.Source)) pokers.Add(g.Source);
        }

        private void Update()
        {
            // Les index peuvent être créés au runtime (certains rigs) : on réessaie tant qu'on n'a rien.
            if (autoCollectPokers && Time.frameCount % 60 == 0) CollectPokers();

            bool usable = IsUsable();
            if (onlyVisibleWhenUsable && visual != null && visual.activeSelf != usable) visual.SetActive(usable);
            if (!usable) { _inside = false; return; }

            bool inside = false;
            foreach (var p in pokers)
            {
                if (p == null || !p.gameObject.activeInHierarchy) continue;
                if (Contains(p.position)) { inside = true; break; }
            }

            if (!inside) _armed = true; // il faut sortir de la zone pour réarmer

            if (inside && _armed && Time.unscaledTime - _lastPress >= cooldownSec)
            {
                _armed = false;
                _lastPress = Time.unscaledTime;
                Press();
            }

            if (Time.unscaledTime - _lastPress < 0.25f) SetColor(pressedColor);
            else SetColor(inside ? hoverColor : idleColor);
            _inside = inside;
        }

        private bool IsUsable()
        {
            if (manager == null) return action == PokeAction.None;
            switch (action)
            {
                case PokeAction.Validate: return manager.IsTrialActive;
                case PokeAction.Advance: return manager.CanAdvance;
                default: return true;
            }
        }

        private bool Contains(Vector3 point)
        {
            if (zoneCollider != null && zoneCollider.enabled)
            {
                Vector3 c = (zoneCollider is MeshCollider mc && !mc.convex)
                    ? zoneCollider.bounds.ClosestPoint(point)
                    : zoneCollider.ClosestPoint(point);
                return Vector3.Distance(c, point) <= pokerRadius;
            }
            return Vector3.Distance(transform.position, point) <= radius + pokerRadius;
        }

        /// <summary>Appui (aussi appelable depuis un bouton UI ou un autre script).</summary>
        public void Press()
        {
            if (manager != null)
            {
                if (action == PokeAction.Validate) manager.RequestValidation(ValidationSource.PokeZone);
                else if (action == PokeAction.Advance) manager.Advance();
            }
            onPressed?.Invoke();
        }

        private void SetColor(Color c)
        {
            if (feedbackRenderer == null) return;
            feedbackRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(colorProperty, c);
            feedbackRenderer.SetPropertyBlock(_mpb);
        }

        private void OnDrawGizmos()
        {
            if (zoneCollider == null)
            {
                Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.5f);
                Gizmos.DrawWireSphere(transform.position, radius);
            }
        }
    }
}
