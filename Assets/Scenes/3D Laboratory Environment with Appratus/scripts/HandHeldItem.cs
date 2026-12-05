using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Objet qu'on peut porter en mode clavier/souris : E pour le prendre, E pour le poser.
// Il se place devant la caméra (enfant de la caméra) et redevient physique quand on le pose.
// Classe de base (héritage) pour l'extincteur et le kit absorbant.
public abstract class HandHeldItem : MonoBehaviour, IInteractable
{
    [SerializeField] protected Vector3 holdOffset = new Vector3(0.25f, -0.35f, 0.6f);   // position devant la caméra

    protected bool held;
    private Rigidbody body;
    private Collider[] colliders;
    private CharacterController holder;

    public abstract string Prompt { get; }
    public bool IsHeld => held;

    protected virtual void Awake()
    {
        body = GetComponent<Rigidbody>();
        colliders = GetComponentsInChildren<Collider>();
    }

    public void Interact()
    {
        if (held) Drop();
        else PickUp();
    }

    protected virtual void PickUp()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        // Clavier : si l'objet est dans un support (socket), on l'en sort d'abord
        var grab = GetComponent<XRGrabInteractable>();
        if (grab != null && grab.isSelected && grab.interactionManager != null)
            grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);

        held = true;
        if (body != null) body.isKinematic = true;

        // L'objet devient enfant de la caméra : il suit le regard du joueur
        transform.SetParent(cam.transform);
        transform.localPosition = holdOffset;
        transform.localRotation = Quaternion.identity;

        // L'objet porté ne doit pas bloquer le déplacement du joueur
        holder = cam.GetComponentInParent<CharacterController>();
        SetIgnoreHolder(true);
    }

    protected virtual void Drop()
    {
        held = false;
        transform.SetParent(null);
        SetIgnoreHolder(false);

        // La physique reprend la main : l'objet tombe
        if (body != null)
        {
            body.isKinematic = false;
            body.linearVelocity = Vector3.zero;
        }
    }

    private void SetIgnoreHolder(bool ignore)
    {
        if (holder == null) return;
        foreach (Collider c in colliders)
        {
            if (c != null) Physics.IgnoreCollision(c, holder, ignore);
        }
    }
}
