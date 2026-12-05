using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Emplacement d'ancrage (socket) : n'accepte qu'un type d'objet.
//  - Hotte : support de flacon -> poser un flacon dedans = le verser dans le bécher
//  - Support mural de l'extincteur, chargeur de la lampe torche : on y range l'objet
[RequireComponent(typeof(XRSocketInteractor))]
public class ObjectSocket : MonoBehaviour, IXRSelectFilter, IXRHoverFilter
{
    public enum Accepts { ChemicalBottle, FireExtinguisher, Flashlight }

    [SerializeField] private Accepts accepts = Accepts.ChemicalBottle;
    [SerializeField] private MixingStation station;       // pour le support de flacon de la hotte
    [SerializeField] private Renderer ring;               // anneau lumineux : vert = occupé
    [SerializeField] private string label = "Support";

    private XRSocketInteractor socket;
    private Material ringMaterial;
    private static readonly Color Free = new Color(0.2f, 0.6f, 1f);
    private static readonly Color Taken = new Color(0.2f, 0.9f, 0.35f);

    public bool canProcess => isActiveAndEnabled;

    private void Awake()
    {
        socket = GetComponent<XRSocketInteractor>();
        socket.selectFilters.Add(this);
        socket.hoverFilters.Add(this);
        socket.selectEntered.AddListener(OnPlaced);
        socket.selectExited.AddListener(OnRemoved);
        if (ring != null) ringMaterial = ring.material;
        Paint(socket.hasSelection);
    }

    private bool Accept(IXRInteractable interactable)
    {
        var component = interactable as Component;
        if (component == null) return false;
        switch (accepts)
        {
            case Accepts.ChemicalBottle:
                ChemicalBottle bottle = component.GetComponent<ChemicalBottle>();
                // Un flacon déjà versé reste dans son support, mais un autre support ne le prend pas
                return bottle != null && (!bottle.Poured || socket.IsSelecting(interactable as IXRSelectInteractable));
            case Accepts.FireExtinguisher:
                FireExtinguisher ext = component.GetComponent<FireExtinguisher>();
                return ext != null && !ext.IsHeld;
            case Accepts.Flashlight:
                Flashlight lamp = component.GetComponent<Flashlight>();
                return lamp != null && !lamp.IsHeld;
        }
        return false;
    }

    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => Accept(interactable);
    public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable) => Accept(interactable);

    private void OnPlaced(SelectEnterEventArgs args)
    {
        Paint(true);
        var component = args.interactableObject as Component;
        if (component == null) return;
        if (accepts == Accepts.ChemicalBottle && station != null)
        {
            ChemicalBottle bottle = component.GetComponent<ChemicalBottle>();
            if (bottle != null && !bottle.Poured) station.PourBottle(bottle);
        }
        else if (Time.timeSinceLevelLoad > 1f)
            ScenarioManager.Instance?.onFeedback.Invoke(accepts == Accepts.FireExtinguisher ? "Extinguisher back on its bracket" : "Flashlight back on its charger");
    }

    private void OnRemoved(SelectExitEventArgs args) => Paint(false);

    private void Paint(bool occupied)
    {
        if (ringMaterial == null) return;
        Color c = occupied ? Taken : Free;
        ringMaterial.color = c;
        if (ringMaterial.HasProperty("_BaseColor")) ringMaterial.SetColor("_BaseColor", c);
        if (ringMaterial.HasProperty("_EmissionColor")) ringMaterial.SetColor("_EmissionColor", c * 1.5f);
    }
}
