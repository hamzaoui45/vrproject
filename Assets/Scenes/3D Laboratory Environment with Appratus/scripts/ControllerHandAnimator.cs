using UnityEngine;
using UnityEngine.InputSystem;

// Main 3D à la place du contrôleur (chapitre 6, §1.1) : lit la valeur du grip
// (XRI Left/Right Interaction/Select Value) et la transmet au paramètre « Grip » de l'Animator,
// dont le Blend Tree mélange MainOuverte (0) et MainFermee (1).
public class ControllerHandAnimator : MonoBehaviour
{
    [SerializeField] private Animator handAnimator;
    [SerializeField] private InputActionReference gripValue;
    private static readonly int Grip = Animator.StringToHash("Grip");

    private void Awake()
    {
        if (handAnimator == null)
            handAnimator = GetComponentInChildren<Animator>();
    }

    private void Update()
    {
        if (handAnimator == null || gripValue == null || gripValue.action == null)
            return;

        float value = Mathf.Clamp01(gripValue.action.ReadValue<float>());
        handAnimator.SetFloat(Grip, value, 0.08f, Time.deltaTime);
    }
}
