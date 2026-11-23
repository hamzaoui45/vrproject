using UnityEngine;
using UnityEngine.InputSystem;

// Déplacement du joueur avec le CharacterController (marche, saut, gravité).
// La caméra est gérée par FirstPersonLook.
[RequireComponent(typeof(CharacterController))]
public class PlayerMotor : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 4f;     // Vitesse de déplacement
    [SerializeField] private float gravity = -9.81f;   // Force de la gravité
    [SerializeField] private float jumpHeight = 1.0f;  // Hauteur du saut

    private CharacterController controller;
    private InputAction moveAction;
    private InputAction jumpAction;
    private Vector3 velocity;
    private bool jumpRequested;

    public bool IsGrounded { get; private set; }

    private void Awake()
    {
        // Récupère le CharacterController sur le joueur
        controller = GetComponent<CharacterController>();

        // On cherche les actions par leur nom : aucune touche dans le code
        moveAction = InputSystem.actions.FindAction("Move");
        jumpAction = InputSystem.actions.FindAction("Jump");
    }

    // Action ponctuelle (saut) : on s'abonne à l'événement de l'action
    private void OnEnable()
    {
        jumpAction.performed += OnJump;
    }

    private void OnDisable()
    {
        jumpAction.performed -= OnJump;
    }

    // Appelée automatiquement quand l'action Jump est déclenchée (Espace, bouton A...)
    private void OnJump(InputAction.CallbackContext context)
    {
        jumpRequested = true;
    }

    private void Update()
    {
        // 1. Vérifie si le joueur est au sol
        IsGrounded = controller.isGrounded;
        if (IsGrounded && velocity.y < 0f)
        {
            velocity.y = -2f; // Garde le joueur bien collé au sol
        }

        // 2. Lit l'action Move (valeur continue : ZQSD / WASD / stick) sous forme de Vector2
        Vector2 moveInput = moveAction.ReadValue<Vector2>();

        // Direction relative au personnage (FPS)
        Vector3 direction = transform.right * moveInput.x + transform.forward * moveInput.y;
        direction = Vector3.ClampMagnitude(direction, 1f); // évite la diagonale plus rapide

        // Déplace le joueur horizontalement
        controller.Move(direction * moveSpeed * Time.deltaTime);

        // 3. Saut : vitesse initiale pour atteindre la hauteur voulue
        if (jumpRequested && IsGrounded)
        {
            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }
        jumpRequested = false;

        // 4. Applique la gravité au fil du temps
        velocity.y += gravity * Time.deltaTime;

        // Applique le mouvement vertical (saut + gravité)
        controller.Move(velocity * Time.deltaTime);
    }
}
