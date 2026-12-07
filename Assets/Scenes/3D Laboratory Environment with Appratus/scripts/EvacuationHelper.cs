using UnityEngine;
using UnityEngine.AI;

// Aide pour les PNJ qui évacuent : si un PNJ est bloqué (porte, meuble, chemin perdu),
// on relance son chemin, puis on le fait sortir directement au point de rassemblement.
// Ainsi personne ne reste « en sécurité » au milieu du labo.
public static class EvacuationHelper
{
    // Appelée chaque frame pendant l'évacuation. Renvoie true si le PNJ a dû être placé dehors.
    public static bool KeepMoving(NavMeshAgent agent, Vector3 exit, ref float stillTime)
    {
        if (agent == null || !agent.isOnNavMesh) return false;

        // Chemin perdu : on le redemande
        if (!agent.pathPending && !agent.hasPath && Flat(agent.transform.position, exit) > 2f)
            agent.SetDestination(Sample(exit));

        bool moving = agent.velocity.sqrMagnitude > 0.04f;
        stillTime = moving ? 0f : stillTime + Time.deltaTime;

        if (stillTime > 4f && stillTime - Time.deltaTime <= 4f)
            agent.SetDestination(Sample(exit));             // 1er essai : nouveau chemin

        if (stillTime > 10f)                                 // toujours bloqué : on le sort
        {
            PlaceOutside(agent, exit);
            return true;
        }
        return false;
    }

    public static void PlaceOutside(NavMeshAgent agent, Vector3 exit)
    {
        if (agent == null) return;
        Vector2 r = Random.insideUnitCircle * 1.2f;
        Vector3 spot = Sample(exit + new Vector3(r.x, 0f, r.y));
        if (agent.isOnNavMesh) agent.Warp(spot); else agent.transform.position = spot;
        if (agent.isOnNavMesh) agent.ResetPath();
    }

    public static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

    private static Vector3 Sample(Vector3 p) =>
        NavMesh.SamplePosition(p, out NavMeshHit hit, 3f, NavMesh.AllAreas) ? hit.position : p;
}
