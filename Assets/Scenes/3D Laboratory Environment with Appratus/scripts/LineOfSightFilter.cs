using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;

// Empêche de viser à travers un mur, en suivant le VRAI rayon de visée (comme dans un jeu VR) :
// on lance le rayon dans la direction où pointe la main ; si ce rayon heurte d'abord un mur/meuble
// et que la cible est nettement DERRIÈRE ce point, la cible est refusée. Sinon elle est acceptée.
// (L'ancienne version traçait une ligne vers le centre de l'objet et refusait à tort
//  des objets posés sur une étagère ou un support.)
public class LineOfSightFilter : MonoBehaviour, IXRHoverFilter, IXRSelectFilter
{
    [SerializeField] private float nearDistance = 0.5f;   // tout près de la main : toujours accepté
    [SerializeField] private float behind = 0.35f;        // la cible doit être au moins 35 cm derrière l'obstacle pour être refusée
    [SerializeField] private float maxDistance = 12f;

    private Transform aim;
    private Transform rig;

    public bool canProcess => isActiveAndEnabled;

    private void Awake()
    {
        var interactor = GetComponent<XRBaseInteractor>();
        var caster = GetComponent<CurveInteractionCaster>();
        aim = caster != null && caster.castOrigin != null ? caster.castOrigin : transform;
        var origin = GetComponentInParent<Unity.XR.CoreUtils.XROrigin>();
        rig = origin != null ? origin.transform : transform.root;
        if (interactor != null)
        {
            interactor.hoverFilters.Add(this);
            interactor.selectFilters.Add(this);
        }
    }

    public bool Process(IXRHoverInteractor hover, IXRHoverInteractable target) => Visible(target as Component);

    public bool Process(IXRSelectInteractor select, IXRSelectInteractable target)
    {
        if (target != null && select.IsSelecting(target)) return true;   // déjà tenu
        return Visible(target as Component);
    }

    private bool Visible(Component target)
    {
        if (target == null) return true;
        if (target is UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.BaseTeleportationInteractable) return true;

        Vector3 origin = aim.position, dir = aim.forward;
        float targetDist = DistanceTo(target, origin);
        if (targetDist < nearDistance) return true;

        // Premier obstacle « solide » sur le rayon de visée (on ignore le joueur et les objets interactifs)
        // Le panneau des tâches (calque UI) et le joueur (Ignore Raycast) ne sont pas des murs
        int mask = ~LayerMask.GetMask("UI", "Ignore Raycast");
        RaycastHit[] hits = Physics.RaycastAll(origin, dir, maxDistance, mask, QueryTriggerInteraction.Ignore);
        float firstWall = float.MaxValue, onTarget = float.MaxValue;
        foreach (RaycastHit h in hits)
        {
            Transform t = h.collider.transform;
            if (t.IsChildOf(target.transform)) { onTarget = Mathf.Min(onTarget, h.distance); continue; }   // le rayon touche la cible
            if (t.IsChildOf(rig)) continue;
            if (h.collider.GetComponentInParent<XRBaseInteractable>() != null) continue;
            if (h.rigidbody != null && !h.rigidbody.isKinematic) continue;
            if (h.distance < firstWall) firstWall = h.distance;
        }
        // Visible si le rayon atteint la cible avant tout mur, ou si la cible est juste derrière (posée contre un support)
        if (onTarget <= firstWall + behind) return true;
        return targetDist <= firstWall + behind;
    }

    private static float DistanceTo(Component target, Vector3 from)
    {
        float best = Vector3.Distance(from, target.transform.position);
        if (target is XRBaseInteractable xi)
            foreach (Collider c in xi.colliders)
                if (c != null && c.enabled) best = Mathf.Min(best, Vector3.Distance(from, c.ClosestPointOnBounds(from)));
        return best;
    }
}
