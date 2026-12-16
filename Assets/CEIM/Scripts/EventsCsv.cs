using System;
using System.IO;
using UnityEngine;

namespace CEIM
{
    /// <summary>
    /// Journal des événements horodatés d'une passation (entraînement compris), dans le dossier 'Donnees' :
    /// P03_2026-12-17_14-05-12_evenements.csv (jamais écrasé). Une ligne par événement, écrite aussitôt.
    /// Événements : DebutPassation, Etat, DebutEssai, Saisie, Relachement, Validation, TempsEcoule,
    /// PerteSuivi, RepriseSuivi, HauteurStation, FinPassation.
    /// Le suivi n'est surveillé que pour la technique en cours, pendant les états d'entraînement et d'essais.
    /// Pour ne pas écrire ce fichier : décocher ce composant dans l'Inspector.
    /// </summary>
    public class EventsCsv : MonoBehaviour
    {
        private const string Header =
            "DateHeure;T_s;ParticipantID;Etat;Technique;Serie;EssaiNum;Evenement;Detail";

        [SerializeField] private ExperimentManager manager;
        [SerializeField] private TrialRunner trialRunner;
        [SerializeField] private ManipulatedPiece piece;

        [Tooltip("Pour l'événement HauteurStation (hauteur des yeux mesurée, décalage de la station).")]
        [SerializeField] private StationHeight stationHeight;

        [Tooltip("Signaux de saisie des manettes (ControllerGrabSignal, sur Grabber_Manette_G et _D) : pour la perte de suivi.")]
        [SerializeField] private GrabSignal[] signalsMM;

        [Tooltip("Signaux de saisie des mains (PinchGrabSignal, sur Grabber_Main_G et _D) : pour la perte de suivi.")]
        [SerializeField] private GrabSignal[] signalsMH;

        [Tooltip("Sous-dossier de Application.persistentDataPath.")]
        [SerializeField] private string folderName = "Donnees";

        [Header("État (lecture seule, pour le débogage)")]
        [SerializeField] private string filePath;
        [SerializeField] private int linesWritten;

        private CsvFile file;
        private bool[] trackedMM;
        private bool[] trackedMH;

        private void Awake()
        {
            if (manager == null) Fail("Manager");
            else if (trialRunner == null) Fail("Trial Runner");
            else if (piece == null) Fail("Piece");
            else if (stationHeight == null) Fail("Station Height");
            else if (!AllAssigned(signalsMM)) Fail("Signals MM");
            else if (!AllAssigned(signalsMH)) Fail("Signals MH");
            else
            {
                trackedMM = new bool[signalsMM.Length];
                trackedMH = new bool[signalsMH.Length];
            }
        }

        private static bool AllAssigned(GrabSignal[] signals)
        {
            if (signals == null || signals.Length == 0) return false;
            foreach (var s in signals) if (s == null) return false;
            return true;
        }

        private void Fail(string field)
        {
            Debug.LogError($"[{name}] EventsCsv : le champ '{field}' n'est pas assigné dans l'Inspector.", this);
            enabled = false;
        }

        private void OnEnable()
        {
            if (trackedMM == null) return; // références manquantes (voir l'erreur au-dessus)
            manager.SessionStarted += Open;
            manager.SessionEnded += OnSessionEnded;
            manager.StateChanged += OnStateChanged;
            trialRunner.Started += OnTrialStarted;
            trialRunner.Finished += OnTrialFinished;
            piece.Taken += OnTaken;
            piece.Given += OnGiven;
            stationHeight.Applied += OnStationHeight;
        }

        private void OnDisable()
        {
            if (trackedMM == null) return;
            manager.SessionStarted -= Open;
            manager.SessionEnded -= OnSessionEnded;
            manager.StateChanged -= OnStateChanged;
            trialRunner.Started -= OnTrialStarted;
            trialRunner.Finished -= OnTrialFinished;
            piece.Taken -= OnTaken;
            piece.Given -= OnGiven;
            stationHeight.Applied -= OnStationHeight;
            Close();
        }

