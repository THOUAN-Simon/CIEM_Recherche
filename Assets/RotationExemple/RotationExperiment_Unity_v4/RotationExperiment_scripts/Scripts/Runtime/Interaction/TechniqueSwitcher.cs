// =====================================================================================
//  TechniqueSwitcher — active ce qui correspond à la technique du bloc en cours.
//  * Active/désactive des GameObjects et composants par technique (rig manettes, rig mains,
//    interactors du toolkit, visuels…).
//  * Active automatiquement les RotationGrabber de la bonne technique uniquement :
//    le participant ne peut PAS utiliser l'autre technique par erreur.
//  * Fournit les Transforms gauche/droite enregistrés dans la cinématique.
// =====================================================================================
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace RotationExperiment
{
    [Serializable]
    public class TechniqueProfile
    {
        [Tooltip("GameObjects actifs UNIQUEMENT pendant cette technique (ex : modèles de manettes, mains, interactors).")]
        public List<GameObject> objectsActiveOnlyForThis = new List<GameObject>();

        [Tooltip("Composants activés UNIQUEMENT pendant cette technique (ex : XRDirectInteractor, HandGrabInteractor…).")]
        public List<Behaviour> componentsEnabledOnlyForThis = new List<Behaviour>();

        [Tooltip("Transform enregistré comme 'gauche' dans la cinématique (manette G ou poignet G).")]
        public Transform leftAnchor;

        [Tooltip("Transform enregistré comme 'droite' dans la cinématique (manette D ou poignet D).")]
        public Transform rightAnchor;

        public UnityEvent onActivated;
        public UnityEvent onDeactivated;
    }

    public class TechniqueSwitcher : MonoBehaviour
    {
        public TechniqueProfile controller = new TechniqueProfile();
        public TechniqueProfile hand = new TechniqueProfile();

        [Tooltip("Active/désactive automatiquement tous les RotationGrabber de la scène selon leur technique.")]
        public bool autoToggleRotationGrabbers = true;

        [Tooltip("Active/désactive automatiquement les ControllerValidationInput (seulement en bloc Manette).")]
        public bool autoToggleControllerValidation = true;

        [Tooltip("Pendant l'état 'Setup' (avant le 1er bloc), activer les deux techniques ? (pratique pour tester)")]
        public bool bothActiveDuringSetup = false;

        public Technique? Current { get; private set; }

        public TechniqueProfile Profile(Technique t) => t == Technique.Controller ? controller : hand;

        public void Apply(Technique t)
        {
            var off = Profile(t == Technique.Controller ? Technique.Hand : Technique.Controller);
            var on = Profile(t);
            bool changed = Current != t;
            SetProfile(off, false);
            SetProfile(on, true);

            if (autoToggleRotationGrabbers)
                foreach (var g in SceneQuery.FindAll<RotationGrabber>())
                    g.enabled = g.technique == t;

            if (autoToggleControllerValidation)
                foreach (var v in SceneQuery.FindAll<ControllerValidationInput>())
                    v.enabled = t == Technique.Controller;

            Current = t;
            if (changed)
            {
                off.onDeactivated?.Invoke();
                on.onActivated?.Invoke();
            }
        }

        public void ApplyBoth()
        {
            SetProfile(controller, true);
            SetProfile(hand, true);
            if (autoToggleRotationGrabbers)
                foreach (var g in SceneQuery.FindAll<RotationGrabber>())
                    g.enabled = true;
            Current = null;
        }

        private static void SetProfile(TechniqueProfile p, bool active)
        {
            foreach (var go in p.objectsActiveOnlyForThis) if (go != null) go.SetActive(active);
            foreach (var b in p.componentsEnabledOnlyForThis) if (b != null) b.enabled = active;
        }

        /// <summary>Vrai si l'entrée attendue est détectée (manettes allumées et suivies / sinon on suppose les mains).</summary>
        public static bool ControllersDetected()
        {
            return XRControllerInput.IsControllerConnected(HandSide.Left) || XRControllerInput.IsControllerConnected(HandSide.Right);
        }
    }
}
