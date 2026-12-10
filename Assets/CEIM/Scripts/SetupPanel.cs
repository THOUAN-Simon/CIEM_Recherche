using TMPro;
using UnityEngine;

namespace CEIM
{
    /// <summary>
    /// Écran de préparation de l'expérimentateur (fenêtre flottante, avant de donner le casque) :
    /// numéro de participant (P01…) et ordre des techniques. Les valeurs de départ viennent d'ExperimentSettings.
    /// Boutons d'interface classiques, visés au rayon de la manette et validés à la gâchette :
    /// leur OnClick (dans l'Inspector) appelle Minus, Plus, ToggleOrder ou Validate.
    /// Les rayons des manettes ne sont actifs que pendant la préparation.
    /// Après « Valider », la fenêtre se masque et l'expérience démarre. Aucune donnée nominative.
    /// </summary>
    public class SetupPanel : MonoBehaviour
    {
        [SerializeField] private ExperimentManager manager;
        [SerializeField] private ExperimentSettings settings;

        [Header("Textes")]
        [SerializeField] private TMP_Text participantText;
        [Tooltip("Libellé du bouton d'ordre : affiche l'ordre choisi.")]
        [SerializeField] private TMP_Text orderText;

        [Tooltip("Rayons des manettes (Left/Right NearFarInteractor du rig), désactivés dans la scène : " +
                 "activés pendant la préparation, désactivés après Valider.")]
        [SerializeField] private GameObject[] rays;

        private const int MaxParticipant = 99;
        private int participant;
        private TechniqueOrder order;

        private void Awake()
        {
            if (manager == null) Fail("Manager");
            else if (settings == null) Fail("Settings");
            else if (participantText == null) Fail("Participant Text");
            else if (orderText == null) Fail("Order Text");
            else if (rays == null || rays.Length == 0) Fail("Rays");
            else foreach (var r in rays) if (r == null) { Fail("Rays (élément vide)"); break; }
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
            order = settings.DefaultOrder;
            SetRays(true);
            Refresh();
        }

        public void Minus() { participant = Mathf.Max(1, participant - 1); Refresh(); }

        public void Plus() { participant = Mathf.Min(MaxParticipant, participant + 1); Refresh(); }

        public void ToggleOrder()
        {
            order = order == TechniqueOrder.MM_puis_MH ? TechniqueOrder.MH_puis_MM : TechniqueOrder.MM_puis_MH;
            Refresh();
        }

        public void Validate()
        {
            if (!enabled) return;
            SetRays(false);
            manager.ValidateSetup(participant, order);
            gameObject.SetActive(false);
        }

        private void SetRays(bool active)
        {
            foreach (var r in rays) r.SetActive(active);
        }

        private void Refresh()
        {
            participantText.text = $"Participant P{participant:00}";
            orderText.text = order == TechniqueOrder.MM_puis_MH ? "Ordre : MM puis MH" : "Ordre : MH puis MM";
        }
    }
}
