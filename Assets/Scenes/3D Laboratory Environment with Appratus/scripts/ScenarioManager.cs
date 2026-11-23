using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class ScenarioManager : MonoBehaviour
{
    public static ScenarioManager Instance { get; private set; }

    [System.Serializable]
    public class Step
    {
        public string id;           // must match the Equipment Id of the item
        public string description;  // text shown in the task list
    }

    [SerializeField] private List<Step> steps = new List<Step>
    {
        new Step { id = "lunettes", description = "Mettre les lunettes de protection" },
        new Step { id = "gants",    description = "Enfiler les gants" },
        new Step { id = "blouse",   description = "Mettre la blouse" },
        new Step { id = "alarme",   description = "Déclencher l'alarme" }
    };

    public UnityEvent onStepCompleted;
    public UnityEvent onWrongAction;
    public UnityEvent onScenarioFinished;
    public UnityEvent<string> onFeedback;

    int currentIndex;
    public int CompletedSteps => currentIndex;

    // Lecture seule pour les autres scripts (ex. TaskListUI)
    public IReadOnlyList<Step> Steps => steps;

    void Awake()
    {
        Instance = this;
    }

    // Cette étape est-elle celle attendue maintenant ?
    public bool IsCurrentStep(string id)
    {
        return currentIndex < steps.Count && Clean(steps[currentIndex].id) == Clean(id);
    }

    static string Clean(string s)
    {
        return string.IsNullOrEmpty(s) ? "" : s.Trim().ToLowerInvariant();
    }

    public bool TryCompleteStep(string id)
    {
        string expected = currentIndex < steps.Count ? steps[currentIndex].id : "aucun";
        Debug.Log("Reçu: '" + id + "' | attendu: '" + expected + "'");

        if (currentIndex >= steps.Count) return false;

        if (Clean(steps[currentIndex].id) != Clean(id))
        {
            onFeedback.Invoke("Mauvaise action !");
            onWrongAction.Invoke();
            return false;
        }

        onFeedback.Invoke("Étape réussie");
        currentIndex++;
        onStepCompleted.Invoke();

        if (currentIndex >= steps.Count)
        {
            onFeedback.Invoke("Mission terminée !");
            onScenarioFinished.Invoke();
        }
        return true;
    }
}