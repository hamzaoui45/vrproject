using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public enum Chemical { HCl, NaOH, Javel, Ammoniaque, Ethanol }

// Flacon de produit chimique rangé à la réserve.
// Clavier : E le met dans le panier (inventaire). VR : on le saisit et on le verse dans le bécher de la hotte.
public class ChemicalBottle : MonoBehaviour, IInteractable
{
    // Produits que le joueur transporte (mode clavier)
    public static readonly List<ChemicalBottle> Carried = new List<ChemicalBottle>();

    [SerializeField] private Chemical chemical;
    [SerializeField] private string displayName = "Acide chlorhydrique";
    [SerializeField] private string stepId;          // ex. "prendre_hcl" (vide = pas demandé par le protocole)
    [SerializeField] private Color liquidColor = Color.white;

    private Vector3 shelfPosition;
    private Quaternion shelfRotation;
    private Rigidbody body;

    public Chemical Chemical => chemical;
    public string DisplayName => displayName;
    public Color LiquidColor => liquidColor;
    public bool Poured { get; private set; }

    public string Prompt => "E : prendre " + displayName;

    private void Awake()
    {
        shelfPosition = transform.position;
        shelfRotation = transform.rotation;
        body = GetComponent<Rigidbody>();
        Carried.Clear();
    }

    // Clavier : le flacon va dans le panier
    public void Interact()
    {
        if (Carried.Contains(this)) return;
        Carried.Add(this);
        gameObject.SetActive(false);
        OnTaken();
    }

    // VR : branchée sur selectEntered du XR Grab Interactable ; clavier : appelée par Interact
    public void OnTaken()
    {
        ScenarioManager sm = ScenarioManager.Instance;
        if (sm == null) return;
        sm.onFeedback.Invoke("Vous avez pris : " + displayName);
        if (!string.IsNullOrEmpty(stepId)) sm.CompleteWhenCurrent(stepId);
    }

    public void MarkPoured()
    {
        Poured = true;
        Carried.Remove(this);
    }

    // Mélange raté : le flacon retourne sur son étagère
    public void ReturnToShelf()
    {
        Poured = false;
        Carried.Remove(this);
        // Sortir le flacon de la main ou du support avant de le replacer
        var grab = GetComponent<XRGrabInteractable>();
        if (grab != null && grab.isSelected && grab.interactionManager != null)
            grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);
        transform.SetParent(null);
        transform.SetPositionAndRotation(shelfPosition, shelfRotation);
        if (body != null) body.linearVelocity = Vector3.zero;
        gameObject.SetActive(true);
    }
}
