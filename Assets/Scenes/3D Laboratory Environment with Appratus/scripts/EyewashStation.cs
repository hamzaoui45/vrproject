using System.Collections;
using UnityEngine;

// Douche oculaire : on y amène le technicien puis on l'active pour lui rincer les yeux.
public class EyewashStation : MonoBehaviour, IInteractable
{
    [SerializeField] private ParticleSystem water;
    [SerializeField] private Transform standPoint;      // où se place la victime
    [SerializeField] private string stepId = "rincer";
    [SerializeField] private float rinseDuration = 6f;  // 15 minutes en réalité, accéléré ici

    private AudioSource sound;
    private bool rinsing;

    public Transform StandPoint => standPoint;
    public string Prompt => rinsing ? "Rinçage en cours..." : "E : activer la douche oculaire";

    private void Awake()
    {
        sound = SoundFactory.Source3D(gameObject, SoundFactory.Noise("Eau", 2f, 0.2f, 0.85f), true, 8f);
        if (water != null) water.Stop();
    }

    public void Interact()
    {
        if (rinsing) return;
        StartCoroutine(Rinse());
    }

    private IEnumerator Rinse()
    {
        rinsing = true;
        if (water != null) water.Play();
        sound.Play();

        ScenarioManager sm = ScenarioManager.Instance;
        NPCRoam victim = FindVictim();
        bool valid = victim != null && sm != null && sm.IsCurrentStep(stepId);

        if (valid) sm.onFeedback.Invoke("Rinçage des yeux... (15 minutes en réalité)");
        else if (sm != null && sm.HasStep(stepId)) sm.onFeedback.Invoke("Amenez d'abord le technicien devant la douche");

        yield return new WaitForSeconds(rinseDuration);

        if (water != null) water.Stop();
        sound.Stop();
        rinsing = false;

        if (valid)
        {
            sm.TryCompleteStep(stepId);
            victim.FinishRinse();
        }
    }

    private static NPCRoam FindVictim()
    {
        foreach (NPCRoam npc in FindObjectsByType<NPCRoam>(FindObjectsSortMode.None))
            if (npc.IsAtEyewash) return npc;
        return null;
    }
}
