using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Le chef d'orchestre de la simulation.
// - Journée de travail : badge, vestiaire, ventilation, réserve, expérience sous la hotte...
//   puis une urgence arrive : provoquée par un NPC (au hasard) ou par le joueur (mauvais mélange).
// - Exercice : on lance directement une urgence choisie sur le panneau.
public class ScenarioDirector : MonoBehaviour
{
    [Header("Scénarios")]
    [SerializeField] private ScenarioDefinition workday;
    [SerializeField] private ScenarioDefinition freeLab;      // expérience libre (bouton FREE EXPERIMENT)
    [SerializeField] private List<ScenarioDefinition> scenarios = new List<ScenarioDefinition>();   // urgences possibles
    [SerializeField] private Vector2 emergencyDelay = new Vector2(30f, 75f);   // après l'entrée au labo
    [SerializeField] private string labEntryStep = "badge_labo";

    [Header("Personnages")]
    [SerializeField] private NPCRoam technician;
    [SerializeField] private PanickedColleague colleague;

    [Header("Dangers")]
    [SerializeField] private LabAccident accident;
    [SerializeField] private GameObject[] fireObjects;
    [SerializeField] private GasLeak gasLeak;
    [SerializeField] private ElectricalFault electricalFault;
    [SerializeField] private Vector2 incidentDelay = new Vector2(3f, 7f);

    [Header("Incendie : réalisme")]
    [SerializeField, Range(0f, 1f)] private float electricalFireChance = 0.5f;   // feu électrique (CO2) ou de solvant (poudre)
    [SerializeField, Range(0f, 1f)] private float blockedExitChance = 0.5f;      // la porte du labo est bloquée par la fumée
    [SerializeField] private float blockAfter = 15f;
    [SerializeField] private SlidingDoor mainLabDoor;
    [SerializeField] private GameObject blockedPath;                              // fumée/flammes devant la porte du labo
    [SerializeField] private Transform electricalFireSpot;

    public static bool ForceElectrical, ForceBlocked;   // utilisés par les tests automatiques

    [Header("Panneau d'accueil")]
    [SerializeField] private GameObject buttons;
    [SerializeField] private TMP_Text boardTitle;
    [SerializeField] private TMP_Text boardText;

    private bool started;
    private bool emergencyStarted;
    private float emergencyAt = -1f;

    public IReadOnlyList<ScenarioDefinition> Scenarios => scenarios;

    private void Awake()
    {
        if (accident != null) accident.enabled = false;
        SetActive(fireObjects, false);
        if (blockedPath != null) blockedPath.SetActive(false);
    }

    private void Start()
    {
        ScenarioManager.Instance.onStepCompleted.AddListener(OnStep);
    }

    // ---------- Choix sur le panneau ----------

    public void StartWorkday()
    {
        if (started || workday == null) return;
        started = true;
        ScenarioManager.Instance.LoadScenario(workday);
        ShowOnBoard(workday);
    }

    // Expérience libre : toutes les portes ouvertes, on prend les produits qu'on veut et on les mélange
    // à la hotte ; un mélange dangereux déclenche au hasard gaz toxique, incendie ou explosion.
    public void StartFreeLab()
    {
        if (started || freeLab == null) return;
        started = true;
        MixingStation.FreeMode = true;
        ScenarioManager.Instance.LoadScenario(freeLab);
        ShowOnBoard(freeLab);
        SlidingDoor.ReleaseAll();
    }

    // index = -1 : exercice tiré au hasard
    public void StartDrill(int index)
    {
        if (started || scenarios.Count == 0) return;
        started = true;
        if (index < 0 || index >= scenarios.Count) index = Random.Range(0, scenarios.Count);

        ScenarioDefinition scenario = scenarios[index];
        ScenarioManager.Instance.LoadScenario(scenario);
        ShowOnBoard(scenario);
        SlidingDoor.ReleaseAll();   // exercice : toutes les portes sont ouvertes
        BeginEmergency(scenario);
    }

    // ---------- Pendant la journée ----------

    private void OnStep()
    {
        ScenarioManager sm = ScenarioManager.Instance;
        if (emergencyStarted || sm.Current != workday) return;

        // Dès que le joueur entre au labo, une urgence est programmée à un moment imprévisible
        if (emergencyAt < 0f && sm.IsDone(labEntryStep))
            emergencyAt = Time.time + Random.Range(emergencyDelay.x, emergencyDelay.y);

        // Travail terminé avant l'urgence : elle arrive un peu plus tard
        if (sm.CompletedSteps >= sm.Steps.Count)
            emergencyAt = Mathf.Min(emergencyAt < 0f ? float.MaxValue : emergencyAt, Time.time + Random.Range(6f, 14f));
    }

    private void Update()
    {
        if (!emergencyStarted && emergencyAt > 0f && Time.time >= emergencyAt)
            TriggerEmergency(scenarios[Random.Range(0, scenarios.Count)]);
    }

