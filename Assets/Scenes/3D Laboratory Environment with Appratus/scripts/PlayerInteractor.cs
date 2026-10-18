using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInteractor : MonoBehaviour
{
    public float range = 3f;
    public TMP_Text promptText;
    IInteractable current;

    void Update()
    {
        current = null;
        Transform cam = Camera.main.transform;

        if (Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, range))
            current = hit.collider.GetComponentInParent<IInteractable>();

        if (promptText != null)
        {
            promptText.gameObject.SetActive(current != null);
            if (current != null) promptText.text = current.Prompt;
        }

        if (current != null && Keyboard.current.eKey.wasPressedThisFrame)
            current.Interact();
    }
}