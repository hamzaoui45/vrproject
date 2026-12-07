using UnityEngine;
using UnityEngine.InputSystem;

// Extincteur.
//  - En VR : XR Grab Interactable pour le saisir, la gâchette (Activate) déclenche le jet.
//  - Au clavier : E pour le prendre, clic gauche maintenu (action Attack) pour le jet, E pour le poser.
// Le jet est un SphereCastAll depuis la buse : s'il touche le feu, le feu diminue.
public class FireExtinguisher : HandHeldItem
{
    public enum Agent { Powder, CO2 }

    [Header("Type et charge")]
    [SerializeField] private Agent agent = Agent.Powder;
    [SerializeField] private float capacity = 14f;      // secondes de jet disponibles
    [SerializeField] private Transform gaugeNeedle;     // aiguille du manomètre (tourne autour de son axe Z local)
    [SerializeField] private float needleFull = 60f;    // angle de l'aiguille plein
    [SerializeField] private float needleEmpty = -60f;  // angle vide (zone rouge)

    private float remaining;
    private bool emptyWarned;

    public Agent Type => agent;
    public float Charge01 => capacity > 0f ? Mathf.Clamp01(remaining / capacity) : 0f;
    public string TypeName => agent == Agent.CO2 ? "CO2" : "powder";

    [SerializeField] private Transform nozzle;          // sortie du jet
    [SerializeField] private ParticleSystem spray;
    [SerializeField] private float range = 4f;
    [SerializeField] private float radius = 0.3f;
    [SerializeField] private float power = 1f;          // dégâts par seconde sur le feu

    private bool spraying;
    private InputAction sprayAction;

    public override string Prompt => held
        ? "Left click: spray (" + Mathf.RoundToInt(Charge01 * 100f) + " %)   |   E: put down"
        : "E: take the extinguisher " + TypeName + (Charge01 <= 0f ? " (EMPTY)" : "");

    protected override void Awake()
    {
        base.Awake();
        capacity = Mathf.Max(capacity, 25f);   // 25 s de jet (14 s c'était trop juste)
        radius = Mathf.Max(radius, 0.45f);     // jet plus large : plus facile de toucher le feu
        remaining = capacity;
        UpdateGauge();
    }

    // Branchées dans l'Inspector sur Activated / Deactivated du XR Grab Interactable
    public void StartSpray()
    {
        if (remaining <= 0f)
        {
            ScenarioManager.Instance?.onFeedback.Invoke("Extinguisher " + TypeName + " empty! Take another one");
            return;
        }
        spraying = true;
        if (spray != null) spray.Play();
    }

    public void StopSpray()
    {
        spraying = false;
        if (spray != null) spray.Stop();
    }

    // ---------- Mode clavier : le clic gauche (action Attack) déclenche le jet ----------
    protected override void PickUp()
    {
        base.PickUp();
        sprayAction = InputSystem.actions.FindAction("Attack");
        if (sprayAction == null) return;
        sprayAction.performed += OnSprayPressed;
        sprayAction.canceled += OnSprayReleased;
    }

    protected override void Drop()
    {
        StopSpray();
        Unsubscribe();
        base.Drop();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void Unsubscribe()
    {
        if (sprayAction == null) return;
        sprayAction.performed -= OnSprayPressed;
        sprayAction.canceled -= OnSprayReleased;
        sprayAction = null;
    }

    private void OnSprayPressed(InputAction.CallbackContext context) => StartSpray();
    private void OnSprayReleased(InputAction.CallbackContext context) => StopSpray();

    private void Update()
    {
        if (!spraying || nozzle == null) return;

        // La charge baisse pendant le jet ; le manomètre suit
        remaining -= Time.deltaTime;
        UpdateGauge();
        if (remaining <= 0f)
        {
            remaining = 0f;
            StopSpray();
            if (!emptyWarned)
            {
                emptyWarned = true;
                ScenarioManager.Instance?.onFeedback.Invoke(FireHazard.AnyBurning
                    ? "Extinguisher empty! Take the other one or evacuate"
                    : "Extinguisher empty");
            }
            return;
        }

        // Le jet part dans la direction avant de la buse (transform.forward).
        // SphereCastAll : on regarde tout ce que le jet traverse (la flaque est aussi un trigger)
        RaycastHit[] hits = Physics.SphereCastAll(nozzle.position, radius, nozzle.forward, range, ~0, QueryTriggerInteraction.Collide);
        foreach (RaycastHit hit in hits)
        {
            FireHazard fire = hit.collider.GetComponentInParent<FireHazard>();
            if (fire != null)
            {
                fire.Spray(power * Time.deltaTime, agent);
                break;
            }
        }
    }

    private void UpdateGauge()
    {
        if (gaugeNeedle == null) return;
        gaugeNeedle.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(needleEmpty, needleFull, Charge01));
    }
}
