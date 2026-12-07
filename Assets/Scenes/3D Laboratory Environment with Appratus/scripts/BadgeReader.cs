using UnityEngine;

// Lecteur de badge à côté d'une porte sécurisée.
// Il vérifie que le joueur a son badge et, pour le labo, que ses EPI sont mis.
public class BadgeReader : MonoBehaviour, IInteractable
{
    [SerializeField] private SlidingDoor door;
    [SerializeField] private Renderer led;
    [SerializeField] private Material ledIdle;
    [SerializeField] private Material ledOk;
    [SerializeField] private Material ledRefused;
    [SerializeField] private string stepId;          // étape validée en badgeant (ex. "badge_labo")
    [SerializeField] private string zoneName = "the area";

    private AudioSource okSound;
    private AudioSource refusedSound;
    private float resetLedAt;

    public string Prompt => BadgeCard.PlayerHasBadge ? "E: scan your badge" : "Badge required (at reception)";

    private void Awake()
    {
        okSound = SoundFactory.Source3D(gameObject, SoundFactory.Beep("Badge OK", 1200f, 0.2f, 0.3f), false, 5f);
        refusedSound = SoundFactory.Source3D(gameObject, SoundFactory.Beep("Badge refusé", 300f, 0.5f, 0.3f), false, 5f);
    }

    public void Interact()
    {
        Scan();
    }

    // VR : le badge tenu en main touche le lecteur
    private void OnTriggerEnter(Collider other)
    {
        BadgeCard card = other.GetComponentInParent<BadgeCard>();
        if (card == null) return;
        card.Take();
        Scan();
    }

    private void Scan()
    {
        ScenarioManager sm = ScenarioManager.Instance;

        if (!BadgeCard.PlayerHasBadge)
        {
            Refuse("Access denied: get your badge at reception");
            return;
        }

        // Pendant la journée, on respecte l'ordre des tâches (EPI avant d'entrer au labo)
        if (sm != null && !string.IsNullOrEmpty(stepId) && sm.HasStep(stepId) && !sm.IsDone(stepId))
        {
            if (!sm.IsCurrentStep(stepId))
            {
                Refuse("Access denied. First: " + sm.Steps[sm.CompletedSteps].description);
                return;
            }
            sm.TryCompleteStep(stepId);
        }

        Accept();
    }

    private void Start()
    {
        if (ScenarioManager.Instance != null) ScenarioManager.Instance.onStepSkipped.AddListener(OnSkipped);
    }

    private void OnDestroy()
    {
        if (ScenarioManager.Instance != null) ScenarioManager.Instance.onStepSkipped.RemoveListener(OnSkipped);
    }

    // Tâche « badger » passée : la porte s'ouvre quand même pour ne pas bloquer la suite
    private void OnSkipped(string id)
    {
        if (!string.IsNullOrEmpty(stepId) && id == stepId.Trim().ToLowerInvariant()) Accept();
    }

    private void Accept()
    {
        okSound.Play();
        SetLed(ledOk);
        door.OpenFor(5f);
        ScenarioManager.Instance?.onFeedback.Invoke("Access granted: " + zoneName);
    }

    private void Refuse(string message)
    {
        refusedSound.Play();
        SetLed(ledRefused);
        ScenarioManager.Instance?.onFeedback.Invoke(message);
    }

    private void SetLed(Material material)
    {
        if (led != null && material != null) led.sharedMaterial = material;
        resetLedAt = Time.time + 2f;
    }

    private void Update()
    {
        if (resetLedAt > 0f && Time.time > resetLedAt)
        {
            resetLedAt = 0f;
            if (led != null && ledIdle != null) led.sharedMaterial = ledIdle;
        }
    }
}
