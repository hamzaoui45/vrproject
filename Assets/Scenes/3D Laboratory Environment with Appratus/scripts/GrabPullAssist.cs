using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Saisie stable dans la main.
// Tests en casque : en Velocity Tracking (physique), l'objet tenu suivait la main avec un temps de
// retard (il « traînait » derrière quand le joueur marchait ou tournait) et tremblait contre les
// paillasses. L'objet tenu suit donc la main directement (Instantaneous, sans lissage) : il reste
// collé à la main, comme un objet réellement tenu. Il redevient physique dès qu'on le lâche.
// Chaque objet reçoit aussi un point de prise (Attach) adapté à sa forme : poignée de l'extincteur,
// milieu du flacon, badge tenu entre le pouce et l'index.
[RequireComponent(typeof(XRGrabInteractable))]
public class GrabPullAssist : MonoBehaviour
{
    private XRGrabInteractable grab;
    private Transform handAttach;    // prise en main
    private Transform pivotAttach;   // pivot d'origine : utilisé par les supports (sockets), comme avant

    private void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
        grab.smoothPosition = false;
        grab.smoothRotation = false;
        grab.attachEaseInTime = 0.05f;
        grab.throwOnDetach = false;
        grab.useDynamicAttach = false;
        grab.farAttachMode = InteractableFarAttachMode.Near;   // saisie à distance : l'objet vient dans la main
        if (grab.attachTransform == null)
        {
            handAttach = CreateAttach();
            pivotAttach = new GameObject("Attach (support)").transform;
            pivotAttach.SetParent(transform, false);
            grab.attachTransform = handAttach;
        }
    }

    private void OnEnable()
    {
        grab.selectEntered.AddListener(OnGrab);
        grab.selectExited.AddListener(OnRelease);
    }

    private void OnDisable()
    {
        grab.selectEntered.RemoveListener(OnGrab);
        grab.selectExited.RemoveListener(OnRelease);
    }

    private void OnGrab(SelectEnterEventArgs args)
    {
        // Main ou support : l'objet suit directement (le support le pose à sa place sans rebond)
        grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
        // Dans un support, l'objet est posé par son pivot (position prévue des supports) ; en main, par sa prise
        if (handAttach != null) grab.attachTransform = args.interactorObject is XRSocketInteractor ? pivotAttach : handAttach;
    }

    private void OnRelease(SelectExitEventArgs args)
    {
        if (handAttach != null) grab.attachTransform = handAttach;   // prochaine prise : par la poignée
        // Lâché : pas de vitesse héritée d'un à-coup de la main
        var rb = GetComponent<Rigidbody>();
        if (rb != null && !rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
    }

    // Point de prise calculé d'après la forme de l'objet (boîte englobante en coordonnées locales)
    private Transform CreateAttach()
    {
        Bounds b = LocalBounds();
        var t = new GameObject("Attach (prise)").transform;
        t.SetParent(transform, false);

        Vector3 s = b.size;
        if (GetComponent<FireExtinguisher>() != null)
        {
            // Poignée en haut : l'extincteur pend sous la main, debout
            t.localPosition = new Vector3(b.center.x, b.max.y - Mathf.Min(0.12f, s.y * 0.15f), b.center.z);
            t.localRotation = Quaternion.identity;
        }
        else if (GetComponent<BadgeCard>() != null)
        {
            // Badge : tenu par un bord, la carte debout face à l'avant (on la présente au lecteur)
            t.localPosition = b.center;
            int thin = s.x <= s.y && s.x <= s.z ? 0 : (s.y <= s.z ? 1 : 2);
            // l'axe le plus fin de la carte (son épaisseur) pointe vers l'avant de la main
            Vector3 thinAxis = thin == 0 ? Vector3.right : thin == 1 ? Vector3.up : Vector3.forward;
            Vector3 up = thin == 1 ? Vector3.forward : Vector3.up;
            t.localRotation = Quaternion.LookRotation(thinAxis, up);
        }
        else
        {
            // Flacon, lampe, kit : tenu par le milieu, dans son sens normal
            t.localPosition = b.center;
            t.localRotation = Quaternion.identity;
        }
        return t;
    }

    private Bounds LocalBounds()
    {
        var rs = GetComponentsInChildren<Renderer>(true);
        bool any = false;
        Bounds b = new Bounds(Vector3.zero, Vector3.one * 0.05f);
        foreach (var r in rs)
        {
            if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
            if (r.GetComponent<TMPro.TMP_Text>() != null) continue;
            Bounds wb = r.bounds;
            foreach (Vector3 corner in Corners(wb))
            {
                Vector3 p = transform.InverseTransformPoint(corner);
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                else b.Encapsulate(p);
            }
        }
        return b;
    }

    private static Vector3[] Corners(Bounds w)
    {
        Vector3 a = w.min, z = w.max;
        return new[]
        {
            new Vector3(a.x, a.y, a.z), new Vector3(z.x, a.y, a.z), new Vector3(a.x, z.y, a.z), new Vector3(a.x, a.y, z.z),
            new Vector3(z.x, z.y, a.z), new Vector3(z.x, a.y, z.z), new Vector3(a.x, z.y, z.z), new Vector3(z.x, z.y, z.z)
        };
    }
}
