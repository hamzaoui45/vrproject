using UnityEngine;
using UnityEngine.InputSystem;

// S'accroupir pour passer sous la fumée.
//  - Casque : on peut simplement se baisser physiquement, ou appuyer sur Y / B (bouton secondaire)
//  - Simulateur / clavier : touche F (ou l'action « Crouch » du projet, touche C en mode bureau)
// On abaisse le point de vue (Camera Offset de l'XR Origin, ou la caméra du joueur clavier).
public class CrouchControl : MonoBehaviour
{
    [SerializeField] private Transform viewPoint;          // objet à abaisser
    [SerializeField] private float crouchDepth = 0.75f;
    [SerializeField] private float speed = 3f;

    public static bool Crouched { get; private set; }

    private InputAction action;
    private InputAction projectCrouch;
    private float baseY;
    private bool baseRead;
    private float offset;

    // Accroupissement retiré de l'application (demande après tests) : le composant reste dans la scène
    // mais ne fait plus rien. La fumée reste au-dessus de la tête du joueur debout (SmokeLayer).
    private void Awake()
    {
        Crouched = false;
        enabled = false;
        return;
#pragma warning disable CS0162
        action = new InputAction("Accroupi", InputActionType.Button);
        action.AddBinding("<Keyboard>/f");
        action.AddBinding("<XRController>{LeftHand}/secondaryButton");
        action.AddBinding("<XRController>{RightHand}/secondaryButton");
        action.performed += _ => Toggle();
        if (InputSystem.actions != null) projectCrouch = InputSystem.actions.FindAction("Crouch");
#pragma warning restore CS0162
    }

    private void OnEnable()
    {
        if (action == null) return;
        action.Enable();
        if (projectCrouch != null) projectCrouch.performed += OnProjectCrouch;
    }

    private void OnDisable()
    {
        if (action == null) return;
        action.Disable();
        if (projectCrouch != null) projectCrouch.performed -= OnProjectCrouch;
    }

    private void OnProjectCrouch(InputAction.CallbackContext c) => Toggle();

    public void Toggle()
    {
        if (!enabled) return;
        Crouched = !Crouched;
        ScenarioManager.Instance?.onFeedback.Invoke(Crouched ? "Crouching: you are below the smoke" : "Standing");
    }

    private void LateUpdate()
    {
        if (viewPoint == null) return;
        if (!baseRead) { baseY = viewPoint.localPosition.y; baseRead = true; }
        offset = Mathf.MoveTowards(offset, Crouched ? -crouchDepth : 0f, speed * Time.deltaTime);
        Vector3 p = viewPoint.localPosition;
        p.y = baseY + offset;
        viewPoint.localPosition = p;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Crouched = false;
}
