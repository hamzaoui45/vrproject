using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Choix de la cible : parmi tout ce que le cône de visée touche, on prend l'objet
// le plus proche du CENTRE du rayon (là où le joueur pointe vraiment),
// au lieu du plus proche de la main. Ce qu'on touche avec la main reste prioritaire.
public class AimTargetFilter : MonoBehaviour, IXRTargetFilter
{
    [SerializeField] private float touchDistance = 0.08f;   // objet touché avec la main : choisi d'office

    private Transform aim;
    private readonly List<(IXRInteractable target, float score)> scored = new List<(IXRInteractable, float)>();

    public bool canProcess => isActiveAndEnabled;

    private void Awake()
    {
        var interactor = GetComponent<XRBaseInteractor>();
        var caster = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.Casters.CurveInteractionCaster>();
        aim = caster != null && caster.castOrigin != null ? caster.castOrigin : transform;   // le vrai départ du rayon
        if (interactor != null) interactor.targetFilter = this;
    }

    public void Link(IXRInteractor interactor) { }
    public void Unlink(IXRInteractor interactor) { }

    public void Process(IXRInteractor interactor, List<IXRInteractable> targets, List<IXRInteractable> results)
    {
        results.Clear();
        scored.Clear();
        Vector3 origin = aim.position, dir = aim.forward;
        foreach (IXRInteractable t in targets)
        {
            if (t == null) continue;
            Vector3 p = ClosestPoint(t, origin + dir * 0.5f, origin);
            Vector3 to = p - origin;
            float dist = to.magnitude;
            float score = dist < touchDistance ? -100f + dist                      // tenu / touché
                        : Vector3.Angle(dir, to) + dist * 0.3f;                    // angle au centre du rayon, puis distance
            // Cible « collante » : celle déjà visée garde l'avantage (pas de clignotement si la main tremble)
            if (interactor is XRBaseInteractor xb && t is IXRHoverInteractable h && xb.IsHovering(h)) score -= 4f;
            scored.Add((t, score));
        }
        scored.Sort((a, b) => a.score.CompareTo(b.score));
        foreach (var s in scored) results.Add(s.target);
    }

    // Point de l'objet le plus proche de la ligne de visée
    private static Vector3 ClosestPoint(IXRInteractable t, Vector3 alongRay, Vector3 origin)
    {
        if (t is XRBaseInteractable xi && xi.colliders.Count > 0)
        {
            Vector3 best = t.transform.position; float bestD = float.MaxValue;
            foreach (Collider c in xi.colliders)
            {
                if (c == null || !c.enabled) continue;
                Vector3 q = c.bounds.center;
                // point du collider le plus proche du rayon (approximation : depuis le centre projeté sur le rayon)
                Vector3 onRay = origin + Vector3.Project(q - origin, (alongRay - origin).normalized);
                Vector3 cp = c.ClosestPointOnBounds(onRay);
                float d = (cp - onRay).sqrMagnitude;
                if (d < bestD) { bestD = d; best = cp; }
            }
            return best;
        }
        return t.transform.position;
    }
}
