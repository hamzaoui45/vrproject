using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Visée plus tolérante (cône large) MAIS sans traverser les murs :
// un objet n'est survolé / saisi que si rien de fixe ne se trouve entre la main et lui.
public class LineOfSightFilter : MonoBehaviour, IXRHoverFilter, IXRSelectFilter
{
    [SerializeField] private float nearDistance = 0.4f;     // tout près de la main : pas de test
    [SerializeField] private float tolerance = 0.25f;       // un obstacle collé à l'objet (étagère, support) ne compte pas

    private XRBaseInteractor interactor;
    private Transform rig;

    public bool canProcess => isActiveAndEnabled;

    private void Awake()
    {
        interactor = GetComponent<XRBaseInteractor>();
        var origin = GetComponentInParent<Unity.XR.CoreUtils.XROrigin>();
        rig = origin != null ? origin.transform : transform.root;
        if (interactor != null)
        {
            interactor.hoverFilters.Add(this);
            interactor.selectFilters.Add(this);
        }
    }

    public bool Process(IXRHoverInteractor hover, IXRHoverInteractable target) => Visible(target as Component, false);

    public bool Process(IXRSelectInteractor select, IXRSelectInteractable target)
    {
        // Un objet déjà tenu reste tenu
        if (target != null && select.IsSelecting(target)) return true;
        return Visible(target as Component, true);
    }

    private bool Visible(Component target, bool selecting)
    {
        if (target == null) return true;
        if (target is UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.BaseTeleportationInteractable) return true;

        Vector3 from = transform.position;
        Vector3 to = Center(target);
        float dist = Vector3.Distance(from, to);
        if (dist < nearDistance) return true;

        RaycastHit[] hits = Physics.RaycastAll(from, (to - from) / dist, dist, ~0, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit h in hits)
        {
            Transform t = h.collider.transform;
            if (t.IsChildOf(target.transform) || t.IsChildOf(rig)) continue;           // l'objet lui-même, le joueur
            if (h.collider.GetComponentInParent<XRBaseInteractable>() != null) continue;  // un autre objet interactif ne cache pas
            if (h.rigidbody != null && !h.rigidbody.isKinematic) continue;               // objet mobile
            if (Vector3.Distance(h.point, to) < tolerance) continue;                     // support collé à l'objet
            return false;                                                                // mur / meuble entre les deux
        }
        return true;
    }

    private static Vector3 Center(Component target)
    {
        if (target is XRBaseInteractable xi && xi.colliders.Count > 0 && xi.colliders[0] != null)
        {
            Bounds b = xi.colliders[0].bounds;
            for (int i = 1; i < xi.colliders.Count; i++) if (xi.colliders[i] != null) b.Encapsulate(xi.colliders[i].bounds);
            return b.center;
        }
        return target.transform.position;
    }
}
