using UnityEngine;
using UnityEngine.AI;

// Départ de feu provoqué par la fuite. Le joueur doit l'éteindre avec l'extincteur.
public class FireHazard : MonoBehaviour
{
    [SerializeField] private ParticleSystem flames;
    [SerializeField] private Light fireLight;
    [SerializeField] private ParticleSystem smoke;      // fumée noire qui monte au plafond
    [SerializeField] private float igniteDelay = 6f;     // le feu démarre quelques secondes après la fuite
    [SerializeField] private float health = 3f;          // secondes de jet nécessaires pour l'éteindre
    [SerializeField] private string stepId = "eteindre";
    [SerializeField] private float spillOffset = 0.8f;   // distance entre la flaque et le feu

    private float startHealth;
    private float lightIntensity;
    private bool burning;
    private bool extinguished;

    public bool IsBurning => burning;

    private void Awake()
    {
        startHealth = health;
        if (fireLight != null) lightIntensity = fireLight.intensity;
        SetVisible(false);
    }

    private void Start()
    {
        if (ScenarioManager.Instance != null)
            ScenarioManager.Instance.onStepCompleted.AddListener(CheckScenarioStep);
    }

    private void OnDestroy()
    {
        if (ScenarioManager.Instance != null)
            ScenarioManager.Instance.onStepCompleted.RemoveListener(CheckScenarioStep);
    }

    // Branchée dans l'Inspector sur l'événement onBroken de l'erlenmeyer
    public void Ignite()
    {
        if (burning || extinguished) return;
        if (!isActiveAndEnabled) return;   // feu désactivé dans la scène

        // Le feu démarre à côté de la flaque, posé sur le NavMesh (le sol)
        ToxicPuddle puddle = FindAnyObjectByType<ToxicPuddle>();
        if (puddle != null)
        {
            Vector3 target = puddle.transform.position + Vector3.right * spillOffset;
            if (NavMesh.SamplePosition(target, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                target = hit.position;
            transform.position = target;
        }

        Invoke(nameof(StartFire), igniteDelay);
    }

    private void StartFire()
    {
        burning = true;
        SetVisible(true);
        if (ScenarioManager.Instance != null)
            ScenarioManager.Instance.onFeedback.Invoke("Départ de feu ! Restez bas sous la fumée");
    }

    // Appelée par l'extincteur tant que le jet touche le feu
    public void Spray(float amount)
    {
        if (!burning) return;

        health -= amount;
        float ratio = Mathf.Clamp01(health / startHealth);
        flames.transform.localScale = Vector3.one * Mathf.Lerp(0.3f, 1f, ratio);
        if (fireLight != null) fireLight.intensity = lightIntensity * ratio;

        if (health <= 0f) PutOut();
    }

    private void PutOut()
    {
        burning = false;
        extinguished = true;
        SetVisible(false);
        if (ScenarioManager.Instance != null)
            ScenarioManager.Instance.onFeedback.Invoke("Feu éteint");
        CheckScenarioStep();
    }

    // L'étape est validée dès que le feu est éteint et que c'est son tour dans le scénario
    private void CheckScenarioStep()
    {
        ScenarioManager sm = ScenarioManager.Instance;
        if (extinguished && sm != null && sm.IsCurrentStep(stepId))
            sm.TryCompleteStep(stepId);
    }

    private void SetVisible(bool visible)
    {
        if (flames != null)
        {
            if (visible) flames.Play();
            else flames.Stop();
        }
        if (fireLight != null) fireLight.enabled = visible;
        if (smoke != null)
        {
            if (visible) smoke.Play();
            else smoke.Stop();   // la fumée déjà émise se dissipe doucement
        }
    }
}
