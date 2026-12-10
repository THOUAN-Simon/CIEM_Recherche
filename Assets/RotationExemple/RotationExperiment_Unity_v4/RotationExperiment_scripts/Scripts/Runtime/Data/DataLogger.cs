// =====================================================================================
//  DataLogger — écrit les données de l'expérience en CSV.
//
//  Dossier : Application.persistentDataPath/<dataFolderName>/
//     Sur Quest : /sdcard/Android/data/<package>/files/ExperimentData/
//     (récupérable avec Meta Quest Developer Hub, SideQuest ou `adb pull`)
//
//  Par session (dossier P01_2026-12-03_17-30-00/) :
//     trials.csv           -> variables objectives : temps, précision (%), reprises
//     trials_extended.csv  -> + orientations de l'essai, saisies brutes, pertes de tracking, cause de fin…
//     events.csv           -> journal événementiel horodaté (saisies, relâchements, validations…)
//     kinematics.csv       -> cinématique échantillonnée (orientation pièce, poses tête/mains)
//     summary.csv          -> moyennes / écarts-types par technique
//     session.json         -> métadonnées + copie complète de la configuration
//  Global (tous participants) :
//     ALL_trials.csv, ALL_trials_extended.csv, ALL_summary.csv
// =====================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace RotationExperiment
{
    public class DataLogger : MonoBehaviour
    {
        [Serializable]
        private class SessionMetadata
        {
            public string participantId;
            public string passageOrder;
            public int trialOrderSeed;
            public string startTimeIso;
            public string endTimeIso;
            public string status;
            public string deviceModel;
            public string deviceName;
            public string operatingSystem;
            public string unityVersion;
            public string appVersion;
            public string productName;
            public string configName;
            public string configJson;
            public List<string> blockTechniques = new List<string>();
            public List<string> block1Trials = new List<string>();
            public List<string> block2Trials = new List<string>();
        }

        private ExperimentConfig _cfg;
        private string _sep = ";";
        private string _dec = ".";
        private Encoding _enc;
        private string _rootDir;
        private string _sessionDir;
        private StreamWriter _events;
        private StreamWriter _kinematics;
        private readonly StringBuilder _kinBuffer = new StringBuilder(1 << 16);
        private SessionMetadata _meta;
        private bool _sessionOpen;

        public string RootDirectory => _rootDir;
        public string SessionDirectory => _sessionDir;
        public bool SessionOpen => _sessionOpen;

        // ------------------------------------------------------------------ session
        public void BeginSession(ExperimentConfig cfg, string participantId, PassageOrder order, int seed)
        {
            if (_sessionOpen) EndSession("interrompue (nouvelle session)");
            _cfg = cfg;
            _sep = string.IsNullOrEmpty(cfg.columnSeparator) ? ";" : cfg.columnSeparator;
            _dec = cfg.DecimalSeparatorChar;
            _enc = new UTF8Encoding(cfg.writeUtf8Bom);

            _rootDir = Path.Combine(Application.persistentDataPath, string.IsNullOrEmpty(cfg.dataFolderName) ? "ExperimentData" : cfg.dataFolderName);
            string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
            _sessionDir = Path.Combine(_rootDir, $"{participantId}_{stamp}");
            Directory.CreateDirectory(_sessionDir);

            _events = OpenWriter(Path.Combine(_sessionDir, "events.csv"),
                Row("ParticipantID", "OrdrePassage", "Technique", "Phase", "Bloc", "EssaiNum", "Horodatage", "t_session_s", "t_essai_s", "Evenement", "Detail"));

            if (cfg.logKinematics)
            {
                _kinematics = OpenWriter(Path.Combine(_sessionDir, "kinematics.csv"),
                    Row("ParticipantID", "Technique", "Bloc", "EssaiNum", "t_essai_s", "Saisie_0_1", "Precision_pct",
                        "PieceQx", "PieceQy", "PieceQz", "PieceQw",
                        "TeteX", "TeteY", "TeteZ", "TeteQx", "TeteQy", "TeteQz", "TeteQw",
                        "GaucheX", "GaucheY", "GaucheZ", "GaucheQx", "GaucheQy", "GaucheQz", "GaucheQw",
                        "DroiteX", "DroiteY", "DroiteZ", "DroiteQx", "DroiteQy", "DroiteQz", "DroiteQw"));
            }

            _meta = new SessionMetadata
            {
                participantId = participantId,
                passageOrder = TechniqueLabels.Csv(order),
                trialOrderSeed = seed,
                startTimeIso = DateTime.Now.ToString("o", CultureInfo.InvariantCulture),
                status = "en cours",
                deviceModel = SystemInfo.deviceModel,
                deviceName = SystemInfo.deviceName,
                operatingSystem = SystemInfo.operatingSystem,
                unityVersion = Application.unityVersion,
                appVersion = Application.version,
                productName = Application.productName,
                configName = cfg.name,
                configJson = JsonUtility.ToJson(cfg),
            };
            WriteMetadata();
            _sessionOpen = true;
            Debug.Log($"[RotationExperiment] Données enregistrées dans : {_sessionDir}");
        }

        public void SetBlockInfo(int blockIndex, Technique technique, List<TrialSpec> trials)
        {
            if (_meta == null) return;
            while (_meta.blockTechniques.Count <= blockIndex) _meta.blockTechniques.Add("");
            _meta.blockTechniques[blockIndex] = TechniqueLabels.Csv(technique);
            var list = blockIndex == 0 ? _meta.block1Trials : _meta.block2Trials;
            list.Clear();
            for (int i = 0; i < trials.Count; i++) list.Add($"Essai {i + 1} : {trials[i]}");
            WriteMetadata();
        }

        public void EndSession(string status)
        {
            if (!_sessionOpen) return;
            FlushKinematics();
            if (_meta != null)
            {
                _meta.status = status;
                _meta.endTimeIso = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
                WriteMetadata();
            }
            _events?.Dispose(); _events = null;
            _kinematics?.Dispose(); _kinematics = null;
            _sessionOpen = false;
        }

        // ------------------------------------------------------------------ essais
        private static readonly string[] ProtocolHeader =
            { "ParticipantID", "OrdrePassage", "Technique", "EssaiNum", "TempsExecution_s", "Precision_pct", "NbReprises_Clutch" };

        private static readonly string[] ExtendedHeader =
        {
            "ParticipantID", "OrdrePassage", "Technique", "Bloc", "EssaiNum",
            "TempsExecution_s", "Precision_pct", "NbReprises_Clutch",
            "EcartInitial_deg", "InitEulerX", "InitEulerY", "InitEulerZ", "CibleEulerX", "CibleEulerY", "CibleEulerZ",
            "NbSaisies", "NbSaisiesBrutes", "NbPertesTracking", "TempsTenu_s", "FinEssai", "SourceValidation", "Horodatage"
        };

        public void WriteTrial(TrialResult r)
        {
            if (!_sessionOpen) return;

            string protocolRow = Row(r.participantId, TechniqueLabels.Csv(r.order), TechniqueLabels.Csv(r.technique),
                I(r.trialNumber), F(r.executionTimeSec, 3), F(r.precisionPct, 2), I(r.clutchCount));

            Vector3 ei = r.spec.initialLocal.eulerAngles, et = r.spec.targetLocal.eulerAngles;
            string extendedRow = Row(r.participantId, TechniqueLabels.Csv(r.order), TechniqueLabels.Csv(r.technique),
                I(r.blockIndex + 1), I(r.trialNumber),
                F(r.executionTimeSec, 3), F(r.precisionPct, 2), I(r.clutchCount),
                F(r.spec.offsetDeg, 1), F(ei.x, 1), F(ei.y, 1), F(ei.z, 1), F(et.x, 1), F(et.y, 1), F(et.z, 1),
                I(r.grabCount), I(r.rawGrabCount), I(r.trackingLossCount), F(r.totalGrabbedTimeSec, 3),
                r.endReason.ToString(), r.validationSource.ToString(), r.timestampIso);

            AppendWithHeader(Path.Combine(_sessionDir, "trials.csv"), Row(ProtocolHeader), protocolRow);
            AppendWithHeader(Path.Combine(_sessionDir, "trials_extended.csv"), Row(ExtendedHeader), extendedRow);
            if (_cfg.appendToGlobalFile)
            {
                AppendWithHeader(Path.Combine(_rootDir, "ALL_trials.csv"), Row(ProtocolHeader), protocolRow);
                AppendWithHeader(Path.Combine(_rootDir, "ALL_trials_extended.csv"), Row(ExtendedHeader), extendedRow);
            }
        }

        /// <summary>Moyennes et écarts-types d'un bloc (utile pour vérifier rapidement, l'analyse se fait dans Excel).</summary>
        public void WriteBlockSummary(string participantId, PassageOrder order, Technique technique, int blockIndex, List<TrialResult> results)
        {
            if (!_sessionOpen || results == null || results.Count == 0) return;
            var t = new List<float>(); var p = new List<float>(); var c = new List<float>();
            foreach (var r in results)
            {
                t.Add(r.executionTimeSec); p.Add(r.precisionPct); c.Add(r.clutchCount);
            }
            string header = Row("ParticipantID", "OrdrePassage", "Technique", "Bloc", "N",
                "TempsMoy_s", "TempsET_s", "PrecisionMoy_pct", "PrecisionET_pct", "ReprisesMoy", "ReprisesET");
            string row = Row(participantId, TechniqueLabels.Csv(order), TechniqueLabels.Csv(technique), I(blockIndex + 1), I(results.Count),
                F(Mean(t), 3), F(Sd(t), 3), F(Mean(p), 2), F(Sd(p), 2), F(Mean(c), 2), F(Sd(c), 2));
            AppendWithHeader(Path.Combine(_sessionDir, "summary.csv"), header, row);
            if (_cfg.appendToGlobalFile) AppendWithHeader(Path.Combine(_rootDir, "ALL_summary.csv"), header, row);
        }

        // ------------------------------------------------------------------ événements
        public void LogEvent(string participantId, PassageOrder order, Technique? technique, ExperimentPhase phase,
                             int blockIndex, int trialNumber, double sessionTime, double trialTime, string evt, string detail = "")
        {
            if (_events == null) return;
            _events.WriteLine(Row(participantId, TechniqueLabels.Csv(order),
                technique.HasValue ? TechniqueLabels.Csv(technique.Value) : "",
                phase.ToString(), blockIndex >= 0 ? I(blockIndex + 1) : "", trialNumber > 0 ? I(trialNumber) : "",
                DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture),
                F((float)sessionTime, 3), trialTime >= 0 ? F((float)trialTime, 3) : "", evt, Sanitize(detail)));
            _events.Flush();
        }

        // ------------------------------------------------------------------ cinématique
        public void AddKinematicSample(string participantId, Technique technique, int blockIndex, int trialNumber, float t,
                                       bool grabbed, float precisionPct, Quaternion piece, Transform head, Transform left, Transform right)
        {
            if (_kinematics == null) return;
            _kinBuffer.Append(participantId).Append(_sep).Append(TechniqueLabels.Csv(technique)).Append(_sep)
                .Append(I(blockIndex + 1)).Append(_sep).Append(I(trialNumber)).Append(_sep)
                .Append(F(t, 4)).Append(_sep).Append(grabbed ? "1" : "0").Append(_sep).Append(F(precisionPct, 2)).Append(_sep);
            AppendQuat(piece);
            AppendPose(head); _kinBuffer.Append(_sep);
            AppendPose(left); _kinBuffer.Append(_sep);
            AppendPose(right);
            _kinBuffer.AppendLine();
            if (_kinBuffer.Length > 1 << 15) FlushKinematics();
        }

        public void FlushKinematics()
        {
            if (_kinematics == null || _kinBuffer.Length == 0) return;
            _kinematics.Write(_kinBuffer.ToString());
            _kinematics.Flush();
            _kinBuffer.Length = 0;
        }

        private void AppendQuat(Quaternion q)
        {
            _kinBuffer.Append(F(q.x, 5)).Append(_sep).Append(F(q.y, 5)).Append(_sep).Append(F(q.z, 5)).Append(_sep).Append(F(q.w, 5)).Append(_sep);
        }

        private void AppendPose(Transform tr)
        {
            if (tr == null || !tr.gameObject.activeInHierarchy)
            {
                for (int i = 0; i < 6; i++) _kinBuffer.Append(_sep);
                return;
            }
            Vector3 p = tr.position; Quaternion q = tr.rotation;
            _kinBuffer.Append(F(p.x, 4)).Append(_sep).Append(F(p.y, 4)).Append(_sep).Append(F(p.z, 4)).Append(_sep)
                .Append(F(q.x, 5)).Append(_sep).Append(F(q.y, 5)).Append(_sep).Append(F(q.z, 5)).Append(_sep).Append(F(q.w, 5));
        }

        // ------------------------------------------------------------------ utilitaires
        private StreamWriter OpenWriter(string path, string header)
        {
            bool exists = File.Exists(path) && new FileInfo(path).Length > 0;
            var w = new StreamWriter(path, true, _enc);
            if (!exists) { w.WriteLine(header); w.Flush(); }
            return w;
        }

        private void AppendWithHeader(string path, string header, string row)
        {
            try
            {
                bool exists = File.Exists(path) && new FileInfo(path).Length > 0;
                using (var w = new StreamWriter(path, true, _enc))
                {
                    if (!exists) w.WriteLine(header);
                    w.WriteLine(row);
                }
            }
            catch (IOException ex)
            {
                // Typiquement : fichier ouvert dans Excel sur le PC. On n'interrompt pas l'expérience.
                Debug.LogError($"[RotationExperiment] Impossible d'écrire {path} : {ex.Message}");
            }
        }

        private void WriteMetadata()
        {
            try { File.WriteAllText(Path.Combine(_sessionDir, "session.json"), JsonUtility.ToJson(_meta, true), _enc); }
            catch (IOException ex) { Debug.LogError($"[RotationExperiment] session.json : {ex.Message}"); }
        }

        private string Row(params string[] cols) => string.Join(_sep, cols);

        private string F(float v, int decimals)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) return "";
            string s = v.ToString("F" + decimals, CultureInfo.InvariantCulture);
            return _dec == "." ? s : s.Replace(".", _dec);
        }

        private static string I(int v) => v.ToString(CultureInfo.InvariantCulture);

        private string Sanitize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace(_sep, " ").Replace("\n", " ").Replace("\r", " ");
        }

        private static float Mean(List<float> v)
        {
            if (v.Count == 0) return float.NaN;
            double s = 0; foreach (var x in v) s += x;
            return (float)(s / v.Count);
        }

        /// <summary>Écart-type échantillon (n-1), comme ECARTYPE.STANDARD / STDEV.S dans Excel.</summary>
        private static float Sd(List<float> v)
        {
            if (v.Count < 2) return float.NaN;
            double m = Mean(v), s = 0;
            foreach (var x in v) s += (x - m) * (x - m);
            return (float)Math.Sqrt(s / (v.Count - 1));
        }

        private void OnApplicationPause(bool paused) { if (paused) { FlushKinematics(); _events?.Flush(); } }
        private void OnApplicationQuit() { EndSession("application fermée"); }
        private void OnDestroy() { EndSession("objet détruit"); }
    }
}
