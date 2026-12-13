using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;

namespace CEIM
{
    /// <summary>
    /// Place la station dans la vraie pièce (écran de préparation, bouton « Placer la station ici »).
    /// L'expérimentateur se tient sur la marque au sol et regarde vers l'endroit voulu pour la station :
    /// le XR Origin est déplacé et tourné pour que la tête devienne le point de départ (0, 0), face à +Z.
    /// La station (45 cm devant) et la zone de marche (centrée sur la station) suivent.
    /// Le placement est mémorisé sur l'appareil (PlayerPrefs) et réappliqué au lancement suivant :
    /// il dépend de la zone de jeu Meta, à refaire si elle est redessinée. L'état est affiché dans la fenêtre.
    /// </summary>
    public class StationPlacement : MonoBehaviour
    {
        [Tooltip("XR Origin du rig (objet racine 'Complete XR Origin Set Up Hands Variant').")]
        [SerializeField] private XROrigin xrOrigin;

        [Tooltip("Texte de l'écran de préparation qui indique si un placement est mémorisé.")]
        [SerializeField] private TMP_Text statusText;

        private const string KeyX = "CEIM.Placement.X";
        private const string KeyZ = "CEIM.Placement.Z";
        private const string KeyYaw = "CEIM.Placement.Yaw";

        private void Awake()
        {
            if (xrOrigin == null) Fail("Xr Origin");
            else if (xrOrigin.Camera == null) Fail("Camera (du XR Origin)");
            else if (statusText == null) Fail("Status Text");
        }

        private void Fail(string field)
        {
            Debug.LogError($"[{name}] StationPlacement : le champ '{field}' n'est pas assigné dans l'Inspector.", this);
            enabled = false;
        }

        private void Start()
        {
            if (!enabled) return;
            if (PlayerPrefs.HasKey(KeyYaw))
            {
                Transform o = xrOrigin.transform;
                o.SetPositionAndRotation(
                    new Vector3(PlayerPrefs.GetFloat(KeyX), o.position.y, PlayerPrefs.GetFloat(KeyZ)),
                    Quaternion.Euler(0f, PlayerPrefs.GetFloat(KeyYaw), 0f));
                statusText.text = "Station : placement mémorisé";
                Debug.Log($"[{name}] Placement mémorisé réappliqué.", this);
            }
            else
            {
                statusText.text = "Station : pas encore placée";
            }
        }

        /// <summary>Appelé par l'OnClick du bouton « Placer la station ici ».</summary>
        public void PlaceHere()
        {
            if (!enabled) return;
            Transform head = xrOrigin.Camera.transform;

            // 1. Tourner le rig pour que le regard (à l'horizontale) pointe vers +Z, direction de la station.
            xrOrigin.MatchOriginUpCameraForward(Vector3.up, Vector3.forward);
            // 2. Déplacer le rig pour que la tête soit au-dessus du point de départ (0, 0), hauteur inchangée.
            xrOrigin.MoveCameraToWorldLocation(new Vector3(0f, head.position.y, 0f));

            Transform o = xrOrigin.transform;
            PlayerPrefs.SetFloat(KeyX, o.position.x);
            PlayerPrefs.SetFloat(KeyZ, o.position.z);
            PlayerPrefs.SetFloat(KeyYaw, o.eulerAngles.y);
            PlayerPrefs.Save();

            statusText.text = "Station : placée ici (mémorisé)";
            Debug.Log($"[{name}] Station placée : origine du rig en ({o.position.x:0.00}; {o.position.z:0.00}), " +
                      $"rotation {o.eulerAngles.y:0}°.", this);
        }
    }
}
