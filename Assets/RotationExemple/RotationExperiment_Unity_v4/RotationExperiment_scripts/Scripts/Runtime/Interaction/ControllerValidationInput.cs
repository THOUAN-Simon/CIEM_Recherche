// =====================================================================================
//  ControllerValidationInput — valider l'essai avec un bouton de manette (A/X par défaut).
//  Actif uniquement pendant le bloc Manette (désactivé automatiquement pendant le bloc
//  Main virtuelle par le TechniqueSwitcher). Pour la main virtuelle : utiliser un PokeButton.
// =====================================================================================
using UnityEngine;

namespace RotationExperiment
{
    public class ControllerValidationInput : MonoBehaviour
    {
        public ExperimentManager manager;

        [Tooltip("Bouton de validation.")]
        public ControllerButton button = ControllerButton.Primary;

        public bool leftController = true;
        public bool rightController = true;

        [Tooltip("N'agir que pendant le bloc Manette (recommandé).")]
        public bool onlyDuringControllerBlock = true;

        private bool _wasLeft, _wasRight;

        private void Awake()
        {
            if (manager == null) manager = SceneQuery.FindAny<ExperimentManager>();
        }

        private void Update()
        {
            if (manager == null) return;
            bool l = leftController && XRControllerInput.ReadValue(HandSide.Left, button) > 0.5f;
            bool r = rightController && XRControllerInput.ReadValue(HandSide.Right, button) > 0.5f;
            bool pressedNow = (l && !_wasLeft) || (r && !_wasRight);
            _wasLeft = l;
            _wasRight = r;

            if (!pressedNow) return;
            if (onlyDuringControllerBlock && manager.CurrentTechnique != Technique.Controller) return;
            manager.RequestValidation(ValidationSource.ControllerButton);
        }
    }
}
