using System;
using System.Collections.Generic;
using UnityEngine;

namespace CEIM
{
    /// <summary>
    /// Adapte la hauteur de la station à chaque participant (décision n° 49) :
    /// pendant la première consigne de la passation, la hauteur de la tête est relevée à chaque image ;
    /// quand le participant touche « Commencer », la station (pièce, fantôme, zone de validation, fenêtres)
    /// est montée ou descendue pour que la pièce soit 'Piece Below Eyes' sous ses yeux. La hauteur des yeux retenue
    /// est le 90e centile des relevés : se pencher ou s'accroupir ne fait que baisser la tête, la valeur haute
    /// correspond à la position debout (il suffit que le participant se tienne droit une partie du temps).
    /// Ce calcul reste juste même si le sol du casque est mal calibré (seule la différence yeux − pièce compte).
    /// La hauteur ne change plus jusqu'à la fin de la passation (même hauteur en MM et en MH).
    /// Au retour à la préparation (boucle de fin), la station reprend sa hauteur d'origine.
    /// Pour ne pas adapter la hauteur : décocher ce composant dans l'Inspector.
    /// </summary>
    public class StationHeight : MonoBehaviour
    {
        [SerializeField] private ExperimentManager manager;

        [Tooltip("La caméra du casque (Main Camera, dans le XR Origin).")]
        [SerializeField] private Transform head;

        [Tooltip("L'objet Station (parent de la pièce, du fantôme, de la zone de validation et des fenêtres).")]
        [SerializeField] private Transform station;

        [Tooltip("La pièce (Station > Piece) : sa hauteur sert de repère.")]
        [SerializeField] private Transform piece;

        [Tooltip("Distance verticale (m) entre les yeux et le centre de la pièce. 0,33 = disposition validée aux tests.")]
        [SerializeField, Range(0.1f, 0.8f)] private float pieceBelowEyes = 0.33f;

        [Tooltip("Déplacement maximal (m) de la station, vers le haut ou vers le bas, depuis sa hauteur d'origine.")]
        [SerializeField, Range(0f, 0.5f)] private float maxOffset = 0.30f;

        [Header("État (lecture seule, pour le débogage)")]
        [SerializeField] private bool measuring;
        [SerializeField] private int sampleCount;
        [SerializeField] private float eyeHeight = float.NaN;
        [SerializeField] private float offset;

        /// <summary>Hauteur des yeux mesurée (m, repère de la scène), NaN si pas encore mesurée.</summary>
        public float EyeHeight => eyeHeight;

        /// <summary>Déplacement vertical appliqué à la station (m), 0 si pas encore mesuré.</summary>
        public float Offset => offset;

        /// <summary>Appelé quand la station vient d'être placée à la hauteur du participant.</summary>
        public event Action Applied;

        private readonly List<float> samples = new List<float>(1024);
        private Vector3 stationOrigin;
        private bool measuredThisSession;
        private bool ready;

        private void Awake()
        {
            if (manager == null) Fail("Manager");
            else if (head == null) Fail("Head");
            else if (station == null) Fail("Station");
            else if (piece == null) Fail("Piece");
            else
            {
                stationOrigin = station.position;
                ready = true;
            }
        }

        private void Fail(string field)
        {
            Debug.LogError($"[{name}] StationHeight : le champ '{field}' n'est pas assigné dans l'Inspector.", this);
            enabled = false;
        }

        private void OnEnable()
        {
            if (ready) manager.StateChanged += OnStateChanged;
        }

        private void OnDisable()
        {
            if (!ready) return;
            manager.StateChanged -= OnStateChanged;
            measuring = false;
        }

        private void OnStateChanged(ExperimentManager.ExperimentState s)
        {
            switch (s)
            {
                case ExperimentManager.ExperimentState.Preparation:
                    // Nouvelle passation : hauteur d'origine, rien de mesuré.
                    station.position = stationOrigin;
                    measuring = false;
                    measuredThisSession = false;
                    eyeHeight = float.NaN;
                    offset = 0f;
                    break;
                case ExperimentManager.ExperimentState.ConsigneBloc:
                    if (measuredThisSession) break; // seulement la première consigne
                    samples.Clear();
                    sampleCount = 0;
                    measuring = true;
                    break;
                default:
                    if (measuring) Apply();
                    break;
            }
        }

        private void Update()
        {
            if (!measuring) return;
            samples.Add(head.position.y);
            sampleCount = samples.Count;
        }

        private void Apply()
        {
            measuring = false;
            measuredThisSession = true;
            if (samples.Count == 0)
            {
                Debug.LogWarning($"[{name}] StationHeight : aucune mesure de la tête, la station reste à sa hauteur d'origine.", this);
                return;
            }

            samples.Sort();
            eyeHeight = samples[Mathf.Min(samples.Count - 1, (int)(samples.Count * 0.9f))]; // 90e centile : la position debout

            float pieceOrigin = piece.position.y - (station.position.y - stationOrigin.y);
            float wanted = eyeHeight - pieceBelowEyes - pieceOrigin;
            offset = Mathf.Clamp(wanted, -maxOffset, maxOffset);
            if (!Mathf.Approximately(offset, wanted))
                Debug.LogWarning($"[{name}] StationHeight : déplacement voulu {wanted:0.00} m, limité à {offset:0.00} m " +
                                 "('Max Offset'). Le participant était-il bien debout et droit ?", this);

            station.position = stationOrigin + Vector3.up * offset;
            Debug.Log($"[{name}] Hauteur des yeux {eyeHeight:0.000} m ({samples.Count} mesures) : station déplacée de " +
                      $"{offset:+0.000;-0.000} m.", this);
            Applied?.Invoke();
        }
    }
}