    private bool playerCaused;

    // Urgence provoquée par le joueur à la hotte (ex. éthanol chauffé) : pas d'accident du technicien,
    // le feu est déjà allumé là où le joueur l'a provoqué
    public void TriggerPlayerEmergency(ScenarioDefinition scenario)
    {
        playerCaused = true;
        TriggerEmergency(scenario);
    }

    // Urgence pendant la journée : par un NPC (Update) ou par le joueur (MixingStation)
    public void TriggerEmergency(ScenarioDefinition scenario)
    {
        if (emergencyStarted) return;
        ScenarioManager.Instance.SwitchTo(scenario);
        ShowOnBoard(scenario);
        BeginEmergency(scenario);
    }

    private void BeginEmergency(ScenarioDefinition scenario)
    {
        emergencyStarted = true;
        SetActive(fireObjects, scenario.hazard == ScenarioDefinition.Hazard.Fire);
        StartCoroutine(RunIncident(scenario.hazard));
    }

    private IEnumerator RunIncident(ScenarioDefinition.Hazard hazard)
    {
        switch (hazard)
        {
            case ScenarioDefinition.Hazard.ChemicalSpill:
                // Le technicien va travailler et renverse l'erlenmeyer (flaque)
                if (accident != null) accident.enabled = true;
                yield return WaitForPuddle(25f);
                break;

            case ScenarioDefinition.Hazard.Fire:
            {
                // Feu de solvant (extincteur à poudre) ou feu électrique sur un appareil (extincteur CO2)
                if (playerCaused)
                {
                    FireHazard.NextClass = FireHazard.FireClass.Solvent;
                    if (ForceBlocked || Random.value < blockedExitChance) StartCoroutine(BlockMainExit());
                    break;
                }
                bool electrical = ForceElectrical || Random.value < electricalFireChance;
                FireHazard.NextClass = electrical ? FireHazard.FireClass.Electrical : FireHazard.FireClass.Solvent;
                FireHazard.ElectricalSpot = electrical && electricalFireSpot != null ? electricalFireSpot.position : (Vector3?)null;
                if (accident != null) accident.enabled = true;
                yield return WaitForPuddle(25f);
                if (ForceBlocked || Random.value < blockedExitChance) StartCoroutine(BlockMainExit());
                break;
            }

            case ScenarioDefinition.Hazard.GasLeak:
                yield return new WaitForSeconds(Random.Range(incidentDelay.x, incidentDelay.y));
                if (gasLeak != null) gasLeak.StartLeak();
                if (technician != null) technician.EvacuateNow();
                break;

            case ScenarioDefinition.Hazard.Electrical:
                yield return new WaitForSeconds(Random.Range(incidentDelay.x, incidentDelay.y));
                if (electricalFault != null) electricalFault.StartFault();
                if (technician != null) technician.EvacuateNow();
                break;

            case ScenarioDefinition.Hazard.ToxicRelease:
                // Le nuage est déjà lancé par la hotte : tout le monde doit sortir
                if (technician != null) technician.EvacuateNow();
                break;

            case ScenarioDefinition.Hazard.EyeSplash:
                yield return new WaitForSeconds(Random.Range(incidentDelay.x, incidentDelay.y));
                if (technician != null) technician.SufferEyeSplash();
                yield break;   // pas d'évacuation générale
        }

        // Évacuation : les portes se déverrouillent et le collègue panique
        SlidingDoor.ReleaseAll();
        yield return new WaitForSeconds(2f);
        if (colleague != null) colleague.Panic();
    }

    // La fumée envahit le couloir devant la porte du labo : il faut prendre l'issue de secours du labo
    private IEnumerator BlockMainExit()
    {
        yield return new WaitForSeconds(blockAfter);
        if (!FireHazard.AnyBurning && FireHazard.FireStartTime > 0f) yield break;   // déjà éteint
        if (blockedPath != null) blockedPath.SetActive(true);
        if (mainLabDoor != null) mainLabDoor.Block(true);
        ScenarioManager.Instance?.onFeedback.Invoke("Lab door blocked by smoke! Use the lab emergency exit (west wall)");
        ScenarioManager.Instance?.Log("Main exit blocked: evacuated through the emergency exit", true);
    }

    private IEnumerator WaitForPuddle(float timeout)
    {
        float t = 0f;
        while (t < timeout && FindAnyObjectByType<ToxicPuddle>() == null)
        {
            t += Time.deltaTime;
            yield return null;
        }
    }

    private void ShowOnBoard(ScenarioDefinition scenario)
    {
        if (buttons != null) buttons.SetActive(false);
        if (boardTitle != null) boardTitle.text = scenario.title;
        if (boardText != null) boardText.text = scenario.briefing;
    }

    private static void SetActive(GameObject[] objects, bool active)
    {
        if (objects == null) return;
        foreach (GameObject go in objects)
            if (go != null) go.SetActive(active);
    }
}
