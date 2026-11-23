using UnityEngine;
using UnityEngine.Events;

// Chronomètre et score : -10 points par erreur, -5 points par minute, note de A à D.
public class ScenarioScore : MonoBehaviour
{
    [SerializeField] private float timeLimit = 300f;          // 5 minutes
    [SerializeField] private int penaltyPerMistake = 10;
    [SerializeField] private int penaltyPerMinute = 5;
    public UnityEvent onFinished;

    private ScenarioManager sm;
    private float elapsed;
    private int mistakes;
    private bool finished;
    private bool success;

    public float Elapsed => elapsed;
    public float Remaining => Mathf.Max(0f, timeLimit - elapsed);
    public int Mistakes => mistakes;
    public bool Success => success;
    public int Score => Mathf.Clamp(100 - mistakes * penaltyPerMistake - Mathf.FloorToInt(elapsed / 60f) * penaltyPerMinute, 0, 100);
    public string Grade => Score >= 90 ? "A" : Score >= 75 ? "B" : Score >= 50 ? "C" : "D";

    private void Start()
    {
        sm = ScenarioManager.Instance;
        if (sm == null) return;
        sm.onWrongAction.AddListener(AddMistake);
        sm.onScenarioFinished.AddListener(Win);
    }

    private void OnDestroy()
    {
        if (sm == null) return;
        sm.onWrongAction.RemoveListener(AddMistake);
        sm.onScenarioFinished.RemoveListener(Win);
    }

    private void Update()
    {
        if (finished) return;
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
        if (!ok && sm != null) sm.onFeedback.Invoke("Temps écoulé !");
        onFinished.Invoke();
    }
}
