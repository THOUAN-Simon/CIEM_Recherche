// =====================================================================================
//  ManipulatedPiece — à placer sur la pièce mécanique que le participant fait tourner.
//
//  Rôle :
//   * sait si la pièce est tenue (et par combien de "mains"), compte les saisies/reprises ;
//   * verrouille la position (seule la rotation compte dans ce protocole) ;
//   * calcule l'écart angulaire avec le fantôme (base de la précision %), symétries comprises.
//
//  Fonctionne avec N'IMPORTE QUEL système de saisie :
//   - A) les RotationGrabber fournis (recommandé : même mapping 1:1 pour MM et MH) ;
//   - B) XR Interaction Toolkit : XRGrabInteractable > Interactable Events >
//        Select Entered -> NotifyGrab()   /   Select Exited -> NotifyRelease()
//   - C) Meta Interaction SDK : InteractableUnityEventWrapper >
//        When Select -> NotifyGrab()      /   When Unselect -> NotifyRelease()
// =====================================================================================
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace RotationExperiment
{
    [DisallowMultipleComponent]
    public class ManipulatedPiece : MonoBehaviour
    {
        [Header("Rotation")]
        [Tooltip("Transform qui tourne réellement. Vide = ce GameObject.")]
        public Transform rotationRoot;

        [Tooltip("Bloque la position : seule l'orientation peut changer (recommandé pour ce protocole).")]
        public bool lockPosition = true;

        [Header("Proximité (utilisée par les RotationGrabber)")]
        [Tooltip("Colliders utilisés pour savoir si une main/manette est assez proche pour saisir. Vide = tous les colliders enfants.")]
        public List<Collider> grabColliders = new List<Collider>();

        [Tooltip("Rayon utilisé si aucun collider n'est trouvé (distance au pivot).")]
        public float fallbackRadius = 0.12f;

        [Header("Chemin B/C : composants du toolkit à désactiver entre les essais")]
        [Tooltip("Ex : XRGrabInteractable, Grabbable (Meta). Ils sont désactivés quand l'interaction est bloquée " +
                 "(entre essais, pauses) afin de forcer le relâchement.")]
        public List<Behaviour> toolkitComponentsToToggle = new List<Behaviour>();

        [Header("Événements")]
        public UnityEvent onGrabbed;
        public UnityEvent onReleased;

        /// <summary>(merged) = vrai si la saisie suit un relâchement très court (glitch fusionné).</summary>
        public event Action<bool> Grabbed;
        public event Action Released;
        public event Action TrackingLost;

        // --------------------------------------------------------------- état
        private int _holders;
        private bool _interactionEnabled = true;
        private Vector3 _lockedPosition;
        private float _grabStartTime;
        private float _lastReleaseTime = -999f;

        public bool IsGrabbed => _holders > 0;
        public bool InteractionEnabled => _interactionEnabled;
        public Transform Root => rotationRoot != null ? rotationRoot : transform;
        public Quaternion Rotation => Root.rotation;

        /// <summary>Le RotationGrabber qui tient la pièce (null si saisie par un toolkit externe).</summary>
        public RotationGrabber CurrentGrabber { get; internal set; }

        public int GrabCount { get; private set; }
        public int RawGrabCount { get; private set; }
        public int TrackingLossCount { get; private set; }
        public float TotalGrabbedTime { get; private set; }
        public float LastReleaseTime => _lastReleaseTime;

        /// <summary>Fenêtre de fusion des glitchs (réglée par l'ExperimentManager depuis la config).</summary>
        [NonSerialized] public float regrabMergeWindow = 0.12f;

        // --------------------------------------------------------------- cycle de vie
        private void Awake()
        {
            if (grabColliders == null || grabColliders.Count == 0)
                grabColliders = new List<Collider>(GetComponentsInChildren<Collider>(true));
            _lockedPosition = Root.position;
        }

        private void OnEnable() { Application.onBeforeRender += EnforcePosition; }
        private void OnDisable() { Application.onBeforeRender -= EnforcePosition; }

        private void LateUpdate()
        {
            EnforcePosition();
            if (IsGrabbed) TotalGrabbedTime += Time.deltaTime;
        }

        private void EnforcePosition()
        {
            if (lockPosition && Root.position != _lockedPosition) Root.position = _lockedPosition;
        }

        /// <summary>À appeler si la pièce est déplacée volontairement (ex : StationPlacer).</summary>
        public void RefreshLockedPosition() { _lockedPosition = Root.position; }

        // --------------------------------------------------------------- API saisie (à brancher)
        /// <summary>Une main/manette commence à tenir la pièce. Branchable sur un UnityEvent.</summary>
        public void NotifyGrab()
        {
            if (!_interactionEnabled) return;
            _holders++;
            if (_holders == 1) BeginGrab();
        }

        /// <summary>Une main/manette relâche la pièce. Branchable sur un UnityEvent.</summary>
        public void NotifyRelease()
        {
            if (_holders <= 0) return;
            _holders--;
            if (_holders == 0) EndGrab();
        }

        /// <summary>Signale une perte de tracking pendant la saisie (compteur pour le nettoyage des données).</summary>
        public void NotifyTrackingLost()
        {
            TrackingLossCount++;
            TrackingLost?.Invoke();
        }

        /// <summary>Force le relâchement (fin d'essai, pause…).</summary>
        public void ForceReleaseAll()
        {
            if (CurrentGrabber != null) CurrentGrabber.ForceRelease();
            if (_holders > 0)
            {
                _holders = 0;
                EndGrab();
            }
            CurrentGrabber = null;
        }

        /// <summary>Autorise/bloque toute saisie. Bloquer force aussi le relâchement.</summary>
        public void SetInteractionEnabled(bool enabled)
        {
            if (!enabled) ForceReleaseAll();
            _interactionEnabled = enabled;
            foreach (var b in toolkitComponentsToToggle)
                if (b != null) b.enabled = enabled;
        }

        public void ResetCounters()
        {
            GrabCount = 0;
            RawGrabCount = 0;
            TrackingLossCount = 0;
            TotalGrabbedTime = 0f;
            _lastReleaseTime = -999f;
        }

        private void BeginGrab()
        {
            RawGrabCount++;
            bool merged = GrabCount > 0 && (Time.time - _lastReleaseTime) < regrabMergeWindow;
            if (!merged) GrabCount++;
            _grabStartTime = Time.time;
            Grabbed?.Invoke(merged);
            onGrabbed?.Invoke();
        }

        private void EndGrab()
        {
            _lastReleaseTime = Time.time;
            Released?.Invoke();
            onReleased?.Invoke();
        }

        // --------------------------------------------------------------- orientation
        public void SetRotation(Quaternion worldRotation)
        {
            Root.rotation = worldRotation;
        }

        /// <summary>Erreur angulaire (0..180°) entre la pièce et la cible, minimale sur les symétries.</summary>
        public float AngularErrorTo(Quaternion target, IList<Quaternion> symmetries = null)
        {
            Quaternion r = Root.rotation;
            float best = Quaternion.Angle(r, target);
            if (symmetries != null)
            {
                for (int i = 0; i < symmetries.Count; i++)
                {
                    float e = Quaternion.Angle(r * symmetries[i], target);
                    if (e < best) best = e;
                }
            }
            return best;
        }

        // --------------------------------------------------------------- proximité
        /// <summary>Distance (m) entre un point et la surface de la pièce (0 si à l'intérieur).</summary>
        public float DistanceTo(Vector3 worldPoint)
        {
            float best = float.MaxValue;
            bool any = false;
            foreach (var c in grabColliders)
            {
                if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;
                any = true;
                Vector3 closest = SupportsClosestPoint(c) ? c.ClosestPoint(worldPoint) : c.bounds.ClosestPoint(worldPoint);
                float d = Vector3.Distance(closest, worldPoint);
                if (d < best) best = d;
            }
            if (!any) best = Mathf.Max(0f, Vector3.Distance(Root.position, worldPoint) - fallbackRadius);
            return best;
        }

        private static bool SupportsClosestPoint(Collider c)
        {
            if (c is BoxCollider || c is SphereCollider || c is CapsuleCollider) return true;
            if (c is MeshCollider mc) return mc.convex;
            return false;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.6f, 0f, 0.6f);
            Gizmos.DrawWireSphere(Root.position, fallbackRadius);
        }
    }
}
