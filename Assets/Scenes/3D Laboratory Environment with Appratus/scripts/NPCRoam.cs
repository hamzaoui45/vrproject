using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class NPCRoam : MonoBehaviour
{
    public float roamRadius = 8f;
    public float waitTime = 2f;

    NavMeshAgent agent;
    float timer;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
    }

    void Start()
    {
        GoToRandomPoint();
    }

    void Update()
    {
        if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.1f)
        {
            timer += Time.deltaTime;
            if (timer >= waitTime)
            {
                GoToRandomPoint();
                timer = 0;
            }
        }
    }

    void GoToRandomPoint()
    {
        for (int i = 0; i < 10; i++)
        {
            Vector3 random = transform.position + Random.insideUnitSphere * roamRadius;
            if (NavMesh.SamplePosition(random, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
                return;
            }
        }
    }
}