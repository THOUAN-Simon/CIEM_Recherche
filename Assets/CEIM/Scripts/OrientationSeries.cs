using UnityEngine;

namespace CEIM
{
    /// <summary>
    /// Calcul des orientations de départ (aucun objet de scène, aucun état).
    /// - L'axe de l'essai i dépend seulement de (graine, technique, série, i) :
    ///   changer le nombre d'essais ne modifie pas les premiers tirages,
    ///   et la série ne dépend ni du participant ni de l'ordre de passage.
    /// - MM et MH ont les mêmes angles (lus dans ExperimentSettings) mais des axes différents.
    /// - Le hachage est écrit ici (pas System.Random) pour donner le même résultat dans l'éditeur et sur le casque.
    /// </summary>
    public static class OrientationSeries
    {
        /// <summary>Axe unitaire, réparti uniformément sur la sphère.</summary>
        public static Vector3 Axis(int seed, Technique technique, TrialSeries series, int index)
        {
            uint h = Hash((uint)seed, (uint)technique, (uint)series, (uint)index);
            float u = (Hash(h, 1u, 0u, 0u) & 0xFFFFFF) / (float)0x1000000; // [0, 1[
            float v = (Hash(h, 2u, 0u, 0u) & 0xFFFFFF) / (float)0x1000000;

            float z = 2f * u - 1f;
            float r = Mathf.Sqrt(1f - z * z);
            float phi = 2f * Mathf.PI * v;
            return new Vector3(r * Mathf.Cos(phi), r * Mathf.Sin(phi), z);
        }

        /// <summary>
        /// Orientation de départ de la pièce : la cible tournée de 'angleDeg' autour de 'axis'.
        /// L'écart Quaternion.Angle(départ, cible) vaut alors exactement angleDeg.
        /// </summary>
        public static Quaternion StartRotation(Quaternion target, float angleDeg, Vector3 axis) =>
            Quaternion.AngleAxis(angleDeg, axis) * target;

        /// <summary>
        /// Orientation du fantôme (la cible) à l'essai 'index' d'une série, quand le fantôme est enchaîné :
        /// essai 0 = 'baseRotation' ; essai k = orientation de départ de la pièce à l'essai k - 1.
        /// Recalculée depuis le début de la série : ne dépend que de (base, graine, technique, série, index).
        /// </summary>
        public static Quaternion GhostRotation(Quaternion baseRotation, ExperimentSettings settings,
                                               Technique technique, TrialSeries series, int index)
        {
            Quaternion ghost = baseRotation;
            for (int k = 0; k < index; k++)
                ghost = StartRotation(ghost, settings.Angle(series, k), Axis(settings.Seed, technique, series, k));
            return ghost;
        }

        // Mélange d'entiers (variante de « murmur3 finalizer »), déterministe sur toutes les plateformes.
        private static uint Hash(uint a, uint b, uint c, uint d)
        {
            uint h = 0x9E3779B9u;
            h = Mix(h ^ a);
            h = Mix(h ^ (b * 0x85EBCA6Bu));
            h = Mix(h ^ (c * 0xC2B2AE35u));
            h = Mix(h ^ (d * 0x27D4EB2Fu));
            return h;
        }

        private static uint Mix(uint x)
        {
            unchecked
            {
                x ^= x >> 16;
                x *= 0x7FEB352Du;
                x ^= x >> 15;
                x *= 0x846CA68Bu;
                x ^= x >> 16;
                return x;
            }
        }
    }
}
