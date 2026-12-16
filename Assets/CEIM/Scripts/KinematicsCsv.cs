using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CEIM
{
    /// <summary>
    /// Cinématique d'une passation (entraînement compris), dans le dossier 'Donnees' :
    /// P03_2026-12-17_14-05-12_cinematique.csv (jamais écrasé).
    /// À intervalle régulier, seulement pendant les essais (de l'apparition de la pièce à la fin de l'essai) :
    /// orientation de la pièce, écart au fantôme, qui tient la pièce, orientation du fantôme (Fantome_q),
    /// position et orientation de la tête,
    /// puis de la manette ou de la main gauche (G) et droite (D) selon la technique en cours.
    /// Coordonnées dans le repère de la scène (mètres) ; orientations en quaternions (x, y, z, w).
    /// T_s : même base de temps que le fichier d'événements.
    /// Pour ne pas écrire ce fichier : décocher ce composant dans l'Inspector.
    /// </summary>
    public class KinematicsCsv : MonoBehaviour
    {
        [SerializeField] private ExperimentManager manager;
        [SerializeField] private TrialRunner trialRunner;
        [SerializeField] private ManipulatedPiece piece;

        [Tooltip("Le fantôme (Station > Fantome) : pour l'écart courant et son orientation (colonnes Fantome_q).")]
        [SerializeField] private Transform ghost;

        [Tooltip("La caméra du casque (Main Camera, dans le XR Origin).")]
        [SerializeField] private Transform head;

        [Header("Manettes (MM)")]
        [Tooltip("Left Controller (dans le XR Origin).")]
        [SerializeField] private Transform controllerLeft;
        [Tooltip("Right Controller (dans le XR Origin).")]
        [SerializeField] private Transform controllerRight;
        [Tooltip("ControllerGrabSignal de Grabber_Manette_G : manette suivie ou non.")]
        [SerializeField] private GrabSignal controllerSignalLeft;
        [Tooltip("ControllerGrabSignal de Grabber_Manette_D.")]
        [SerializeField] private GrabSignal controllerSignalRight;

        [Header("Mains (MH)")]
        [Tooltip("Os du poignet gauche : L_Wrist.")]
        [SerializeField] private Transform wristLeft;
        [Tooltip("Os du poignet droit : R_Wrist.")]
        [SerializeField] private Transform wristRight;
        [Tooltip("PinchGrabSignal de Grabber_Main_G : main suivie ou non.")]
        [SerializeField] private GrabSignal handSignalLeft;
        [Tooltip("PinchGrabSignal de Grabber_Main_D.")]
        [SerializeField] private GrabSignal handSignalRight;

        [Header("Enregistrement")]
        [Tooltip("Nombre de lignes par seconde (limité par la fréquence d'images du casque, 72 ou 90).")]
        [SerializeField, Range(1f, 90f)] private float samplesPerSecond = 10f;

        [Tooltip("Sous-dossier de Application.persistentDataPath.")]
        [SerializeField] private string folderName = "Donnees";

        [Header("État (lecture seule, pour le débogage)")]
        [SerializeField] private string filePath;
        [SerializeField] private int linesWritten;

        private CsvFile file;
        private double nextSampleTime;
        private readonly List<string> fields = new List<string>(48);

        private void Awake()
        {
            if (manager == null) Fail("Manager");
            else if (trialRunner == null) Fail("Trial Runner");
            else if (piece == null) Fail("Piece");
            else if (ghost == null) Fail("Ghost");
            else if (head == null) Fail("Head");
            else if (controllerLeft == null) Fail("Controller Left");
            else if (controllerRight == null) Fail("Controller Right");
            else if (controllerSignalLeft == null) Fail("Controller Signal Left");
            else if (controllerSignalRight == null) Fail("Controller Signal Right");
            else if (wristLeft == null) Fail("Wrist Left");
            else if (wristRight == null) Fail("Wrist Right");
            else if (handSignalLeft == null) Fail("Hand Signal Left");
            else if (handSignalRight == null) Fail("Hand Signal Right");
        }

        private void Fail(string field)
        {
            Debug.LogError($"[{name}] KinematicsCsv : le champ '{field}' n'est pas assigné dans l'Inspector.", this);
            enabled = false;
        }

        private void OnEnable()
        {
            if (manager == null) return;
            manager.SessionStarted += Open;
            manager.SessionEnded += Close;
        }

        private void OnDisable()
        {
            if (manager == null) return;
            manager.SessionStarted -= Open;
            manager.SessionEnded -= Close;
            Close();
        }

        private static string Header()
        {
            string Pose(string p) => $"{p}_px;{p}_py;{p}_pz;{p}_qx;{p}_qy;{p}_qz;{p}_qw";
            return "T_s;ParticipantID;Technique;Serie;EssaiNum;EtatEssai;Tenue;Ecart_deg;" +
                   "Piece_qx;Piece_qy;Piece_qz;Piece_qw;Fantome_qx;Fantome_qy;Fantome_qz;Fantome_qw;" +
                   Pose("Tete") + ";G_suivi;" + Pose("G") + ";D_suivi;" + Pose("D");
        }

        private void Open()
        {
            Close();
            linesWritten = 0;
            nextSampleTime = 0;
            string folder = Path.Combine(Application.persistentDataPath, folderName);
            try
            {
                file = CsvFile.CreateNew(folder, $"{manager.ParticipantId}_{manager.SessionStart:yyyy-MM-dd_HH-mm-ss}_cinematique", Header());
                filePath = file.FilePath;
                Debug.Log($"[{name}] Cinématique écrite dans : {filePath}", this);
            }
            catch (Exception e)
            {
                Debug.LogError($"[{name}] KinematicsCsv : impossible d'ouvrir le fichier de cinématique dans {folder} : {e.Message}", this);
            }
        }

        // LateUpdate : la pièce, la tête, les manettes et les mains sont à jour pour cette image.
        private void LateUpdate()
        {
            if (file == null) return;
            var trial = trialRunner.State;
            if (trial != TrialRunner.TrialState.AttentePremiereSaisie && trial != TrialRunner.TrialState.EnCours) return;

            double t = manager.SessionTime;
            if (t < nextSampleTime) return;
            // Prochain échantillon : un intervalle plus tard. Après une interruption (entre deux essais),
            // on repart de maintenant, sans écrire d'échantillons de rattrapage.
            double interval = 1.0 / samplesPerSecond;
            nextSampleTime = t - nextSampleTime > interval ? t + interval : nextSampleTime + interval;
            WriteSample(t, trial);
        }

        private void WriteSample(double t, TrialRunner.TrialState trial)
        {
            var s = manager.State;
            bool mm = manager.CurrentTechnique == Technique.MM;

            fields.Clear();
            fields.Add(CsvFile.Num((float)t, "0.000"));
            fields.Add(manager.ParticipantId);
            fields.Add(manager.CurrentTechnique.ToString());
            fields.Add(s == ExperimentManager.ExperimentState.Entrainement ? "Entrainement"
                     : s == ExperimentManager.ExperimentState.EssaisEnregistres ? "Enregistre" : "");
            fields.Add(manager.TrialNumber > 0 ? manager.TrialNumber.ToString() : "");
            fields.Add(trial.ToString());
            fields.Add(piece.CurrentGrabber != null ? piece.CurrentGrabber.name : "");
            fields.Add(CsvFile.Num(Quaternion.Angle(piece.Rotation, ghost.rotation), "0.00"));
            AddRotation(piece.Rotation);
            AddRotation(ghost.rotation);
            AddPose(head);
            AddDevice(mm ? controllerSignalLeft : handSignalLeft, mm ? controllerLeft : wristLeft);
            AddDevice(mm ? controllerSignalRight : handSignalRight, mm ? controllerRight : wristRight);

            try
            {
                file.WriteLine(fields.ToArray());
                linesWritten++;
            }
            catch (Exception e)
            {
                Debug.LogError($"[{name}] KinematicsCsv : échec d'écriture dans {filePath} : {e.Message}", this);
                Close(); // évite une erreur à chaque image
            }
        }

        // Suivi (1 ou 0) puis pose. Si l'appareil n'est pas suivi, la pose est celle du dernier suivi connu.
        private void AddDevice(GrabSignal signal, Transform t)
        {
            fields.Add(signal.IsTracked ? "1" : "0");
            AddPose(t);
        }

        private void AddPose(Transform t)
        {
            Vector3 p = t.position;
            fields.Add(CsvFile.Num(p.x, "0.0000"));
            fields.Add(CsvFile.Num(p.y, "0.0000"));
            fields.Add(CsvFile.Num(p.z, "0.0000"));
            AddRotation(t.rotation);
        }

        private void AddRotation(Quaternion q)
        {
            fields.Add(CsvFile.Num(q.x, "0.0000"));
            fields.Add(CsvFile.Num(q.y, "0.0000"));
            fields.Add(CsvFile.Num(q.z, "0.0000"));
            fields.Add(CsvFile.Num(q.w, "0.0000"));
        }

        private void Close()
        {
            file?.Dispose();
            file = null;
        }
    }
}
