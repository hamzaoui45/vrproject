using UnityEngine;
using UnityEngine.InputSystem;

// Caméra FPS, sur la Main Camera (enfant du Player).
// Gauche/droite : on tourne le joueur. Haut/bas : on incline seulement la caméra.
// Exécuté avant PlayerMotor pour que le joueur soit déjà tourné quand il avance.
[DefaultExecutionOrder(-10)]
public class FirstPersonLook : MonoBehaviour
{
    [SerializeField] private Transform playerBody;          // racine du personnage
    [SerializeField] private float sensitivity = 0.1f;      // degrés par unité de delta
    [SerializeField] private float minPitch = -85f;
    [SerializeField] private float maxPitch = 85f;

    private InputAction lookAction;
    private float pitch;

    private void Start()
    {
        lookAction = InputSystem.actions.FindAction("Look");
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        Vector2 look = lookAction.ReadValue<Vector2>();

        // Yaw : on tourne le corps du personnage
        playerBody.Rotate(Vector3.up, look.x * sensitivity);

        // Pitch : on incline uniquement la caméra, avec limites
        pitch = Mathf.Clamp(pitch - look.y * sensitivity, minPitch, maxPitch);
        transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }
}
