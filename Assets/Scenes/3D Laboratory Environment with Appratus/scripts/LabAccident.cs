using UnityEngine;

// L'accident : le NPC vient travailler à la paillasse et fait tomber l'erlenmeyer.
// L'erlenmeyer est placé dans la scène avec son Rigidbody (Is Kinematic) et BreakableFlask.
public class LabAccident : MonoBehaviour
{
    [SerializeField] private Rigidbody flaskBody;
    [SerializeField] private BreakableFlask breakable;
    [SerializeField] private NPCRoam npc;
    [SerializeField] private float delayBeforeWork = 5f;   // le NPC fait sa ronde avant d'aller travailler
    [SerializeField] private float pushForce = 0.8f;
    [SerializeField] private float liftForce = 0.8f;
    [SerializeField] private float safetyDelay = 15f;      // si le NPC n'arrive pas, l'erlenmeyer tombe quand même

    private float timer;
    private bool npcSent;
    private bool knocked;
    private bool pushRequested;
    private Vector3 pushDirection;

    private void Start()
    {
        if (npc == null) npc = FindFirstObjectByType<NPCRoam>();
    }

    private void Update()
    {
        if (knocked || flaskBody == null) return;
        timer += Time.deltaTime;

        if (npcSent)
        {
            if (timer > delayBeforeWork + safetyDelay) KnockOver(flaskBody.position - Vector3.forward);
            return;
        }

        if (timer < delayBeforeWork) return;

        // On envoie le NPC à la paillasse
        npcSent = true;
        bool going = npc != null && npc.GoWorkAt(this, flaskBody.position);
        if (!going) KnockOver(flaskBody.position - Vector3.forward);
    }

    // Appelée par le NPC : l'erlenmeyer tombe de son côté
    public void KnockOver(Vector3 fromPosition)
    {
        if (knocked || flaskBody == null) return;
        knocked = true;

        pushDirection = fromPosition - flaskBody.position;
        pushDirection.y = 0f;
        pushDirection.Normalize();
        pushRequested = true;
    }

    // La force est appliquée dans FixedUpdate (physique)
    private void FixedUpdate()
    {
        if (!pushRequested || flaskBody == null) return;
        pushRequested = false;

        if (breakable != null) breakable.Arm();
        flaskBody.isKinematic = false;

        flaskBody.AddForce(pushDirection * pushForce + Vector3.up * liftForce, ForceMode.Impulse);
        flaskBody.AddTorque(Random.insideUnitSphere * 0.2f, ForceMode.Impulse);
    }
}
