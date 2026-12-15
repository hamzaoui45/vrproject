using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// Le cerveau du scénario : la liste des étapes, l'étape en cours et l'historique des actions.
public class ScenarioManager : MonoBehaviour
{
    public static ScenarioManager Instance { get; private set; }

    [System.Serializable]
    public class Step
    {
        public string id;           // identifiant de l'action (ex. "gants", "alarme")
        public string description;  // texte affiché dans la liste des tâches
    }

    // Une ligne du débriefing
    public struct LogEntry
    {
        public float time;
        public string text;
        public bool ok;
    }

    [SerializeField] private List<Step> steps = new List<Step>
    {
        new Step { id = "lunettes", description = "Put on safety goggles" },
        new Step { id = "gants",    description = "Put on gloves" },
        new Step { id = "blouse",   description = "Put on the lab coat" },
        new Step { id = "alarme",   description = "Raise the alarm" }
    };

    public UnityEvent onScenarioStarted;
    public UnityEvent onStepCompleted;
    public UnityEvent onWrongAction;
    public UnityEvent onScenarioFinished;
    public UnityEvent<string> onFeedback;
    public UnityEvent<string> onStepSkipped = new UnityEvent<string>();   // id de l'étape passée

    private int currentIndex;
    private bool running;
    private float startTime;
    private readonly HashSet<string> done = new HashSet<string>();
    private readonly HashSet<string> ready = new HashSet<string>();   // actions déjà faites, validées à leur tour
    private readonly List<LogEntry> history = new List<LogEntry>();
    private readonly HashSet<int> skippedIndexes = new HashSet<int>();

    public int SkippedCount { get; private set; }
    public bool IsSkippedIndex(int index) => skippedIndexes.Contains(index);

    public int CompletedSteps => currentIndex;
    public IReadOnlyList<Step> Steps => steps;
    public IReadOnlyList<LogEntry> History => history;
    public ScenarioDefinition Current { get; private set; }
    public bool Running => running;
    public bool Finished => running && currentIndex >= steps.Count;
    public bool InEmergency => Current != null && !Current.isWorkday;
    public bool ContinuingSession { get; private set; }   // urgence qui arrive pendant la journée

    private void Awake()
    {
        Instance = this;

        // Sans ScenarioDirector (pas de panneau de choix), le scénario de l'Inspector démarre tout de suite
        if (FindAnyObjectByType<ScenarioDirector>() == null) Begin();
    }

    // Charge un scénario (asset) et le démarre
    public void LoadScenario(ScenarioDefinition definition)
    {
        Current = definition;
        steps = new List<Step>(definition.steps);
        Begin();
    }

    private void Begin()
    {
        ContinuingSession = false;
        currentIndex = 0;
        done.Clear();
        ready.Clear();
        history.Clear();
        skippedIndexes.Clear();
        SkippedCount = 0;
        startTime = Time.time;
        running = true;
        onScenarioStarted.Invoke();
    }

    // Une urgence survient pendant la journée : nouvelles étapes, mais on garde l'historique,
    // les erreurs et ce qui est déjà fait (ex. les EPI déjà portés)
    public void SwitchTo(ScenarioDefinition definition)
    {
        Current = definition;
        steps = new List<Step>(definition.steps);
        currentIndex = 0;
        ready.Clear();
        skippedIndexes.Clear();
        ContinuingSession = true;
        Log("EMERGENCY: " + definition.title, false);

        // Les étapes déjà faites (EPI...) sont passées automatiquement
        while (currentIndex < steps.Count && done.Contains(Clean(steps[currentIndex].id))) currentIndex++;

        onScenarioStarted.Invoke();
    }

    // L'action est faite : on valide l'étape tout de suite si c'est son tour, sinon plus tard
    public void CompleteWhenCurrent(string id)
    {
        if (!running || !HasStep(id) || IsDone(id)) return;
        if (IsCurrentStep(id)) TryCompleteStep(id);
        else ready.Add(Clean(id));
    }

    // L'action a été annulée (ex. ventilation recoupée) : elle ne sera plus validée automatiquement
    public void CancelReady(string id)
    {
        ready.Remove(Clean(id));
    }

    public bool HasStep(string id)
    {
        foreach (Step step in steps)
            if (Clean(step.id) == Clean(id)) return true;
        return false;
    }

    public bool IsDone(string id) => done.Contains(Clean(id));

    // Cette étape est-elle celle attendue maintenant ?
    public bool IsCurrentStep(string id)
    {
        return running && currentIndex < steps.Count && Clean(steps[currentIndex].id) == Clean(id);
    }

    private static string Clean(string s)
    {
        return string.IsNullOrEmpty(s) ? "" : s.Trim().ToLowerInvariant();
    }

    public bool TryCompleteStep(string id)
    {
        if (!running)
        {
            onFeedback.Invoke("First choose an emergency on the board");
            return false;
        }
        if (currentIndex >= steps.Count) return false;

        // Action qui ne fait pas partie de cette urgence : pas de pénalité
        if (!HasStep(id))
        {
            onFeedback.Invoke("Not useful for this emergency");
            return false;
        }

        // Bonne action mais pas dans le bon ordre : erreur
        if (Clean(steps[currentIndex].id) != Clean(id))
        {
            ReportMistake("Wrong action! Not the right time");
            return false;
        }

        Log(steps[currentIndex].description, true);
        done.Add(Clean(id));
        currentIndex++;
        onFeedback.Invoke("Step done");
        Advance();
        return true;
    }

    // Le joueur passe la tâche en cours (bloqué, extincteur vide...) : elle compte comme ratée
    // (pénalité de score) mais le scénario continue avec la tâche suivante.
    public bool SkipCurrentStep()
    {
        if (!running || currentIndex >= steps.Count) return false;
        Step step = steps[currentIndex];
        Log("SKIPPED: " + step.description, false);
        done.Add(Clean(step.id));
        skippedIndexes.Add(currentIndex);
        SkippedCount++;
        currentIndex++;
        onFeedback.Invoke("Task skipped (penalty): " + step.description);
        onStepSkipped.Invoke(Clean(step.id));
        Advance();
        return true;
    }

    // Après une étape validée ou passée : fin du scénario, ou étape suivante déjà faite en avance
    private void Advance()
    {
        onStepCompleted.Invoke();

        if (currentIndex >= steps.Count)
        {
            if (Current != null && Current.isWorkday)
                onFeedback.Invoke("Work finished, good job!");   // la journée continue
            else
            {
                onFeedback.Invoke("Training complete: all procedures done!");
                onScenarioFinished.Invoke();
            }
            return;
        }

        // L'étape suivante a peut-être déjà été faite en avance
        if (ready.Contains(Clean(steps[currentIndex].id))) TryCompleteStep(steps[currentIndex].id);
    }

    // Erreur de sécurité : message en rouge, pénalité de score et ligne dans le débriefing
    public void ReportMistake(string message)
    {
        Log(message, false);
        onFeedback.Invoke(message);
        onWrongAction.Invoke();
    }

    public void Log(string text, bool ok)
    {
        history.Add(new LogEntry { time = Time.time - startTime, text = text, ok = ok });
    }
}
