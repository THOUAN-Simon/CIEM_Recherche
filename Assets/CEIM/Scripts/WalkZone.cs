using UnityEngine;

namespace CEIM
{
    /// <summary>
    /// Zone de marche autorisée : rectangle au sol centré sur la Station (axes du monde).
    /// Place et dimensionne les quatre murs (Quads enfants de 'ZoneMarche') et le tracé au sol (LineRenderer).
    /// Les dimensions par défaut viennent de l'Inspector ; SetSize permet de les changer pendant l'exécution
    /// (écran de préparation, étape 2 bis-c). Rien n'est sauvegardé.
    /// </summary>
    public class WalkZone : MonoBehaviour
    {
        [Tooltip("Centre de la zone (seules ses coordonnées X et Z comptent).")]
        [SerializeField] private Transform station;

        [Header("Dimensions (mètres)")]
        [Tooltip("Selon l'axe X (gauche-droite).")]
        [SerializeField, Min(MinSize)] private float width = 2f;
        [Tooltip("Selon l'axe Z (avant-arrière).")]
        [SerializeField, Min(MinSize)] private float depth = 2f;
        [SerializeField, Min(0.5f)] private float wallHeight = 2.2f;

        [Header("Murs (Quads)")]
        [SerializeField] private Transform wallFront;
        [SerializeField] private Transform wallBack;
        [SerializeField] private Transform wallLeft;
        [SerializeField] private Transform wallRight;
        [Tooltip("Côté, en mètres, d'une répétition de la texture de grille sur les murs (la grille ne s'étire pas).")]
        [SerializeField, Min(0.1f)] private float gridTextureSize = 1f;

        [Header("Tracé au sol")]
        [SerializeField] private LineRenderer floorLine;
        [Tooltip("Hauteur du tracé au-dessus du sol, pour éviter qu'il clignote avec le sol.")]
        [SerializeField] private float floorLineHeight = 0.005f;

        public const float MinSize = 1f;
        public float Width => width;
        public float Depth => depth;

        private bool ready;

        private void Awake()
        {
            if (station == null) Fail("Station");
            else if (wallFront == null) Fail("Wall Front");
            else if (wallBack == null) Fail("Wall Back");
            else if (wallLeft == null) Fail("Wall Left");
            else if (wallRight == null) Fail("Wall Right");
            else if (floorLine == null) Fail("Floor Line");
            else ready = true;
        }

        private void Fail(string field)
        {
            Debug.LogError($"[{name}] WalkZone : le champ '{field}' n'est pas assigné dans l'Inspector.", this);
            enabled = false;
        }

        private void Start() => Apply();

        // En Play Mode, un changement dans l'Inspector est appliqué tout de suite (rien n'est modifié hors Play Mode).
        private void OnValidate()
        {
            if (Application.isPlaying && ready) Apply();
        }

        public void SetSize(float newWidth, float newDepth)
        {
            width = Mathf.Max(MinSize, newWidth);
            depth = Mathf.Max(MinSize, newDepth);
            Apply();
        }

        private void Apply()
        {
            if (!ready) return;

            Vector3 c = new Vector3(station.position.x, 0f, station.position.z);
            float hw = width / 2f, hd = depth / 2f, y = wallHeight / 2f;

            // Un Quad mesure 1 × 1 : l'échelle X donne la longueur du mur, l'échelle Y sa hauteur.
            Place(wallFront, c + new Vector3(0f, y, hd), 0f, width);
            Place(wallBack, c + new Vector3(0f, y, -hd), 180f, width);
            Place(wallLeft, c + new Vector3(-hw, y, 0f), -90f, depth);
            Place(wallRight, c + new Vector3(hw, y, 0f), 90f, depth);

            float h = floorLineHeight;
            floorLine.loop = true;
            floorLine.useWorldSpace = true;
            floorLine.positionCount = 4;
            floorLine.SetPosition(0, c + new Vector3(-hw, h, -hd));
            floorLine.SetPosition(1, c + new Vector3(-hw, h, hd));
            floorLine.SetPosition(2, c + new Vector3(hw, h, hd));
            floorLine.SetPosition(3, c + new Vector3(hw, h, -hd));
        }

        private void Place(Transform wall, Vector3 position, float yaw, float length)
        {
            wall.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            wall.localScale = new Vector3(length, wallHeight, 1f);

            // Répétition de la texture selon la taille du mur (propriété _BaseMap_ST des shaders URP).
            var r = wall.GetComponent<Renderer>();
            if (r == null) { Debug.LogError($"[{name}] WalkZone : '{wall.name}' n'a pas de Mesh Renderer.", this); return; }
            if (block == null) block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetVector(BaseMapST, new Vector4(length / gridTextureSize, wallHeight / gridTextureSize, 0f, 0f));
            r.SetPropertyBlock(block);
        }

        private static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");
        private MaterialPropertyBlock block;
    }
}
