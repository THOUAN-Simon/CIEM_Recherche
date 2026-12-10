using System;
using UnityEngine;

namespace CEIM
{
    /// <summary>
    /// La pièce que la personne fait tourner. À placer sur l'objet 'Piece' (le pivot = centre de rotation).
    /// - Une seule main ou manette à la fois peut la tenir.
    /// - Seule son orientation est modifiée (jamais sa position).
    /// - Donne la distance d'un point à sa surface, pour savoir si on est assez près pour saisir.
    /// - Compte les saisies (pour les reprises / clutch) et signale chaque saisie et chaque relâchement.
    /// </summary>
    public class ManipulatedPiece : MonoBehaviour
    {
        [Tooltip("Colliders de la pièce (Corps, Ergot). Box, Sphere, Capsule ou Mesh convexe uniquement.")]
        [SerializeField] private Collider[] grabColliders;

        [Header("État (lecture seule, pour le débogage)")]
        [SerializeField] private RotationGrabber currentGrabber;
        [SerializeField] private int grabCount;

        public RotationGrabber CurrentGrabber => currentGrabber;

        /// <summary>Nombre de saisies depuis la dernière remise à zéro (début d'essai).</summary>
        public int GrabCount => grabCount;

        /// <summary>Appelé à chaque saisie (par la manette ou la main indiquée).</summary>
        public event Action<RotationGrabber> Taken;

        /// <summary>Appelé à chaque relâchement.</summary>
        public event Action<RotationGrabber> Given;

        public void ResetGrabCount() => grabCount = 0;

        public Quaternion Rotation
        {
            get => transform.rotation;
            set => transform.rotation = value;
        }

        private void Awake()
        {
            if (grabColliders == null || grabColliders.Length == 0)
            {
                Debug.LogError($"[{name}] ManipulatedPiece : la liste 'Grab Colliders' est vide dans l'Inspector.", this);
                enabled = false;
                return;
            }
            foreach (var c in grabColliders)
            {
                if (c == null)
                {
                    Debug.LogError($"[{name}] ManipulatedPiece : un élément de 'Grab Colliders' est vide.", this);
                    enabled = false;
                    return;
                }
                if (c is MeshCollider mc && !mc.convex)
                {
                    Debug.LogError($"[{name}] ManipulatedPiece : le Mesh Collider de '{c.name}' doit être 'Convex'.", this);
                    enabled = false;
                    return;
                }
            }
        }

        /// <summary>Distance (m) entre un point et la surface la plus proche de la pièce (0 si à l'intérieur).</summary>
        public float DistanceTo(Vector3 worldPoint)
        {
            float best = float.MaxValue;
            foreach (var c in grabColliders)
            {
                if (!c.enabled || !c.gameObject.activeInHierarchy) continue;
                float d = Vector3.Distance(c.ClosestPoint(worldPoint), worldPoint);
                if (d < best) best = d;
            }
            return best;
        }

        /// <summary>Un grabber demande à tenir la pièce. Refusé si elle est déjà tenue ou si la pièce est désactivée.</summary>
        public bool TryTake(RotationGrabber grabber)
        {
            if (!enabled || currentGrabber != null) return false;
            currentGrabber = grabber;
            grabCount++;
            Taken?.Invoke(grabber);
            return true;
        }

        /// <summary>Oblige la manette ou la main qui tient la pièce à la lâcher (fin du temps limité).</summary>
        public void ForceRelease()
        {
            if (currentGrabber != null) currentGrabber.ForceRelease();
        }

        /// <summary>Le grabber qui tenait la pièce la relâche.</summary>
        public void Give(RotationGrabber grabber)
        {
            if (currentGrabber != grabber) return;
            currentGrabber = null;
            Given?.Invoke(grabber);
        }
    }
}
