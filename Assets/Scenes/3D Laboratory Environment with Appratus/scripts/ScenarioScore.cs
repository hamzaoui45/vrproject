using UnityEngine;
using UnityEngine.Events;

// Chronomètre et score : -10 points par erreur, -5 points par minute, note de A à D.
public class ScenarioScore : MonoBehaviour
{
    [SerializeField] private float timeLimit = 300f;          // remplacé par celui du scénario choisi
    [SerializeField] private int penaltyPerMistake = 10;
    [SerializeField] private int penaltyPerMinute = 5;
    [SerializeField] private int penaltyPerSkip = 15;          // tâche passée sans la faire
    public UnityEvent onFinished;

    private ScenarioManager sm;
    private float elapsed;
    private int mistakes;
    private bool finished;
    private bool success;

    public float Elapsed => elapsed;
    public float Remaining => Mathf.Max(0f, timeLimit - elapsed);
    public int Mistakes => mistakes;
    public int Skips => sm != null ? sm.SkippedCount : 0;
    public int PenaltyPerSkip => penaltyPerSkip;
    public bool Success => success;
    public int Score => Mathf.Clamp(100 - mistakes * penaltyPerMistake - Skips * penaltyPerSkip - Mathf.FloorToInt(elapsed / 60f) * penaltyPerMinute, 0, 100);
    public string Grade => Score >= 90 ? "A" : Score >= 75 ? "B" : Score >= 50 ? "C" : "D";

    private void Start()
    {
        sm = ScenarioManager.Instance;
        if (sm == null) return;
        sm.onScenarioStarted.AddListener(Restart);
        sm.onWrongAction.AddListener(AddMistake);
        sm.onScenarioFinished.AddListener(Win);
        if (sm.Current != null) timeLimit = sm.Current.timeLimit;
    }

    private void OnDestroy()
    {
        if (sm == null) return;
        sm.onScenarioStarted.RemoveListener(Restart);
        sm.onWrongAction.RemoveListener(AddMistake);
        sm.onScenarioFinished.RemoveListener(Win);
    }

    // Nouveau scénario : on remet le chrono à zéro avec la durée du scénario
    private void Restart()
    {
        if (sm.Current != null) timeLimit = sm.Current.timeLimit;
        elapsed = 0f;
        if (!sm.ContinuingSession) mistakes = 0;   // les erreurs de la journée comptent aussi
        finished = false;
        success = false;
    }

    private void Update()
    {
        if (finished || sm == null || !sm.Running) return;
        if (sm.Current != null && sm.Current.isWorkday) return;   // pas de chrono pendant le travail normal
        elapsed += Time.deltaTime;
        if (elapsed >= timeLimit) End(false);
    }

    private void AddMistake()
    {
        if (!finished) mistakes++;
    }

    private void Win()
    {
        End(true);
    }

    private void End(bool ok)
    {
        if (finished) return;
        finished = true;
        success = ok;
        if (!ok && sm != null)
        {
            sm.Log("Time's up", false);
            sm.onFeedback.Invoke("Time's up!");
        }
        onFinished.Invoke();
    }
}