        private void Open()
        {
            Close();
            linesWritten = 0;
            string folder = Path.Combine(Application.persistentDataPath, folderName);
            try
            {
                file = CsvFile.CreateNew(folder, $"{manager.ParticipantId}_{manager.SessionStart:yyyy-MM-dd_HH-mm-ss}_evenements", Header);
                filePath = file.FilePath;
                Debug.Log($"[{name}] Événements écrits dans : {filePath}", this);
            }
            catch (Exception e)
            {
                Debug.LogError($"[{name}] EventsCsv : impossible d'ouvrir le fichier d'événements dans {folder} : {e.Message}", this);
                return;
            }
            Write("DebutPassation", manager.Order == TechniqueOrder.MM_puis_MH ? "ordre MM-MH" : "ordre MH-MM");
        }

        private void OnSessionEnded()
        {
            Write("FinPassation", "");
            Close();
        }

        private void OnStateChanged(ExperimentManager.ExperimentState s)
        {
            Write("Etat", s.ToString());
            // Nouvel état : on repart de l'état de suivi actuel, sans écrire de perte ou de reprise.
            ReadTracking(signalsMM, trackedMM);
            ReadTracking(signalsMH, trackedMH);
        }

        private void OnTrialStarted(TrialResult r) =>
            Write("DebutEssai", $"angle initial {CsvFile.Num(r.InitialAngleDeg, "0.0")} deg, fantome " +
                                $"{CsvFile.Num(r.GhostRotation.x, "0.0000")} {CsvFile.Num(r.GhostRotation.y, "0.0000")} " +
                                $"{CsvFile.Num(r.GhostRotation.z, "0.0000")} {CsvFile.Num(r.GhostRotation.w, "0.0000")}");

        private void OnTrialFinished(TrialResult r) =>
            Write(r.EndCause.ToString(),
                  $"ecart {CsvFile.Num(r.FinalErrorDeg, "0.00")} deg, temps {CsvFile.Num(r.DurationS, "0.000")} s, saisies {r.GrabCount}");

        private void OnStationHeight() =>
            Write("HauteurStation", $"yeux {CsvFile.Num(stationHeight.EyeHeight, "0.000")} m, " +
                                    $"decalage {CsvFile.Num(stationHeight.Offset, "0.000")} m");

        private void OnTaken(RotationGrabber g) => Write("Saisie", g.name);

        private void OnGiven(RotationGrabber g) => Write("Relachement", g.name);

        private static void ReadTracking(GrabSignal[] signals, bool[] tracked)
        {
            for (int i = 0; i < signals.Length; i++) tracked[i] = signals[i].IsTracked;
        }

        // Perte et reprise du suivi : seulement pour la technique en cours, pendant l'entraînement et les essais.
        private void LateUpdate()
        {
            if (file == null) return;
            var s = manager.State;
            if (s != ExperimentManager.ExperimentState.Entrainement
                && s != ExperimentManager.ExperimentState.EssaisEnregistres) return;

            if (manager.CurrentTechnique == Technique.MM) CheckTracking(signalsMM, trackedMM);
            else CheckTracking(signalsMH, trackedMH);
        }

        private void CheckTracking(GrabSignal[] signals, bool[] tracked)
        {
            for (int i = 0; i < signals.Length; i++)
            {
                bool now = signals[i].IsTracked;
                if (now == tracked[i]) continue;
                tracked[i] = now;
                Write(now ? "RepriseSuivi" : "PerteSuivi", signals[i].name);
            }
        }

        private void Write(string evt, string detail)
        {
            if (file == null) return;
            var s = manager.State;
            bool inTrials = s == ExperimentManager.ExperimentState.Entrainement
                            || s == ExperimentManager.ExperimentState.EssaisEnregistres;
            string series = s == ExperimentManager.ExperimentState.Entrainement ? "Entrainement"
                          : s == ExperimentManager.ExperimentState.EssaisEnregistres ? "Enregistre" : "";
            try
            {
                file.WriteLine(
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"),
                    CsvFile.Num((float)manager.SessionTime, "0.000"),
                    manager.ParticipantId,
                    s.ToString(),
                    manager.CurrentTechnique.ToString(),
                    series,
                    inTrials && manager.TrialNumber > 0 ? manager.TrialNumber.ToString() : "",
                    evt,
                    detail);
                linesWritten++;
            }
            catch (Exception e)
            {
                Debug.LogError($"[{name}] EventsCsv : échec d'écriture dans {filePath} : {e.Message}", this);
            }
        }

        private void Close()
        {
            file?.Dispose();
            file = null;
        }
    }
}
