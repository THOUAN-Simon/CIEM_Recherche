using System.Globalization;
using TMPro;
using UnityEngine;

namespace CEIM
{
    /// <summary>
    /// Écran de préparation de l'expérimentateur (fenêtre flottante, avant de donner le casque) :
    /// numéro de participant (P01…), ordre des techniques et dimensions de la zone de marche.
    /// Les valeurs de départ viennent d'ExperimentSettings et de WalkZone (Inspector) ; rien n'est sauvegardé.
    /// Boutons d'interface classiques, visés au rayon de la manette et validés à la gâchette : leur OnClick
    /// (dans l'Inspector) appelle Minus, Plus, ToggleOrder, WidthMinus, WidthPlus, DepthMinus, DepthPlus ou Validate.
    /// Pendant la préparation, les murs de sécurité sont entièrement visibles.
    /// Les rayons des manettes ne sont actifs que pendant la préparation.
    /// Après « Valider », la fenêtre se masque et l'expérience démarre. Aucune donnée nominative.
    /// Ordre : proposé selon le numéro (ExperimentSettings.DefaultOrderFor : parité de P si 'Order By Parity'),
    /// recalculé quand le numéro change ; le bouton d'ordre impose l'autre ordre, signalé « (hors parité) ».
    /// Boucle de fin : quand ExperimentManager revient à l'état Preparation, la fenêtre réapparaît avec
    /// le participant suivant et l'ordre qui correspond à son numéro ; la zone de marche reste celle qui a été réglée.
    /// </summary>
    public class SetupPanel : MonoBehaviour
    {
        [SerializeField] private ExperimentManager manager;
        [SerializeField] private ExperimentSettings settings;
        [SerializeField] private WalkZone walkZone;
        [SerializeField] private SafetyWalls safetyWalls;

        [Header("Textes")]
        [SerializeField] private TMP_Text participantText;
        [Tooltip("Libellé du bouton d'ordre : affiche l'ordre choisi.")]
        [SerializeField] private TMP_Text orderText;
        [Tooltip("Affiche les dimensions de la zone de marche.")]
        [SerializeField] private TMP_Text zoneText;

        [Tooltip("Rayons des manettes (Left/Right NearFarInteractor du rig), désactivés dans la scène : " +
                 "activés pendant la préparation, désactivés après Valider.")]
        [SerializeField] private GameObject[] rays;

        private const int MaxParticipant = 99;
        private const float ZoneStep = 0.1f;
        private const float MaxZoneSize = 10f;
        private int participant;
        private TechniqueOrder order;

        private void Awake()
        {
            if (manager == null) Fail("Manager");
            else if (settings == null) Fail("Settings");
            else if (participantText == null) Fail("Participant Text");
            else if (orderText == null) Fail("Order Text");
            else if (walkZone == null) Fail("Walk Zone");
            else if (safetyWalls == null) Fail("Safety Walls");
            else if (zoneText == null) Fail("Zone Text");
            else if (rays == null || rays.Length == 0) Fail("Rays");
            else foreach (var r in rays) if (r == null) { Fail("Rays (élément vide)"); break; }

            // Abonnement dans Awake : la fenêtre est masquée pendant la passation, mais doit entendre le retour à la préparation.
            if (enabled) manager.StateChanged += OnStateChanged;
        }

        private void OnDestroy()
        {
            if (manager != null) manager.StateChanged -= OnStateChanged;
        }

        // Boucle de fin : retour à la préparation pour le participant suivant (pas au lancement, la fenêtre est déjà visible).
        private void OnStateChanged(ExperimentManager.ExperimentState s)
        {
            if (s != ExperimentManager.ExperimentState.Preparation || gameObject.activeSelf) return;
            participant = Mathf.Min(MaxParticipant, participant + 1);
            order = settings.DefaultOrderFor(participant);
            gameObject.SetActive(true);
            SetRays(true);
            safetyWalls.ShowAll = true;
            Refresh();
            Debug.Log($"[{name}] Retour à la préparation : participant P{participant:00}, ordre {order}.", this);
        }

        private void Fail(string field)
        {
            Debug.LogError($"[{name}] SetupPanel : le champ '{field}' n'est pas assigné dans l'Inspector.", this);
            enabled = false;
        }

        private void Start()
        {
            if (!enabled) return;
            participant = settings.DefaultParticipant;
            order = settings.DefaultOrderFor(participant);
            SetRays(true);
            safetyWalls.ShowAll = true;
            Refresh();
        }

        public void Minus() => SetParticipant(Mathf.Max(1, participant - 1));

        public void Plus() => SetParticipant(Mathf.Min(MaxParticipant, participant + 1));

        // Changer de numéro repropose l'ordre qui lui correspond.
        private void SetParticipant(int p)
        {
            participant = p;
            order = settings.DefaultOrderFor(participant);
            Refresh();
        }

        public void ToggleOrder()
        {
            order = order == TechniqueOrder.MM_puis_MH ? TechniqueOrder.MH_puis_MM : TechniqueOrder.MM_puis_MH;
            Refresh();
        }

        public void WidthMinus() => ResizeZone(-ZoneStep, 0f);
        public void WidthPlus() => ResizeZone(ZoneStep, 0f);
        public void DepthMinus() => ResizeZone(0f, -ZoneStep);
        public void DepthPlus() => ResizeZone(0f, ZoneStep);

        private void ResizeZone(float dWidth, float dDepth)
        {
            // Arrondi au décimètre pour éviter les erreurs d'accumulation (2,0000001 m).
            float w = Mathf.Clamp(Mathf.Round((walkZone.Width + dWidth) * 10f) / 10f, WalkZone.MinSize, MaxZoneSize);
            float d = Mathf.Clamp(Mathf.Round((walkZone.Depth + dDepth) * 10f) / 10f, WalkZone.MinSize, MaxZoneSize);
            walkZone.SetSize(w, d);
            Refresh();
        }

        public void Validate()
        {
            if (!enabled) return;
            SetRays(false);
            safetyWalls.ShowAll = false;
            Debug.Log($"[{name}] Zone de marche : {walkZone.Width:0.0} × {walkZone.Depth:0.0} m.", this);
            manager.ValidateSetup(participant, order);
            gameObject.SetActive(false);
        }

        private void SetRays(bool active)
        {
            foreach (var r in rays) r.SetActive(active);
        }

        // Virgule décimale, quelle que soit la langue du casque.
        private static string Metres(float v) => v.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',');

        private void Refresh()
        {
            participantText.text = $"Participant P{participant:00}";
            orderText.text = order == TechniqueOrder.MM_puis_MH ? "Ordre : MM puis MH" : "Ordre : MH puis MM";
            if (settings.OrderByParity && order != settings.DefaultOrderFor(participant)) orderText.text += " (hors parité)";
            zoneText.text = $"Zone : {Metres(walkZone.Width)} × {Metres(walkZone.Depth)} m (largeur × profondeur)";
        }
    }
}
