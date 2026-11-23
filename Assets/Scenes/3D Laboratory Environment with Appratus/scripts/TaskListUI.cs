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

    private ScenarioManager sm;

    // Éléments récupérés dans l'arbre visuel
    private VisualElement taskPanel;
    private ProgressBar progress;
    private VisualElement taskList;
    private Label feedback;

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
        subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!subscribed || sm == null) return;
        sm.onStepCompleted.RemoveListener(OnStep);
        sm.onFeedback.RemoveListener(ShowFeedback);
        sm.onScenarioFinished.RemoveListener(OnFinished);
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
        if (progress == null) return;

        // La barre se remplit en douceur jusqu'au nombre d'étapes terminées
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
        bool alert = msg.Contains("Mauvaise") || msg.Contains("Fuite") || msg.Contains("Équipez-vous");
        if (alert) feedback.AddToClassList("wrong");
        else feedback.RemoveFromClassList("wrong");

        // Efface le message après quelques secondes
        hideFeedback?.Pause();
        hideFeedback = feedback.schedule.Execute(() => feedback.text = "")
                                       .StartingIn((long)(feedbackDuration * 1000));
    }
}
