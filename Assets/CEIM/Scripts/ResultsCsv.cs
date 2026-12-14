using System;
using System.IO;
using UnityEngine;

namespace CEIM
{
    /// <summary>
    /// Écrit les résultats : une ligne par essai enregistré (pas l'entraînement), dès la fin de l'essai,
    /// dans deux fichiers du dossier 'Donnees' (Application.persistentDataPath) :
    ///  - le fichier de la passation : P03_2026-12-17_14-05-12_resultats.csv (jamais écrasé) ;
    ///  - le fichier cumulé du jour : resultats_2026-12-17.csv (lignes ajoutées à la fin, rien n'est effacé).
    /// Les fichiers sont ouverts au début de la passation (après « Valider ») et fermés à la fin.
    /// </summary>
    public class ResultsCsv : MonoBehaviour
    {
        private const string Header =
            "DateHeure;ParticipantID;OrdrePassage;Technique;EssaiNum;AngleInitial_deg;EcartFinal_deg;" +
            "TempsExecution_s;Precision_pct;NbReprises_Clutch;CauseFin;HauteurYeux_m;DecalageStation_m";

        [SerializeField] private ExperimentManager manager;
        [SerializeField] private TrialRunner trialRunner;

        [Tooltip("Pour la hauteur des yeux et le décalage de la station (colonnes vides si le composant est décoché).")]
        [SerializeField] private StationHeight stationHeight;

        [Tooltip("Sous-dossier de Application.persistentDataPath.")]
        [SerializeField] private string folderName = "Donnees";

        [Header("État (lecture seule, pour le débogage)")]
        [SerializeField] private string participantFilePath;
        [SerializeField] private string dailyFilePath;
        [SerializeField] private int linesWritten;

        private CsvFile participantFile;
        private CsvFile dailyFile;

        private void Awake()
        {
            if (manager == null) Fail("Manager");
            else if (trialRunner == null) Fail("Trial Runner");
            else if (stationHeight == null) Fail("Station Height");
        }

        private void Fail(string field)
        {
            Debug.LogError($"[{name}] ResultsCsv : le champ '{field}' n'est pas assigné dans l'Inspector.", this);
            enabled = false;
        }

        private void OnEnable()
        {
            if (manager == null || trialRunner == null) return;
            manager.SessionStarted += Open;
            manager.SessionEnded += Close;
            trialRunner.Finished += Write;
        }

        private void OnDisable()
        {
            if (manager == null || trialRunner == null) return;
            manager.SessionStarted -= Open;
            manager.SessionEnded -= Close;
            trialRunner.Finished -= Write;
            Close();
        }

        private void Open()
        {
            Close();
            linesWritten = 0;
            string folder = Path.Combine(Application.persistentDataPath, folderName);
            DateTime start = manager.SessionStart;
            try
            {
                participantFile = CsvFile.CreateNew(folder, $"{manager.ParticipantId}_{start:yyyy-MM-dd_HH-mm-ss}_resultats", Header);
                participantFilePath = participantFile.FilePath;
                dailyFile = CsvFile.OpenAppend(folder, $"resultats_{start:yyyy-MM-dd}", Header);
                dailyFilePath = dailyFile.FilePath;
                Debug.Log($"[{name}] Résultats écrits dans : {participantFilePath} et {dailyFilePath}", this);
            }
            catch (Exception e)
            {
                Debug.LogError($"[{name}] ResultsCsv : impossible d'ouvrir les fichiers de résultats dans {folder} : {e.Message}", this);
            }
        }

        private void Write(TrialResult r)
        {
            if (r.Series != TrialSeries.Enregistre) return;
            if (participantFile == null && dailyFile == null)
            {
                Debug.LogError($"[{name}] ResultsCsv : aucun fichier ouvert, l'essai n'est pas enregistré : {r}", this);
                return;
            }

            float precision = 100f * (1f - r.FinalErrorDeg / 180f);
            bool measured = stationHeight.enabled && !float.IsNaN(stationHeight.EyeHeight);
            string[] fields =
            {
                manager.SessionStart.ToString("yyyy-MM-dd HH:mm:ss"),
                manager.ParticipantId,
                manager.Order == TechniqueOrder.MM_puis_MH ? "MM-MH" : "MH-MM",
                r.Technique.ToString(),
                r.TrialNumber.ToString(),
                CsvFile.Num(r.InitialAngleDeg, "0.0"),
                CsvFile.Num(r.FinalErrorDeg, "0.00"),
                CsvFile.Num(r.DurationS, "0.000"),
                CsvFile.Num(precision, "0.00"),
                Mathf.Max(0, r.GrabCount - 1).ToString(),
                r.EndCause.ToString(),
                measured ? CsvFile.Num(stationHeight.EyeHeight, "0.000") : "",
                measured ? CsvFile.Num(stationHeight.Offset, "0.000") : "",
            };
            WriteTo(participantFile, fields);
            WriteTo(dailyFile, fields);
            linesWritten++;
        }

        private void WriteTo(CsvFile file, string[] fields)
        {
            if (file == null) return;
            try { file.WriteLine(fields); }
            catch (Exception e)
            {
                Debug.LogError($"[{name}] ResultsCsv : échec d'écriture dans {file.FilePath} : {e.Message}", this);
            }
        }

        private void Close()
        {
            participantFile?.Dispose();
            dailyFile?.Dispose();
            participantFile = null;
            dailyFile = null;
        }
    }
}
