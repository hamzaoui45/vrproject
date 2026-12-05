using UnityEngine;
using UnityEngine.AI;

// Le collègue : il travaille, puis panique pendant l'urgence (court dans tous les sens ou se fige).
// Le joueur doit le rassurer pour qu'il rejoigne la sortie. Il est compté au point de rassemblement.
[RequireComponent(typeof(NavMeshAgent))]
public class PanickedColleague : MonoBehaviour, IInteractable, IEvacuee
{
    private enum State { Working, Panic, Frozen, Evacuating, Safe }

    [SerializeField] private Transform exitPoint;
    [SerializeField] private float panicRadius = 4f;
    [SerializeField] private float runMultiplier = 2f;
    [SerializeField] private float freezeChance = 0.35f;
    [SerializeField] private string displayName = "votre collègue";

    private NavMeshAgent agent;
    private NPCAnimator npcAnimator;
    private State state = State.Working;
    private float timer;
    private float walkSpeed;
    private Vector3 home;
    private bool warned;
    private NPCVoice voice;
    private float nextShout;

    public string DisplayName => displayName;
    public bool MustEvacuate => state != State.Working;
    public bool IsSafe => state == State.Safe;

    public string Prompt => state == State.Panic || state == State.Frozen
        ? "E : rassurer le collègue et l'envoyer à la sortie" : null;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        npcAnimator = GetComponent<NPCAnimator>();
        voice = GetComponent<NPCVoice>();
        walkSpeed = agent.speed;
        home = transform.position;
    }

    public void Panic()
    {
        if (state != State.Working) return;
        state = State.Panic;
        RunSomewhere();
        if (voice != null) voice.Say("panique", true);
        nextShout = Time.time + Random.Range(5f, 8f);
    }

    public void Interact()
    {
        if (state != State.Panic && state != State.Frozen) return;

        // Rassuré : il marche calmement vers la sortie
        state = State.Evacuating;
        agent.speed = walkSpeed * 1.2f;
        Vector3 target = exitPoint != null ? exitPoint.position + Random.insideUnitSphere * 1.2f : home;
        if (NavMesh.SamplePosition(target, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            agent.SetDestination(hit.position);

        ScenarioManager sm = ScenarioManager.Instance;
        if (sm != null)
        {
            sm.Log("Collègue rassuré et envoyé vers la sortie", true);
            sm.onFeedback.Invoke("Collègue : « D'accord, je sors ! »");
            if (voice != null) voice.Say("rassure", true);
        }
        timer = 0f;
    }

    private void Update()
    {
        timer += Time.deltaTime;

        // Il crie régulièrement tant qu'on ne l'a pas rassuré
        if ((state == State.Panic || state == State.Frozen) && voice != null && Time.time >= nextShout)
        {
            voice.Say(SmokeLayer.Level > 0.3f ? "fumee" : "panique");
            nextShout = Time.time + Random.Range(6f, 10f);
        }

        switch (state)
        {
            case State.Panic:
                if (!warned && timer > 1.5f)
                {
                    warned = true;
                    ScenarioManager.Instance?.onFeedback.Invoke("Votre collègue est paniqué ! Allez le rassurer");
                }
                if (HasArrived() || timer > 3.5f)
                {
                    // Il se fige parfois, sinon il repart dans une autre direction
                    if (Random.value < freezeChance)
                    {
                        agent.ResetPath();
                        state = State.Frozen;
                        timer = 0f;
                    }
                    else RunSomewhere();
                }
                break;

            case State.Frozen:
                if (timer > 2.5f)
                {
                    state = State.Panic;
                    RunSomewhere();
                }
                break;

            case State.Evacuating:
                if (HasArrived() || timer > 60f)
                {
                    agent.ResetPath();
                    state = State.Safe;
                    if (voice != null) voice.Say("merci", true);
                }
                break;
        }
    }

    private void RunSomewhere()
    {
        timer = 0f;
        agent.speed = walkSpeed * runMultiplier;
        for (int i = 0; i < 10; i++)
        {
            Vector3 random = home + Random.insideUnitSphere * panicRadius;
            if (NavMesh.SamplePosition(random, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
                return;
            }
        }
    }

    private bool HasArrived()
    {
        if (agent.pathPending) return false;
        return agent.remainingDistance <= agent.stoppingDistance + 0.1f;
    }

    // Reçoit l'Animation Event du clip partagé avec le technicien (sinon Unity affiche une erreur)
    public void OnDropFlask() { }
}
