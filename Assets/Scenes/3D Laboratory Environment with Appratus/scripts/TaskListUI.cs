using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Liste des tâches à l'écran (UI Toolkit : LabHUD.uxml, TaskRow.uxml, LabHUD.uss).
[RequireComponent(typeof(UIDocument))]
public class TaskListUI : MonoBehaviour
{
    // Messages affichés en rouge (danger, erreur)
    private static readonly string[] AlertWords = { "wrong", "spill", "put on your ppe", "fire!", "fire ", "down!", "time's up", "danger",
        "spark", "missing", "gas", "power failure", "eyes", "panicking", "forbidden", "smoke", "blocked", "empty", "never" };

    [SerializeField] private VisualTreeAsset taskRowTemplate;   // TaskRow.uxml, dupliqué pour chaque tâche
    [SerializeField] private string barTitle = "TASKS DONE";
    [SerializeField] private float feedbackDuration = 3f;
    [SerializeField] private ScenarioScore score;              // chronomètre et score (optionnel)

    private ScenarioManager sm;

    // Éléments récupérés dans l'arbre visuel
    private VisualElement taskPanel;
    private ProgressBar progress;
    private VisualElement taskList;
    private Label feedback;
    private VisualElement toast;
    private Label headerTitle;
    private Label timer;
    private int shownSeconds = -1;
    private VisualElement result;
    private Label resultTitle;
    private Label resultText;
    private Label resultLog;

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
        toast     = root.Q<VisualElement>("toast");
        headerTitle = root.Q<Label>("header-title");
        timer     = root.Q<Label>("timer");
        result    = root.Q<VisualElement>("result");
        resultTitle = root.Q<Label>("result-title");
        resultText  = root.Q<Label>("result-text");
        resultLog   = root.Q<Label>("result-log");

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
        if (!sm.Running) ShowWaiting(); else SetHeader();
        taskPanel.AddToClassList("visible");   // fondu d'apparition défini dans le USS
    }

    private void Subscribe()
    {
        if (subscribed) return;
        sm.onScenarioStarted.AddListener(OnScenarioStarted);
        sm.onStepCompleted.AddListener(OnStep);
        sm.onStepSkipped.AddListener(OnSkipped);
        sm.onFeedback.AddListener(ShowFeedback);
        sm.onScenarioFinished.AddListener(OnFinished);
        if (score != null) score.onFinished.AddListener(ShowResult);
        subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!subscribed || sm == null) return;
        sm.onScenarioStarted.RemoveListener(OnScenarioStarted);
        sm.onStepCompleted.RemoveListener(OnStep);
        sm.onStepSkipped.RemoveListener(OnSkipped);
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

        int number = 0;
        foreach (ScenarioManager.Step step in sm.Steps)
        {
            TemplateContainer rowInstance = taskRowTemplate.Instantiate();
            rowInstance.Q<Label>("text").text = step.description;
            Label num = rowInstance.Q<Label>("num");
            if (num != null) num.text = (++number).ToString();
            taskList.Add(rowInstance);
            rows.Add(rowInstance.Q<VisualElement>("row"));
        }

        // Rappel : on peut passer une tâche bloquée (avec pénalité)
        if (sm.Steps.Count > 0)
        {
            var hint = new Label("Stuck? Hold A / X (keyboard: Backspace) to skip the task: -" + (score != null ? score.PenaltyPerSkip : 15) + " pts");
            hint.AddToClassList("task-hint");   // style dans le USS
            taskList.Add(hint);
        }
    }

    private void Update()
    {
        // Chronomètre : temps restant en minutes:secondes
        if (timer != null && sm != null && sm.Current != null && sm.Current.isWorkday)
        {
            if (shownSeconds != -2) { shownSeconds = -2; timer.text = ""; timer.AddToClassList("hidden"); }   // pas de chrono : le titre suffit
        }
        else if (score != null && timer != null && sm != null && sm.Running)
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

    // Avant le choix de l'urgence : pas de tâches, on invite à choisir sur le panneau
    private void ShowWaiting()
    {
        taskList.Clear();
        rows.Clear();
        progress.title = "WAITING";
        timer.text = "--:--";
        if (headerTitle != null) headerTitle.text = "CHOOSE ON THE BOARD";
    }

    // Nouvelle urgence : on reconstruit la liste et on remet l'écran de fin à zéro
    private void OnScenarioStarted()
    {
        BuildRows();
        progress.value = 0f;
        progress.RemoveFromClassList("finished");
        result.RemoveFromClassList("visible");
        result.RemoveFromClassList("failed");
        timer.RemoveFromClassList("low");
        timer.RemoveFromClassList("hidden");
        shownSeconds = -1;
        Refresh(false);
        SetHeader();
        if (sm.Current != null) ShowFeedback(sm.Current.title);
    }

    // Nom de l'exercice dans l'en-tête jaune
    private void SetHeader()
    {
        if (headerTitle != null && sm != null && sm.Current != null)
            headerTitle.text = sm.Current.title.ToUpperInvariant();
    }

    private void OnSkipped(string id)
    {
        Refresh(false);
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
            bool skipped = finished && sm.IsSkippedIndex(i);
            row.EnableInClassList("done", finished);
            row.EnableInClassList("current", current);
            row.EnableInClassList("skipped", skipped);

            row.Q<Label>("text").text = skipped ? desc + "  <color=#FF8A3D>(skipped)</color>" : desc;

            if (animate && i == done - 1) Pop(row);
        }

        progress.highValue = sm.Steps.Count;
        targetValue = done;
        if (barTitle.Contains("TÂCHES")) barTitle = "TASKS DONE";   // ancienne valeur enregistrée dans la scène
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
        progress.title = "TRAINING COMPLETE";
    }

    private void ShowFeedback(string msg)
    {
        feedback.text = msg;
        if (toast != null) toast.AddToClassList("visible");

        // Erreurs et alertes en rouge (classe .wrong du USS)
        string m = msg.ToLowerInvariant();
        bool alert = false;
        foreach (string word in AlertWords) if (m.Contains(word)) { alert = true; break; }
        feedback.EnableInClassList("wrong", alert);
        toast?.EnableInClassList("wrong", alert);

        // Efface le message après quelques secondes
        hideFeedback?.Pause();
        hideFeedback = feedback.schedule.Execute(() => { feedback.text = ""; toast?.RemoveFromClassList("visible"); })
                                       .StartingIn((long)(feedbackDuration * 1000));
    }

    // Écran de fin : réussite ou échec, score, note, erreurs et temps
    private void ShowResult()
    {
        if (result == null || score == null) return;

        int seconds = Mathf.FloorToInt(score.Elapsed);
        resultTitle.text = score.Success ? "TRAINING PASSED" : "TRAINING NOT PASSED";
        resultText.text = "Procedure assessment: " + score.Score + "/100   Level: " + score.Grade
                        + "\nMistakes: " + score.Mistakes + "   Skipped tasks: " + score.Skips
                        + "   Time: " + (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");

        // Débriefing : chaque action, réussie ou non, avec le moment où elle a eu lieu
        if (resultLog != null)
        {
            var lines = new System.Text.StringBuilder();
            foreach (ScenarioManager.LogEntry entry in sm.History)
            {
                int s = Mathf.FloorToInt(entry.time);
                lines.Append(entry.ok ? "<color=#3DDC84><b>OK</b></color>   " : "<color=#FF6363><b>MISTAKE</b></color>   ");
                lines.Append((s / 60).ToString("00") + ":" + (s % 60).ToString("00") + "  " + entry.text + "\n");
            }
            resultLog.text = lines.ToString();
        }

        if (!score.Success) result.AddToClassList("failed");
        result.AddToClassList("visible");
    }
}
