using UnityEngine;
using UnityEngine.Events;

// Erlenmeyer qui se casse s'il heurte quelque chose assez fort.
// Composant ajouté dans l'Inspector sur l'erlenmeyer "Erlenmeyer (accident)".
// Collision (objets solides) : OnCollisionEnter, avec la vitesse relative du choc.
// Au moment du choc : on instancie la flaque toxique au sol, puis on détruit le verre.
public class BreakableFlask : MonoBehaviour
{
    [SerializeField] private float breakSpeed = 2f;        // vitesse de choc minimale pour casser
    [SerializeField] private GameObject puddlePrefab;      // prefab ToxicPuddle (glissé dans l'Inspector)
    public UnityEvent onBroken;                            // ex. : déclenche le départ de feu

    private bool armed;     // le verre ne peut casser qu'après avoir été poussé
    private bool broken;

    // Appelée par LabAccident au moment où le NPC fait tomber l'erlenmeyer
    public void Arm()
    {
        armed = true;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!armed || broken) return;

        // Force du choc
        float impact = collision.relativeVelocity.magnitude;
        Debug.Log("Choc de l'erlenmeyer contre " + collision.gameObject.name + " : " + impact.ToString("0.0") + " m/s");
        if (impact < breakSpeed) return;

        broken = true;

        // On désactive les colliders du verre pour que le rayon ne le touche pas
        foreach (Collider c in GetComponentsInChildren<Collider>())
            c.enabled = false;

        // Position de la flaque : le sol sous le point de choc
        Vector3 position = collision.contacts[0].point;
        if (Physics.Raycast(position + Vector3.up * 0.2f, Vector3.down, out RaycastHit floor, 5f, ~0, QueryTriggerInteraction.Ignore))
            position = floor.point;

        // Instanciation de la flaque au sol
        if (puddlePrefab != null)
            Instantiate(puddlePrefab, position + Vector3.up * 0.01f, Quaternion.identity);

        // Message selon l'exercice : dans l'exercice Incendie, c'est le solvant renversé qui va prendre feu
        ScenarioManager sm = ScenarioManager.Instance;
        if (sm != null)
        {
            bool fire = sm.Current != null && sm.Current.hazard == ScenarioDefinition.Hazard.Fire;
            sm.onFeedback.Invoke(fire ? "The technician dropped a flask of solvent! Raise the alarm"
                                      : "Chemical spill! Put on your PPE, then raise the alarm");
        }

        onBroken.Invoke();

        // Destruction du verre cassé
        Destroy(gameObject);
    }
}
