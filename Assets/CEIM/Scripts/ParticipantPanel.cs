using TMPro;
using UnityEngine;

namespace CEIM
{
    /// <summary>
    /// Fenêtre flottante du participant : affiche le texte qui correspond à l'état de l'expérience.
    /// Les textes se modifient dans l'Inspector. Balises remplacées à l'affichage :
    ///   {technique} {geste} {nEntrainement} {nEssais} {duree} {regleTemps}
    /// Le bouton « Continuer » n'est visible que dans les états qui l'attendent ;
    /// il se déclenche au contact (TouchZone, lu par ExperimentManager).
    /// Pendant les essais enregistrés, seuls le numéro d'essai (et le temps restant, si réglé) sont affichés.
    /// </summary>
    public class ParticipantPanel : MonoBehaviour
    {
        [SerializeField] private ExperimentManager manager;
        [SerializeField] private TrialRunner trialRunner;
        [SerializeField] private ExperimentSettings settings;

        [Header("Éléments de la fenêtre")]
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private GameObject continueButton;
        [SerializeField] private TMP_Text continueLabel;

        [Header("Noms et gestes affichés")]
        [SerializeField] private string nameMM = "Manettes";
        [SerializeField] private string nameMH = "Mains";
        [SerializeField] private string gestureMM = "en appuyant sur la gâchette latérale de la manette";
        [SerializeField] private string gestureMH = "en pinçant le pouce et l'index";

        [Header("Textes (balises entre accolades)")]
        [SerializeField, TextArea(2, 6)] private string preparation =
            "Préparation.\nL'expérimentateur va vous donner les consignes.";

        [SerializeField, TextArea(4, 12)] private string blockInstructions =
            "Alignez la pièce avec le fantôme le plus rapidement et précisément possible.\n\n" +
            "Saisissez la pièce {geste}. Vous pouvez la reprendre autant de fois que nécessaire.\n" +
            "Quand vous avez terminé, lâchez la pièce puis touchez la sphère de validation.\n\n" +
            "Vous commencez par {nEntrainement} essais d'entraînement.{regleTemps}";

        [SerializeField, TextArea(2, 6)] private string timeRule =
            "\n\nChaque essai est limité à {duree} secondes. À la fin du temps, la dernière position de la pièce " +
            "est prise en compte. Cela n'a aucun effet sur les essais suivants.";

        [SerializeField, TextArea(2, 6)] private string recordedAnnouncement =
            "Fin de l'entraînement.\nLes {nEssais} essais enregistrés vont commencer.{regleTemps}";

        [SerializeField, TextArea(2, 6)] private string timeOut =
            "Temps écoulé.\nLa dernière position de la pièce est prise en compte. " +
            "Cela n'a aucun effet sur les essais suivants.";

        [SerializeField, TextArea(2, 6)] private string pause =
            "Fin du bloc « {technique} ».\nRetirez le casque pour remplir le questionnaire.\n" +
            "Quand vous êtes prêt·e, appuyez sur Continuer.";

        [SerializeField, TextArea(2, 6)] private string end =
            "Fin de l'expérience.\nRetirez le casque pour remplir le questionnaire. Merci !";

        [Header("Libellés du bouton")]
        [SerializeField] private string labelStart = "Commencer";
        [SerializeField] private string labelContinue = "Continuer";

        private void Awake()
        {
            if (manager == null) Fail("Manager");
            else if (trialRunner == null) Fail("Trial Runner");
            else if (settings == null) Fail("Settings");
            else if (titleText == null) Fail("Title Text");
            else if (bodyText == null) Fail("Body Text");
            else if (continueButton == null) Fail("Continue Button");
            else if (continueLabel == null) Fail("Continue Label");
        }

        private void Fail(string field)
        {
            Debug.LogError($"[{name}] ParticipantPanel : le champ '{field}' n'est pas assigné dans l'Inspector.", this);
            enabled = false;
        }

        private void Update()
        {
            string technique = manager.CurrentTechnique == Technique.MM ? nameMM : nameMH;

            switch (manager.State)
            {
                case ExperimentManager.ExperimentState.Preparation:
                    Show("", preparation, null); // l'expérimentateur valide dans l'écran de préparation
                    break;
                case ExperimentManager.ExperimentState.ConsigneBloc:
                    Show($"Technique : {technique}", blockInstructions, labelStart);
                    break;
                case ExperimentManager.ExperimentState.Entrainement:
                    ShowTrial($"{technique} · Entraînement", TrialSeries.Entrainement);
                    break;
                case ExperimentManager.ExperimentState.AnnonceEssais:
                    Show($"Technique : {technique}", recordedAnnouncement, labelStart);
                    break;
                case ExperimentManager.ExperimentState.EssaisEnregistres:
                    ShowTrial($"{technique} · Essai", TrialSeries.Enregistre);
                    break;
                case ExperimentManager.ExperimentState.Pause:
                    Show("Pause", pause, labelContinue);
                    break;
                case ExperimentManager.ExperimentState.Fin:
                    Show("Merci", end, null);
                    break;
            }
        }

        // Pendant un essai : numéro d'essai, temps restant éventuel, message de temps écoulé.
        private void ShowTrial(string prefix, TrialSeries series)
        {
            string title = $"{prefix} {manager.TrialNumber}/{settings.TrialCount(series)}";
            string body = "";

            bool timedOut = trialRunner.State == TrialRunner.TrialState.Termine
                            && trialRunner.LastResult != null
                            && trialRunner.LastResult.EndCause == TrialEndCause.TempsEcoule;
            if (timedOut) body = timeOut;
            else if (settings.UseTimeLimit && settings.ShowRemainingTime
                     && trialRunner.State == TrialRunner.TrialState.EnCours)
                body = $"Temps restant : {Mathf.CeilToInt(trialRunner.Remaining)} s";

            Show(title, body, null);
        }

        private void Show(string title, string body, string buttonLabel)
        {
            titleText.text = title;
            bodyText.text = Fill(body);
            continueButton.SetActive(buttonLabel != null);
            if (buttonLabel != null) continueLabel.text = buttonLabel;
        }

        private string Fill(string text)
        {
            bool mm = manager.CurrentTechnique == Technique.MM;
            string rule = settings.UseTimeLimit ? timeRule : "";
            return text
                .Replace("{regleTemps}", rule)
                .Replace("{technique}", mm ? nameMM : nameMH)
                .Replace("{geste}", mm ? gestureMM : gestureMH)
                .Replace("{nEntrainement}", settings.TrialCount(TrialSeries.Entrainement).ToString())
                .Replace("{nEssais}", settings.TrialCount(TrialSeries.Enregistre).ToString())
                .Replace("{duree}", Mathf.RoundToInt(settings.TimeLimit(CurrentSeries())).ToString());
        }

        // Série en cours ou annoncée : l'entraînement jusqu'à sa fin, puis les essais enregistrés.
        private TrialSeries CurrentSeries()
        {
            var s = manager.State;
            return s == ExperimentManager.ExperimentState.Preparation
                   || s == ExperimentManager.ExperimentState.ConsigneBloc
                   || s == ExperimentManager.ExperimentState.Entrainement
                ? TrialSeries.Entrainement
                : TrialSeries.Enregistre;
        }
    }
}
