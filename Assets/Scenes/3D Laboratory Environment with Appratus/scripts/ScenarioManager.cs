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
        new Step { id = "lunettes", description = "Mettre les lunettes de protection" },
        new Step { id = "gants",    description = "Enfiler les gants" },
        new Step { id = "blouse",   description = "Mettre la blouse" },
        new Step { id = "alarme",   description = "Déclencher l'alarme" }
    };

    public UnityEvent onScenarioStarted;
    public UnityEvent onStepCompleted;
    public UnityEvent onWrongAction;
    public UnityEvent onScenarioFinished;
    public UnityEvent<string> onFeedback;

    private int currentIndex;
    private bool running;
    private float startTime;
    private readonly HashSet<string> done = new HashSet<string>();
    private readonly HashSet<string> ready = new HashSet<string>();   // actions déjà faites, validées à leur tour
    private readonly List<LogEntry> history = new List<LogEntry>();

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
        ContinuingSession = true;
        Log("URGENCE : " + definition.title, false);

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
            onFeedback.Invoke("Choisissez d'abord une urgence sur le panneau");
            return false;
        }
        if (currentIndex >= steps.Count) return false;

        // Action qui ne fait pas partie de cette urgence : pas de pénalité
        if (!HasStep(id))
        {
            onFeedback.Invoke("Pas utile pour cette urgence");
            return false;
        }

        // Bonne action mais pas dans le bon ordre : erreur
        if (Clean(steps[currentIndex].id) != Clean(id))
        {
            ReportMistake("Mauvaise action ! Ce n'est pas le bon moment");
            return false;
        }

        Log(steps[currentIndex].description, true);
        done.Add(Clean(id));
        currentIndex++;
        onFeedback.Invoke("Étape réussie");
        onStepCompleted.Invoke();

        if (currentIndex >= steps.Count)
        {
            if (Current != null && Current.isWorkday)
                onFeedback.Invoke("Travail terminé, bon travail !");   // la journée continue
            else
            {
                onFeedback.Invoke("Mission terminée !");
                onScenarioFinished.Invoke();
            }
            return true;
        }

        // L'étape suivante a peut-être déjà été faite en avance
        if (ready.Contains(Clean(steps[currentIndex].id))) TryCompleteStep(steps[currentIndex].id);
        return true;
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
