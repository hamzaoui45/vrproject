using UnityEngine;
using UnityEngine.Events;

public class AlarmButton : MonoBehaviour, IInteractable
{
    [SerializeField] private string stepId = "alarme";
    [SerializeField] private Transform alarmLight;
    [SerializeField] private float spinSpeed = 180f;
    public UnityEvent onPressed;
    public UnityEvent onStopped;

    AudioSource audioSource;
    bool ringing;

    public string Prompt => ringing ? "E : éteindre l'alarme" : "E : déclencher l'alarme";

    void Awake()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.clip = CreateSirenClip();
        audioSource.loop = true;
        audioSource.spatialBlend = 0f;

        if (alarmLight != null) alarmLight.gameObject.SetActive(false);
    }

    // On s'abonne au scénario : quand une étape est terminée, on vérifie si c'est le tour de l'alarme
    void Start()
    {
        if (ScenarioManager.Instance != null)
            ScenarioManager.Instance.onStepCompleted.AddListener(CheckScenarioStep);
    }

    void OnDestroy()
    {
        if (ScenarioManager.Instance != null)
            ScenarioManager.Instance.onStepCompleted.RemoveListener(CheckScenarioStep);
    }

    // E allume / éteint l'alarme à tout moment
    public void Interact()
    {
        if (ringing) StopAlarm();
        else StartAlarm();
    }

    // L'étape « Déclencher l'alarme » est validée si l'alarme sonne au bon moment du scénario
    void CheckScenarioStep()
    {
        ScenarioManager sm = ScenarioManager.Instance;
        if (ringing && sm != null && sm.IsCurrentStep(stepId))
            sm.TryCompleteStep(stepId);
    }

    void StartAlarm()
    {
        ringing = true;
        if (alarmLight != null) alarmLight.gameObject.SetActive(true);
        audioSource.Play();
        onPressed.Invoke();

        // Si c'est le bon moment du scénario, l'étape est validée tout de suite
        CheckScenarioStep();
    }

    void StopAlarm()
    {
        ringing = false;
        audioSource.Stop();
        if (alarmLight != null) alarmLight.gameObject.SetActive(false);
        onStopped.Invoke();
    }

    void Update()
    {
        if (ringing && alarmLight != null)
            alarmLight.Rotate(0, spinSpeed * Time.deltaTime, 0);
    }

    AudioClip CreateSirenClip()
    {
        int sampleRate = 44100;
        int samples = sampleRate * 2;
        float[] data = new float[samples];
        float phase = 0f;

        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            float freq = 900f + 300f * Mathf.Sin(2f * Mathf.PI * t);
            phase += 2f * Mathf.PI * freq / sampleRate;
            data[i] = Mathf.Sin(phase) * 0.3f;
        }

        AudioClip clip = AudioClip.Create("Siren", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}