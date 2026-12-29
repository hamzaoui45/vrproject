using UnityEngine;

// Fuite de gaz : un nuage vert qui grossit et un sifflement.
// Fermer la vanne arrête la fuite, ouvrir la fenêtre fait partir le gaz plus vite.
public class GasLeak : MonoBehaviour
{
    [SerializeField] private ParticleSystem cloud;
    [SerializeField] private float maxRate = 35f;       // particules par seconde au maximum
    [SerializeField] private float growTime = 30f;      // temps pour atteindre le maximum
    [SerializeField] private float clearTime = 25f;     // temps pour disparaître (fenêtre fermée)
    [SerializeField] private float ventilatedClearTime = 6f;

    private AudioSource hiss;
    private bool leaking;
    private bool closed;
    private bool ventilated;
    private float level;                                 // 0 = pas de gaz, 1 = maximum

    public bool IsLeaking => leaking && !closed;
    public bool GasInAir => level > 0.05f;               // une étincelle serait dangereuse
    public float Level => level;   // 0..1, pour les effets sur le joueur

    private void Awake()
    {
        hiss = SoundFactory.Source3D(gameObject, SoundFactory.Noise("Gaz", 3f, 0.25f, 0.6f), true, 12f);
        if (cloud != null) cloud.Stop();
    }

    public void StartLeak()
    {
        if (leaking) return;
        leaking = true;
        if (cloud != null) cloud.Play();
        hiss.Play();

        // Les personnes qui travaillent près de la fuite s'éloignent
        foreach (NPCRoam npc in FindObjectsByType<NPCRoam>(FindObjectsSortMode.None))
            npc.FleeFrom(transform.position);

        ScenarioManager.Instance?.onFeedback.Invoke("Gas smell! Leak on the bench");
    }

    public bool Close()
    {
        if (!leaking || closed) return false;
        closed = true;
        hiss.Stop();
        return true;
    }

    public void Ventilate()
    {
        ventilated = true;
    }

    private void Update()
    {
        if (!leaking && level <= 0f) return;

        // Le niveau de gaz monte tant que la vanne est ouverte, puis redescend
        float target = closed ? 0f : 1f;
        float duration = closed ? (ventilated ? ventilatedClearTime : clearTime) : growTime;
        if (closed && VentilationSystem.Instance != null) duration /= VentilationSystem.Instance.ClearMultiplier * 0.5f + 0.5f;
        level = Mathf.MoveTowards(level, target, Time.deltaTime / duration);

        if (cloud != null)
        {
            var emission = cloud.emission;
            emission.rateOverTime = maxRate * level;
        }

        if (closed && level <= 0f)
        {
            leaking = false;
            if (cloud != null) cloud.Stop();
        }
    }
}
