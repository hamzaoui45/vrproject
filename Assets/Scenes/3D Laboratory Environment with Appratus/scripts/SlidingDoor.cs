using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Porte coulissante. Elle s'ouvre :
// - avec un badge (lecteur de badge) si elle est sécurisée,
// - toute seule quand quelqu'un approche si elle ne l'est pas,
// - toujours pour les NPC (ils ont leur badge),
// - et elle reste ouverte pendant une urgence (déverrouillage de sécurité).
public class SlidingDoor : MonoBehaviour
{
    private static readonly List<SlidingDoor> all = new List<SlidingDoor>();

    [SerializeField] private Transform panel;
    [SerializeField] private Vector3 openOffset = new Vector3(1.3f, 0f, 0f);   // déplacement local du battant
    [SerializeField] private bool requiresBadge;
    [SerializeField] private float openTime = 5f;
    [SerializeField] private float speed = 1.6f;
    [SerializeField] private float detectRadius = 1.8f;

    private Vector3 closedPosition;
    private float openUntil;
    private bool emergencyOpen;
    private bool wasOpen;
    private float nextScan;
    private bool someoneNear;
    private AudioSource sound;
    private NavMeshAgent[] agents;
    private bool blocked;
    private NavMeshObstacle obstacle;

    public bool IsBlocked => blocked;

    // Passage bloqué (fumée / feu) : la porte reste fermée et les PNJ passent ailleurs
    public void Block(bool value)
    {
        blocked = value;
        if (obstacle == null)
        {
            obstacle = gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.size = new Vector3(2.2f, 2.4f, 1.2f);
            obstacle.center = new Vector3(0f, 1.2f, 0f);
            obstacle.carving = true;
        }
        obstacle.enabled = value;
    }

    public bool RequiresBadge => requiresBadge;

    private void Awake()
    {
        closedPosition = panel.localPosition;
        sound = SoundFactory.Source3D(gameObject, SoundFactory.Noise("Porte", 0.6f, 0.15f, 0.9f), false, 8f);
    }

    private void OnEnable() { all.Add(this); }
    private void OnDisable() { all.Remove(this); }

    private void Start()
    {
        agents = FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None);
    }

    // Lecteur de badge accepté
    public void OpenFor(float seconds)
    {
        openUntil = Time.time + seconds;
    }

    // Alarme / urgence : toutes les portes restent ouvertes pour l'évacuation
    public static void ReleaseAll()
    {
        foreach (SlidingDoor door in all) door.emergencyOpen = true;
    }

    private void Update()
    {
        if (Time.time >= nextScan)
        {
            nextScan = Time.time + 0.25f;
            someoneNear = AgentNear() || (!requiresBadge && PlayerNear());
        }

        bool open = !blocked && (emergencyOpen || Time.time < openUntil || someoneNear);
        if (open && !wasOpen) sound.Play();
        wasOpen = open;

        Vector3 target = open ? closedPosition + openOffset : closedPosition;
        panel.localPosition = Vector3.MoveTowards(panel.localPosition, target, speed * Time.deltaTime);
    }

    private bool PlayerNear()
    {
        Camera cam = Camera.main;
        return cam != null && FlatDistance(cam.transform.position) < detectRadius;
    }

    private bool AgentNear()
    {
        if (agents == null) return false;
        foreach (NavMeshAgent agent in agents)
            if (agent != null && agent.isActiveAndEnabled && FlatDistance(agent.transform.position) < detectRadius) return true;
        return false;
    }

    private float FlatDistance(Vector3 point)
    {
        Vector3 offset = point - transform.position;
        offset.y = 0f;
        return offset.magnitude;
    }
}
