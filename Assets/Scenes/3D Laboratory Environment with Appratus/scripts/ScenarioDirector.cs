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
            case ScenarioDefinition.Hazard.Fire:
                // Le technicien va travailler et renverse l'erlenmeyer (flaque, et feu si activé)
                if (accident != null) accident.enabled = true;
                yield return WaitForPuddle(25f);
                break;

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
