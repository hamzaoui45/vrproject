using UnityEngine;

// Kit absorbant : on le prend (manette en VR, ou E au clavier) et on le pose sur la flaque.
// La flaque est un trigger : OnTriggerEnter détecte le contact.
public class AbsorbentKit : HandHeldItem
{
    [SerializeField] private string stepId = "absorber";

    private bool used;

    public override string Prompt => held ? "E : poser le kit (sur la flaque)" : "E : prendre le kit absorbant";

    private void OnTriggerEnter(Collider other)
    {
        if (used) return;

        ToxicPuddle puddle = other.GetComponent<ToxicPuddle>();
        if (puddle == null) return;

        if (puddle.Absorb(stepId))
        {
            used = true;
            if (held) Drop();
            Destroy(gameObject, 1f);
        }
    }
}
