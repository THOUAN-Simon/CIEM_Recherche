using System;
using UnityEngine;

namespace CEIM
{
    /// <summary>
    /// Zone que l'on touche avec la manette ou le bout de l'index (ex. boutons Continuer et Valider).
    /// Pas de physique : on mesure la distance entre chaque « toucheur » assigné et le collider de la zone.
    /// Un toucheur inactif (ex. main cachée quand on tient les manettes) est ignoré.
    /// L'événement Touched est déclenché au début d'un contact (garder le doigt dessus ne le répète pas).
    /// </summary>
    public class TouchZone : MonoBehaviour
    {
        [Tooltip("Collider de la zone (Sphere, Box, Capsule ou Mesh convexe).")]
        [SerializeField] private Collider zone;

        [Tooltip("Points qui peuvent toucher la zone : Left Controller, Right Controller, L_IndexTip, R_IndexTip.")]
        [SerializeField] private Transform[] touchers;

        [Tooltip("Distance (m) à la surface en dessous de laquelle la zone est touchée.")]
        [SerializeField, Range(0f, 0.05f)] private float touchDistance = 0.01f;

        [Header("État (lecture seule, pour le débogage)")]
        [SerializeField] private bool touched;

        public bool IsTouched => touched;

        /// <summary>Début d'un contact.</summary>
        public event Action Touched;

        private void Awake()
        {
            if (zone == null) Fail("Zone");
            else if (touchers == null || touchers.Length == 0) Fail("Touchers");
            else foreach (var t in touchers) if (t == null) { Fail("Touchers (élément vide)"); break; }
        }

        private void Fail(string field)
        {
            Debug.LogError($"[{name}] TouchZone : le champ '{field}' n'est pas assigné dans l'Inspector.", this);
            enabled = false;
        }

        private void OnDisable() => touched = false;

        private void LateUpdate()
        {
            bool wasTouched = touched;
            touched = false;
            foreach (var t in touchers)
            {
                if (!t.gameObject.activeInHierarchy) continue;
                Vector3 p = t.position;
                if (Vector3.Distance(zone.ClosestPoint(p), p) <= touchDistance) { touched = true; break; }
            }
            if (touched && !wasTouched) Touched?.Invoke();
        }
    }
}
