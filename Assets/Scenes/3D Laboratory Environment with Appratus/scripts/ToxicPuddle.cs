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
    [SerializeField] private NavMeshObstacle obstacle;      // ajouté dans l'Inspector, Carve coché

    private BoxCollider zone;
    private float size;
    private bool absorbing;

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
        if (absorbing || size >= maxSize) return;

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
        // Le joueur : son objet ou son rig (XR Origin) porte le tag Player
        if (!other.CompareTag("Player") && !other.transform.root.CompareTag("Player")) return;

        ScenarioManager sm = ScenarioManager.Instance;
        if (sm == null) return;

        bool protectedPlayer = !sm.HasStep("lunettes") ||
                               (sm.IsDone("lunettes") && sm.IsDone("gants") && sm.IsDone("blouse"));
        if (!protectedPlayer)
        {
            sm.ReportMistake("Contaminated area! Put on your PPE first");   // compte comme une erreur
        }
        else
            sm.onFeedback.Invoke("Contaminated area: you are protected");
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
            Debug.Log("The player left the contaminated area");
    }

    // Appelée par le kit absorbant quand il touche la flaque
    public bool Absorb(string stepId)
    {
        if (absorbing) return false;

        ScenarioManager sm = ScenarioManager.Instance;
        if (sm != null && !sm.TryCompleteStep(stepId)) return false;

        absorbing = true;
        StartCoroutine(Shrink());
        return true;
    }

    // La flaque rétrécit puis disparaît
    private System.Collections.IEnumerator Shrink()
    {
        while (size > 0.05f)
        {
            size = Mathf.MoveTowards(size, 0f, spreadSpeed * 3f * Time.deltaTime);
            ApplySize();
            yield return null;
        }
        Destroy(gameObject);
    }
}
