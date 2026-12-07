using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Le joueur VR ne traverse plus les murs ni les meubles :
//  - le corps (CharacterController de l'XR Origin) a une vraie largeur,
//  - la tête : si le casque (ou le simulateur) entre dans un mur / meuble, tout le joueur est repoussé.
[RequireComponent(typeof(XROrigin))]
public class HeadCollision : MonoBehaviour
{
    [SerializeField] private float headRadius = 0.16f;
    [SerializeField] private float bodyRadius = 0.22f;

    private XROrigin origin;
    private CharacterController body;
    private SphereCollider probe;
    private readonly Collider[] buffer = new Collider[24];
    private int mask;

    private void Start()
    {
        origin = GetComponent<XROrigin>();
        body = GetComponent<CharacterController>();
        if (body != null && body.radius < bodyRadius) body.radius = bodyRadius;

        var go = new GameObject("Tête (collision)");
        go.layer = LayerMask.NameToLayer("Ignore Raycast");
        go.transform.SetParent(transform, false);
        probe = go.AddComponent<SphereCollider>();
        probe.isTrigger = true;
        probe.radius = headRadius;

        mask = ~(LayerMask.GetMask("UI", "Ignore Raycast"));
    }

    private void LateUpdate()
    {
        if (origin == null || origin.Camera == null || probe == null) return;
        Vector3 head = origin.Camera.transform.position;
        probe.transform.position = head;

        int n = Physics.OverlapSphereNonAlloc(head, headRadius, buffer, mask, QueryTriggerInteraction.Ignore);
        Vector3 push = Vector3.zero;
        for (int i = 0; i < n; i++)
        {
            Collider c = buffer[i];
            if (c == null || c.transform.IsChildOf(transform)) continue;
            Rigidbody rb = c.attachedRigidbody;
            if (rb != null && !rb.isKinematic) continue;                       // objets mobiles : on les pousse, pas l'inverse
            if (c.GetComponentInParent<XRGrabInteractable>() != null) continue;
            if (Physics.ComputePenetration(probe, head, Quaternion.identity, c, c.transform.position, c.transform.rotation,
                                           out Vector3 dir, out float dist))
                push += dir * dist;
        }
        push.y = 0f;   // seulement à l'horizontale (on peut toujours se baisser)
        if (push.sqrMagnitude < 1e-6f) return;

        if (body != null && body.enabled) body.Move(push);
        else transform.position += push;
    }
}
