// =====================================================================================
//  SceneQuery — recherche d'objets compatible avec toutes les versions d'Unity 6.
//  (Unity 6.5+ a rendu obsolètes FindFirstObjectByType et FindObjectsSortMode :
//   erreurs de compilation. Ce helper choisit la bonne API selon la version.)
// =====================================================================================
using UnityEngine;

namespace RotationExperiment
{
    public static class SceneQuery
    {
        /// <summary>Un objet du type demandé (n'importe lequel), ou null.</summary>
        public static T FindAny<T>() where T : Object
        {
            return Object.FindAnyObjectByType<T>();
        }

        /// <summary>Tous les objets du type demandé, inactifs compris.</summary>
        public static T[] FindAll<T>() where T : Object
        {
#if UNITY_6000_5_OR_NEWER
            // Surcharge sans tri (documentée pour 6.5+) ; les anciennes surcharges y sont des erreurs.
            var found = Object.FindObjectsByType(typeof(T), FindObjectsInactive.Include);
            var result = new T[found.Length];
            for (int i = 0; i < found.Length; i++) result[i] = (T)found[i];
            return result;
#else
            return Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#endif
        }
    }
}
