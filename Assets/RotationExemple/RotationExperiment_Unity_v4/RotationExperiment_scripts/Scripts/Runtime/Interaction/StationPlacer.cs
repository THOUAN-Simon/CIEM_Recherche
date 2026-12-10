// =====================================================================================
//  StationPlacer — replace la "station" (pièce + fantôme + zone de validation) devant
//  le participant, à une hauteur adaptée à sa taille. Optionnel.
//  Déclenché par : touche C (ExperimenterControls), ExperimentManager.placeStationAtBlockStart,
//  ou un appel à Place().
// =====================================================================================
using UnityEngine;

namespace RotationExperiment
{
    public class StationPlacer : MonoBehaviour
    {
        [Tooltip("Racine de la station à déplacer (parent de la pièce, du fantôme et de la zone).")]
        public Transform stationRoot;

        [Tooltip("Tête du participant. Vide = Camera.main.")]
        public Transform head;

        [Tooltip("Distance horizontale devant la tête (m).")]
        [Range(0.2f, 1.2f)] public float distance = 0.45f;

        [Tooltip("Décalage vertical par rapport aux yeux (m). Négatif = plus bas (hauteur de poitrine ≈ -0.35).")]
        [Range(-0.8f, 0.3f)] public float heightOffset = -0.35f;

        [Tooltip("Tourner la station pour qu'elle fasse face au participant (rotation autour de Y uniquement). " +
                 "Les axes des essais suivent alors la station (ils sont exprimés dans le repère du parent de la pièce).")]
        public bool faceUser = true;

        public void Place()
        {
            var h = head != null ? head : (Camera.main != null ? Camera.main.transform : null);
            if (h == null || stationRoot == null) { Debug.LogWarning("[RotationExperiment] StationPlacer : tête ou station manquante."); return; }

            Vector3 fwd = h.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();

            stationRoot.position = h.position + fwd * distance + Vector3.up * heightOffset;
            if (faceUser) stationRoot.rotation = Quaternion.LookRotation(fwd, Vector3.up);

            foreach (var p in stationRoot.GetComponentsInChildren<ManipulatedPiece>(true)) p.RefreshLockedPosition();
        }
    }
}
