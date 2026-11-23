using UnityEngine;

// Kit absorbant : on le saisit et on le pose (ou le lance) sur la flaque.
// La flaque est un trigger : OnTriggerEnter détecte le contact.
public class AbsorbentKit : MonoBehaviour
{
    [SerializeField] private string stepId = "absorber";

    private bool used;

    private void OnTriggerEnter(Collider other)
    {
        if (used) return;

        ToxicPuddle puddle = other.GetComponent<ToxicPuddle>();
        if (puddle == null) return;

        if (puddle.Absorb(stepId))
        {
            used = true;
            Destroy(gameObject, 1f);
        }
    }
}
