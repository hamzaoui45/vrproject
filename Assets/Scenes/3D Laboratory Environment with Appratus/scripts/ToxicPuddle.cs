using UnityEngine;
using UnityEngine.AI;

// Flaque toxique créée quand l'erlenmeyer se casse.
// Elle s'étale, prévient le joueur s'il entre dedans, et les NPC la contournent (NavMesh Obstacle).
[RequireComponent(typeof(BoxCollider))]
public class ToxicPuddle : MonoBehaviour
{
    [SerializeField] private Transform visual;              // le disque de liquide (enfant)
    [SerializeField] private float startSize = 0.2f;
    [SerializeField] private float maxSize = 2.5f;
    [SerializeField] private float spreadSpeed = 0.4f;      // mètres par seconde
    [SerializeField] private int requiredEquipment = 3;     // lunettes + gants + blouse
    [SerializeField] private NavMeshObstacle obstacle;      // ajouté dans l'Inspector, Carve coché

    private BoxCollider zone;
    private float size;

    private void Awake()
    {
        zone = GetComponent<BoxCollider>();
        zone.isTrigger = true;   // zone de détection : le joueur la traverse
    }

    private void Start()
    {
        size = startSize;
        ApplySize();

        // Les NPC présents dans la scène réagissent à la fuite (fuite ou intoxication)
        NPCRoam[] npcs = FindObjectsByType<NPCRoam>(FindObjectsSortMode.None);
        foreach (NPCRoam npc in npcs)
        {
            npc.ReactToLeak(transform.position);
        }
    }

    private void Update()
    {
        // La flaque s'étale jusqu'à sa taille maximale
        if (size >= maxSize) return;

        size = Mathf.MoveTowards(size, maxSize, spreadSpeed * Time.deltaTime);
        ApplySize();
    }

    private void ApplySize()
    {
        // Disque de liquide très plat (cylindre de 2 m de diamètre à l'échelle 1)
        visual.localScale = new Vector3(size * 0.5f, 0.005f, size * 0.5f);

        // La zone de danger suit la taille de la flaque (2 m de haut pour toucher le joueur)
        zone.size = new Vector3(size, 2f, size);
        zone.center = new Vector3(0f, 1f, 0f);

        // Le trou dans le NavMesh grandit avec la flaque
        if (obstacle != null) obstacle.size = new Vector3(size, 1f, size);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        ScenarioManager sm = ScenarioManager.Instance;
        if (sm == null) return;

        if (sm.CompletedSteps < requiredEquipment)
            sm.onFeedback.Invoke("Zone contaminée ! Équipez-vous d'abord");
        else
            sm.onFeedback.Invoke("Zone contaminée : vous êtes protégé");
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
            Debug.Log("Le joueur a quitté la zone contaminée");
    }
}
