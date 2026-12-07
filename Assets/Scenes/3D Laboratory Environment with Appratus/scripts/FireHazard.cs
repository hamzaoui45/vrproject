using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Départ de feu. Le joueur doit l'éteindre avec le BON extincteur :
//  - feu électrique (appareil sous tension)  -> extincteur CO2
//  - autre feu (solvant, papier, plastique)    -> extincteur à poudre
// Si on attend trop, le feu se propage (nouveaux foyers autour).
public class FireHazard : MonoBehaviour
{
    public enum FireClass { Solvent, Electrical }

    [SerializeField] private ParticleSystem flames;
    [SerializeField] private Light fireLight;
    [SerializeField] private ParticleSystem smoke;      // fumée noire qui monte au plafond
    [SerializeField] private float igniteDelay = 6f;     // le feu démarre quelques secondes après la fuite
    [SerializeField] private float health = 3f;          // secondes de jet nécessaires pour l'éteindre
    [SerializeField] private string stepId = "eteindre";
    [SerializeField] private float spillOffset = 0.8f;   // distance entre la flaque et le feu

    [Header("Propagation")]
    [SerializeField] private float spreadInterval = 22f; // un nouveau foyer toutes les 22 s si personne n'éteint
    [SerializeField] private int maxFires = 4;
    [SerializeField] private Vector2 spreadDistance = new Vector2(1.2f, 2.2f);

    private static readonly List<FireHazard> all = new List<FireHazard>();
    public static FireClass CurrentClass { get; set; } = FireClass.Solvent;
    public static bool AnyBurning { get { foreach (var f in all) if (f != null && f.burning) return true; return false; } }
    public static int BurningCount { get { int n = 0; foreach (var f in all) if (f != null && f.burning) n++; return n; } }
    public static float FireStartTime { get; private set; } = -1f;
    // Choisis par le directeur avant l'accident : type du prochain feu et, si électrique, l'appareil qui brûle
    public static FireClass NextClass = FireClass.Solvent;
    public static Vector3? ElectricalSpot;
    public static bool SpreadStopped;      // tâche « éteindre » passée : le feu ne grandit plus

    // Nouvelle partie : on remet l'état partagé à zéro
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { all.Clear(); CurrentClass = FireClass.Solvent; FireStartTime = -1f; NextClass = FireClass.Solvent; ElectricalSpot = null; SpreadStopped = false; }

    private float startHealth;
    private float lightIntensity;
    private bool burning;
    private bool extinguished;
    private bool isSpread;                 // foyer secondaire
    private float nextSpread;
    private float lastSprayed;
    private float wrongWarned = -10f;

    public bool IsBurning => burning;

    private void Awake()
    {
        startHealth = health;
        if (fireLight != null) lightIntensity = fireLight.intensity;
        SetVisible(false);
        all.Add(this);
    }

    private void Start()
    {
        if (ScenarioManager.Instance != null)
        {
            ScenarioManager.Instance.onStepCompleted.AddListener(CheckScenarioStep);
            ScenarioManager.Instance.onStepSkipped.AddListener(OnSkipped);
        }
    }

    private void OnSkipped(string id)
    {
        if (id == stepId.Trim().ToLowerInvariant()) SpreadStopped = true;
    }

    private void OnDestroy()
    {
        all.Remove(this);
        if (ScenarioManager.Instance != null)
        {
            ScenarioManager.Instance.onStepCompleted.RemoveListener(CheckScenarioStep);
            ScenarioManager.Instance.onStepSkipped.RemoveListener(OnSkipped);
        }
    }

