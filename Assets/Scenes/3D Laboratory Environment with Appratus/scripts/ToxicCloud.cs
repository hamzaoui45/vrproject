using UnityEngine;

// Nuage de gaz toxique (ex. chlore après un mauvais mélange).
// Il grossit tant que la réaction dure, puis la ventilation l'évacue plus ou moins vite.
public class ToxicCloud : MonoBehaviour
{
    [SerializeField] private ParticleSystem cloud;
    [SerializeField] private float maxRate = 45f;
    [SerializeField] private float reactionTime = 12f;     // la réaction dégage du gaz pendant 12 s
    [SerializeField] private float baseClearTime = 60f;    // sans ventilation, le gaz reste longtemps

    private AudioSource fizz;
    private float level;
    private float reactionEnd;
    private bool active;

    public bool GasInAir => level > 0.05f;
    public float Level => level;   // 0..1, pour les effets sur le joueur

    private void Awake()
    {
        fizz = SoundFactory.Source3D(gameObject, SoundFactory.Noise("Réaction", 2f, 0.3f, 0.3f), true, 10f);
        if (cloud != null) cloud.Stop();
    }

    public void Release()
    {
        active = true;
        reactionEnd = Time.time + reactionTime;
        if (cloud != null) cloud.Play();
        fizz.Play();

        // Les personnes proches s'éloignent du nuage
        foreach (NPCRoam npc in FindObjectsByType<NPCRoam>(FindObjectsSortMode.None))
            npc.FleeFrom(transform.position);
    }

    private void Update()
    {
        if (!active) return;

        bool reacting = Time.time < reactionEnd;
        if (!reacting && fizz.isPlaying) fizz.Stop();

        // La ventilation accélère l'évacuation du gaz (x1 arrêtée, x2,5 normale, x6 extraction d'urgence)
        float multiplier = VentilationSystem.Instance != null ? VentilationSystem.Instance.ClearMultiplier : 1f;
        if (reacting) level = Mathf.MoveTowards(level, 1f, Time.deltaTime / 4f);
        else level = Mathf.MoveTowards(level, 0f, Time.deltaTime * multiplier / baseClearTime);

        if (cloud != null)
        {
            var emission = cloud.emission;
            emission.rateOverTime = maxRate * level;
        }

        if (!reacting && level <= 0f)
        {
            active = false;
            if (cloud != null) cloud.Stop();
            ScenarioManager.Instance?.onFeedback.Invoke("The toxic gas has been cleared");
        }
    }
}
