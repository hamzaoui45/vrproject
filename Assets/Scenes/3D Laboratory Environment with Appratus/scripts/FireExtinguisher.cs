using UnityEngine;

// Extincteur : on le saisit avec la manette, la gâchette déclenche le jet.
// Le jet est un SphereCast depuis la buse : s'il touche le feu, le feu diminue.
public class FireExtinguisher : MonoBehaviour
{
    [SerializeField] private Transform nozzle;          // sortie du jet
    [SerializeField] private ParticleSystem spray;
    [SerializeField] private float range = 4f;
    [SerializeField] private float radius = 0.3f;
    [SerializeField] private float power = 1f;          // dégâts par seconde sur le feu

    private bool spraying;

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

    private void Update()
    {
        if (!spraying || nozzle == null) return;

        // Le jet part dans la direction avant de la buse (transform.forward)
        if (Physics.SphereCast(nozzle.position, radius, nozzle.forward, out RaycastHit hit, range, ~0, QueryTriggerInteraction.Collide))
        {
            FireHazard fire = hit.collider.GetComponentInParent<FireHazard>();
            if (fire != null) fire.Spray(power * Time.deltaTime);
        }
    }
}