    // Branchée dans l'Inspector sur l'événement onBroken de l'erlenmeyer (feu de solvant)
    public void Ignite()
    {
        if (burning || extinguished) return;
        if (!isActiveAndEnabled) return;   // feu désactivé dans la scène

        // Le feu démarre à côté de la flaque, posé sur le NavMesh (le sol)
        ToxicPuddle puddle = FindAnyObjectByType<ToxicPuddle>();
        if (NextClass == FireClass.Electrical && ElectricalSpot.HasValue)
        {
            // Le produit renversé atteint un appareil sous tension : feu électrique à ses pieds
            Vector3 target = ElectricalSpot.Value;
            if (NavMesh.SamplePosition(target, out NavMeshHit hit, 2.5f, NavMesh.AllAreas)) target = hit.position;
            transform.position = target;
        }
        else if (puddle != null)
        {
            Vector3 target = puddle.transform.position + Vector3.right * spillOffset;
            if (NavMesh.SamplePosition(target, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                target = hit.position;
            transform.position = target;
        }
        CurrentClass = NextClass;
        Invoke(nameof(StartFire), igniteDelay);
    }

    // Feu électrique : un appareil sous tension prend feu (lancé par le directeur)
    public void IgniteAt(Vector3 position, FireClass fireClass, float delay)
    {
        if (burning || extinguished || !isActiveAndEnabled) return;
        transform.position = position;
        CurrentClass = fireClass;
        Invoke(nameof(StartFire), delay);
    }

    private void StartFire()
    {
        burning = true;
        SetVisible(true);
        nextSpread = Time.time + spreadInterval;
        lastSprayed = -100f;
        if (!isSpread && FireStartTime < 0f) FireStartTime = Time.time;
        if (!isSpread) SpreadStopped = false;
        if (!isSpread && ScenarioManager.Instance != null)
            ScenarioManager.Instance.onFeedback.Invoke(CurrentClass == FireClass.Electrical
                ? "Electrical fire! Use the CO2 extinguisher, stay low"
                : "Solvent fire! Use the powder extinguisher, stay below the smoke");
    }

    private void Update()
    {
        if (!burning || isSpread) return;
        // Pas de propagation pendant qu'on l'arrose avec le bon extincteur
        if (Time.time - lastSprayed < 1.5f) { nextSpread = Time.time + spreadInterval * 0.5f; return; }
        if (Time.time < nextSpread) return;
        nextSpread = Time.time + spreadInterval;
        if (BurningCount < maxFires && !SpreadStopped) Spread();
    }

    private void Spread()
    {
        for (int i = 0; i < 8; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized * Random.Range(spreadDistance.x, spreadDistance.y);
            Vector3 p = transform.position + new Vector3(dir.x, 0f, dir.y);
            if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 0.8f, NavMesh.AllAreas)) continue;
            bool tooClose = false;
            foreach (var f in all) if (f != null && f.burning && Vector3.Distance(f.transform.position, hit.position) < 0.9f) tooClose = true;
            if (tooClose) continue;

            GameObject clone = Instantiate(gameObject, hit.position, transform.rotation, transform.parent);
            clone.name = name + " (propagation)";
            FireHazard child = clone.GetComponent<FireHazard>();
            child.isSpread = true;
            child.health = startHealth * 0.8f;
            child.startHealth = child.health;
            child.StartFire();
            ScenarioManager.Instance?.onFeedback.Invoke("The fire is spreading! (" + BurningCount + " fires)");
            return;
        }
    }

    // Appelée par l'extincteur tant que le jet touche le feu
    public void Spray(float amount, FireExtinguisher.Agent agent)
    {
        if (!burning) return;

        bool right = CurrentClass == FireClass.Electrical ? agent == FireExtinguisher.Agent.CO2 : agent == FireExtinguisher.Agent.Powder;
        if (!right)
        {
            // Mauvais extincteur : le feu ne recule pas, erreur comptée une fois
            if (Time.time - wrongWarned > 6f)
            {
                wrongWarned = Time.time;
                ScenarioManager.Instance?.ReportMistake(CurrentClass == FireClass.Electrical
                    ? "Wrong extinguisher! On an electrical fire, use CO2"
                    : "Wrong extinguisher! On this fire, use the powder extinguisher");
            }
            return;
        }

        lastSprayed = Time.time;
        health -= amount;
        float ratio = Mathf.Clamp01(health / startHealth);
        flames.transform.localScale = Vector3.one * Mathf.Lerp(0.3f, 1f, ratio);
        if (fireLight != null) fireLight.intensity = lightIntensity * ratio;

        if (health <= 0f) PutOut();
    }

    // Compatibilité (anciens appels sans agent)
    public void Spray(float amount) => Spray(amount, CurrentClass == FireClass.Electrical ? FireExtinguisher.Agent.CO2 : FireExtinguisher.Agent.Powder);

    private void PutOut()
    {
        burning = false;
        extinguished = true;
        SetVisible(false);
        if (ScenarioManager.Instance != null)
            ScenarioManager.Instance.onFeedback.Invoke(AnyBurning ? "Fire out, still burning: " + BurningCount : "Fire out");
        foreach (var f in all) if (f != null) f.CheckScenarioStep();
    }

    // L'étape est validée quand TOUS les foyers sont éteints et que c'est son tour dans le scénario
    private void CheckScenarioStep()
    {
        ScenarioManager sm = ScenarioManager.Instance;
        if (extinguished && !isSpread && !AnyBurning && sm != null && sm.IsCurrentStep(stepId))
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
