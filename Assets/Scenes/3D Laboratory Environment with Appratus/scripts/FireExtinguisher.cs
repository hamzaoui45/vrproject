using UnityEngine;
using UnityEngine.InputSystem;

// Extincteur.
//  - En VR : XR Grab Interactable pour le saisir, la gâchette (Activate) déclenche le jet.
//  - Au clavier : E pour le prendre, clic gauche maintenu (action Attack) pour le jet, E pour le poser.
// Le jet est un SphereCastAll depuis la buse : s'il touche le feu, le feu diminue.
public class FireExtinguisher : HandHeldItem
{
    [SerializeField] private Transform nozzle;          // sortie du jet
    [SerializeField] private ParticleSystem spray;
    [SerializeField] private float range = 4f;
    [SerializeField] private float radius = 0.3f;
    [SerializeField] private float power = 1f;          // dégâts par seconde sur le feu

    private bool spraying;
    private InputAction sprayAction;

    public override string Prompt => held ? "Clic gauche : éteindre   |   E : poser l'extincteur" : "E : prendre l'extincteur";

    // Branchées dans l'Inspector sur Activated / Deactivated du XR Grab Interactable
    public void StartSpray()
    {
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

        // Le jet part dans la direction avant de la buse (transform.forward).
        // SphereCastAll : on regarde tout ce que le jet traverse (la flaque est aussi un trigger)
        RaycastHit[] hits = Physics.SphereCastAll(nozzle.position, radius, nozzle.forward, range, ~0, QueryTriggerInteraction.Collide);
        foreach (RaycastHit hit in hits)
        {
            FireHazard fire = hit.collider.GetComponentInParent<FireHazard>();
            if (fire != null)
            {
                fire.Spray(power * Time.deltaTime);
                break;
            }
        }
    }
}
