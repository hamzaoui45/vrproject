using System;
using UnityEngine;
using UnityEngine.InputSystem;

// Vise un objet interactif avec un raycast et l'utilise avec l'action Interact
// (touche E au clavier, bouton Nord à la manette, Grip/Select en XR).
// Il ne s'occupe pas de l'affichage : il prévient l'UI avec l'événement PromptChanged.
public class PlayerInteractor : MonoBehaviour
{
    [SerializeField] private float range = 3.5f;
    [SerializeField] private float assistRadius = 0.15f;      // aide à la visée
    [SerializeField] private Transform cam;                   // caméra du joueur
    [SerializeField] private LayerMask interactMask = ~0;     // couches que le rayon peut toucher

    // Envoyé quand le texte d'indication change (null = rien à viser)
    public event Action<string> PromptChanged;

    private InputAction interactAction;
    private IInteractable current;
    public IInteractable Current => current;
    private string lastPrompt;

    private void Awake()
    {
        // L'action est trouvée une seule fois, par son nom
        interactAction = InputSystem.actions.FindAction("Interact");
    }

    private void Start()
    {
        // On garde la référence à la caméra au lieu de la chercher à chaque frame
        if (cam == null) cam = Camera.main.transform;
    }

    // On s'abonne à l'action Interact
    private void OnEnable()
    {
        interactAction.performed += OnInteract;
    }

    private void OnDisable()
    {
        interactAction.performed -= OnInteract;
    }

    // Appelée automatiquement quand l'action Interact est déclenchée (E, bouton Nord, Grip XR)
    private void OnInteract(InputAction.CallbackContext context)
    {
        if (current != null) current.Interact();
    }

    private void Update()
    {
        current = null;

        // 1. Rayon fin (précis) ; 2. sinon rayon épais : pas besoin de viser au pixel près
        if (Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, range, interactMask, QueryTriggerInteraction.Ignore))
            current = hit.collider.GetComponentInParent<IInteractable>();
        if (current == null && Physics.SphereCast(cam.position, assistRadius, cam.forward, out RaycastHit wide, range, interactMask, QueryTriggerInteraction.Ignore))
            current = wide.collider.GetComponentInParent<IInteractable>();

        // On prévient l'UI seulement quand le texte change
        string prompt = current != null ? current.Prompt : null;
        if (prompt != lastPrompt)
        {
            lastPrompt = prompt;
            PromptChanged?.Invoke(prompt);
        }
    }
}
