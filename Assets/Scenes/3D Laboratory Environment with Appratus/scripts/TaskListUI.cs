using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Liste des tâches à l'écran (UI Toolkit : LabHUD.uxml, TaskRow.uxml, LabHUD.uss).
[RequireComponent(typeof(UIDocument))]
public class TaskListUI : MonoBehaviour
{
    [SerializeField] private VisualTreeAsset taskRowTemplate;   // TaskRow.uxml, dupliqué pour chaque tâche
    [SerializeField] private string barTitle = "TÂCHES TERMINÉES";
    [SerializeField] private float feedbackDuration = 2f;
    [SerializeField] private ScenarioScore score;              // chronomètre et score (optionnel)

    private ScenarioManager sm;

    // Éléments récupérés dans l'arbre visuel
    private VisualElement taskPanel;
    private ProgressBar progress;
    private VisualElement taskList;
    private Label feedback;
    private Label timer;
    private int shownSeconds = -1;
    private VisualElement result;
    private Label resultTitle;
    private Label resultText;

    private readonly List<VisualElement> rows = new List<VisualElement>();
    private IVisualElementScheduledItem hideFeedback;
    private float targetValue;
    private bool subscribed;

    private void OnEnable()
    {
        // Le UIDocument expose la racine de l'arbre : on cherche les éléments par leur name
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        taskPanel = root.Q<VisualElement>("task-panel");
        progress  = root.Q<ProgressBar>("progress");
        taskList  = root.Q<VisualElement>("task-list");
        feedback  = root.Q<Label>("feedback");
        timer     = root.Q<Label>("timer");
        result    = root.Q<VisualElement>("result");
        resultTitle = root.Q<Label>("result-title");
        resultText  = root.Q<Label>("result-text");

        // Réactivation : le scénario est déjà connu, on reconstruit l'interface
        if (sm != null) Setup();
    }

    private void Start()
    {
        sm = ScenarioManager.Instance;
        Setup();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void Setup()
    {
        BuildRows();
        Subscribe();
        Refresh(false);
        taskPanel.AddToClassList("visible");   // fondu d'apparition défini dans le USS
    }

    private void Subscribe()
    {
        if (subscribed) return;
        sm.onStepCompleted.AddListener(OnStep);
        sm.onFeedback.AddListener(ShowFeedback);
        sm.onScenarioFinished.AddListener(OnFinished);
        if (score != null) score.onFinished.AddListener(ShowResult);
        subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!subscribed || sm == null) return;
        sm.onStepCompleted.RemoveListener(OnStep);
        sm.onFeedback.RemoveListener(ShowFeedback);
        sm.onScenarioFinished.RemoveListener(OnFinished);
        if (score != null) score.onFinished.RemoveListener(ShowResult);
        subscribed = false;
    }

    // Une ligne par étape, créée à partir du template TaskRow.uxml
    private void BuildRows()
    {
        taskList.Clear();
        rows.Clear();

        foreach (ScenarioManager.Step step in sm.Steps)
        {
            TemplateContainer rowInstance = taskRowTemplate.Instantiate();
            rowInstance.Q<Label>("text").text = step.description;
            taskList.Add(rowInstance);
            rows.Add(rowInstance.Q<VisualElement>("row"));
        }
    }

    private void Update()
    {
        // Chronomètre : temps restant en minutes:secondes
        if (score != null && timer != null)
        {
            int seconds = Mathf.CeilToInt(score.Remaining);
            if (seconds != shownSeconds)   // on ne change le texte qu'une fois par seconde
            {
                shownSeconds = seconds;
                timer.text = (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
                if (seconds <= 30) timer.AddToClassList("low");
            }
        }

        if (progress == null) return;

        // La barre se remplit en douceur jusqu'au nombre d'étapes terminées
        if (!Mathf.Approximately(progress.value, targetValue))
            progress.value = Mathf.MoveTowards(progress.value, targetValue, Time.deltaTime * 2f);
    }

    private void OnStep()
    {
        Refresh(true);
    }

    private void Refresh(bool animate)
    {
        int done = sm.CompletedSteps;

        for (int i = 0; i < rows.Count; i++)
        {
            VisualElement row = rows[i];
            string desc = sm.Steps[i].description;
            bool finished = i < done;
            bool current = i == done;

            // L'apparence (couleurs, case cochée) est dans le USS : le C# ne fait qu'ajouter / retirer des classes
            row.RemoveFromClassList("done");
            row.RemoveFromClassList("current");
            if (finished) row.AddToClassList("done");
            if (current) row.AddToClassList("current");

            row.Q<Label>("text").text = finished ? "<s>" + desc + "</s>" : desc;

            if (animate && i == done - 1) Pop(row);
        }

        progress.highValue = sm.Steps.Count;
        targetValue = done;
        progress.title = barTitle + "   " + done + "/" + sm.Steps.Count;
    }

    // Classe .pop pendant 150 ms : la transition USS fait grossir puis revenir la ligne
    private void Pop(VisualElement row)
    {
        row.AddToClassList("pop");
        row.schedule.Execute(() => row.RemoveFromClassList("pop")).StartingIn(150);
    }

    private void OnFinished()
    {
        progress.AddToClassList("finished");
        progress.title = "MISSION TERMINÉE";
    }

    private void ShowFeedback(string msg)
    {
        feedback.text = msg;

        // Erreurs et alertes en rouge (classe .wrong du USS)
        bool alert = msg.Contains("Mauvaise") || msg.Contains("Fuite") || msg.Contains("Équipez-vous")
                     || msg.Contains("feu !") || msg.Contains("à terre") || msg.Contains("écoulé");
        if (alert) feedback.AddToClassList("wrong");
        else feedback.RemoveFromClassList("wrong");

        // Efface le message après quelques secondes
        hideFeedback?.Pause();
        hideFeedback = feedback.schedule.Execute(() => feedback.text = "")
                                       .StartingIn((long)(feedbackDuration * 1000));
    }

    // Écran de fin : réussite ou échec, score, note, erreurs et temps
    private void ShowResult()
    {
        if (result == null || score == null) return;

        int seconds = Mathf.FloorToInt(score.Elapsed);
        resultTitle.text = score.Success ? "MISSION RÉUSSIE" : "MISSION ÉCHOUÉE";
        resultText.text = "Score : " + score.Score + "/100   Note : " + score.Grade
                        + "\nErreurs : " + score.Mistakes
                        + "   Temps : " + (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");

        if (!score.Success) result.AddToClassList("failed");
        result.AddToClassList("visible");
    }
}
