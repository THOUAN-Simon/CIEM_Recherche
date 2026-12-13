using UnityEngine;

namespace CEIM
{
    /// <summary>
    /// Murs de sécurité : chaque mur devient visible quand la tête, une main ou une manette s'en approche.
    /// Invisible au-delà de 'showDistance', alpha maximal (celui du matériau) à 'fullDistance' ou au-delà du mur.
    /// Seuls les points actifs dans la Hierarchy comptent : en MM les os des mains sont inactifs, en MH les manettes.
    /// Le mur est traité comme un plan (sa face visible regarde l'intérieur de la zone, voir WalkZone).
    /// </summary>
    public class SafetyWalls : MonoBehaviour
    {
        [Tooltip("Les quatre murs (Mesh Renderer des Quads de ZoneMarche).")]
        [SerializeField] private Renderer[] walls;

        [Tooltip("Points suivis : Main Camera, Left/Right Controller, bouts des index (L_IndexTip, R_IndexTip).")]
        [SerializeField] private Transform[] trackedPoints;

        [Header("Distances au mur (mètres)")]
        [Tooltip("Au-delà, le mur est invisible.")]
        [SerializeField, Min(0.05f)] private float showDistance = 0.4f;
        [Tooltip("En deçà, le mur est à son alpha maximal.")]
        [SerializeField, Min(0f)] private float fullDistance = 0.1f;

        /// <summary>Vrai pendant la préparation : les murs sont entièrement visibles pour régler la zone (SetupPanel).</summary>
        public bool ShowAll { get; set; }

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock block;
        private Color[] baseColors;

        private void Awake()
        {
            if (walls == null || walls.Length == 0) { Fail("Walls"); return; }
            if (trackedPoints == null || trackedPoints.Length == 0) { Fail("Tracked Points"); return; }
            foreach (var w in walls) if (w == null) { Fail("Walls (élément vide)"); return; }
            foreach (var p in trackedPoints) if (p == null) { Fail("Tracked Points (élément vide)"); return; }
            if (fullDistance >= showDistance)
                Debug.LogWarning($"[{name}] SafetyWalls : 'Full Distance' doit être plus petite que 'Show Distance'.", this);

            block = new MaterialPropertyBlock();
            baseColors = new Color[walls.Length];
            for (int i = 0; i < walls.Length; i++) baseColors[i] = walls[i].sharedMaterial.GetColor(BaseColor);
        }

        private void Fail(string field)
        {
            Debug.LogError($"[{name}] SafetyWalls : le champ '{field}' n'est pas assigné dans l'Inspector.", this);
            enabled = false;
        }

        private void LateUpdate()
        {
            for (int i = 0; i < walls.Length; i++)
            {
                float t = ShowAll ? 1f
                    : Mathf.InverseLerp(showDistance, fullDistance, ClosestDistance(walls[i].transform)); // 0 loin, 1 tout près
                SetAlpha(i, baseColors[i].a * t);
            }
        }

        /// <summary>Plus petite distance (signée) entre un point suivi actif et le plan du mur ; négative au-delà du mur.</summary>
        private float ClosestDistance(Transform wall)
        {
            Vector3 inward = -wall.forward; // la face visible d'un Quad regarde vers -Z local
            float min = float.MaxValue;
            foreach (var p in trackedPoints)
            {
                if (!p.gameObject.activeInHierarchy) continue;
                float d = Vector3.Dot(p.position - wall.position, inward);
                if (d < min) min = d;
            }
            return min;
        }

        private void SetAlpha(int i, float alpha)
        {
            Color c = baseColors[i];
            c.a = alpha;
            walls[i].GetPropertyBlock(block);
            block.SetColor(BaseColor, c);
            walls[i].SetPropertyBlock(block);
            walls[i].enabled = alpha > 0.001f; // mur invisible : rien à dessiner
        }
    }
}
