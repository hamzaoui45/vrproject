using UnityEngine;
using UnityEngine.Events;

public class AlarmButton : MonoBehaviour, IInteractable
{
    public Transform alarmLight;
    public float spinSpeed = 180f;
    public UnityEvent onPressed;

    AudioSource audioSource;
    bool ringing;

    public string Prompt => ringing ? "Alarme déclenchée" : "E : déclencher l'alarme";

    void Awake()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.clip = CreateSirenClip();
        audioSource.loop = true;
        audioSource.spatialBlend = 0f;

        if (alarmLight != null) alarmLight.gameObject.SetActive(false);
    }

    public void Interact()
    {
        if (ringing) return;
        ringing = true;

        if (alarmLight != null) alarmLight.gameObject.SetActive(true);
        audioSource.Play();
        onPressed.Invoke();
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