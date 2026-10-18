using UnityEngine;
using UnityEngine.InputSystem;

public class TestPlayer : MonoBehaviour
{
    public Transform cam;
    public float speed = 4f;
    public float lookSpeed = 0.1f;
    CharacterController cc;
    float pitch;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        Cursor.lockState = CursorLockMode.Locked;
    }

    void Update()
    {
        var k = Keyboard.current;
        float x = (k.dKey.isPressed ? 1 : 0) - ((k.aKey.isPressed || k.qKey.isPressed) ? 1 : 0);
        float z = ((k.wKey.isPressed || k.zKey.isPressed) ? 1 : 0) - (k.sKey.isPressed ? 1 : 0);

        Vector2 look = Mouse.current.delta.ReadValue() * lookSpeed;
        transform.Rotate(0, look.x, 0);
        pitch = Mathf.Clamp(pitch - look.y, -80f, 80f);
        cam.localRotation = Quaternion.Euler(pitch, 0, 0);

        cc.SimpleMove((transform.right * x + transform.forward * z) * speed);
    }
}