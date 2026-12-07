using UnityEngine;
using UnityEngine.InputSystem;

// Passer la tâche en cours quand on est bloqué (ex. extincteur vide) :
// maintenir A / X (bouton principal d'une manette) ou Retour arrière au clavier pendant 1,5 s.
// La tâche est marquée « passée » (pénalité de score, ligne dans le débriefing) et le scénario continue.
public class SkipTaskInput : MonoBehaviour
{
    [SerializeField] private float holdTime = 1.5f;

    private InputAction action;
    private float heldFor;
    private bool announced;
    private float cooldownUntil;

    private void Awake()
    {
        action = new InputAction("Passer la tâche", InputActionType.Button);
        action.AddBinding("<Keyboard>/backspace");
        action.AddBinding("<XRController>{LeftHand}/primaryButton");
        action.AddBinding("<XRController>{RightHand}/primaryButton");
    }

    private void OnEnable() => action.Enable();
    private void OnDisable() => action.Disable();

    private void Update()
    {
        ScenarioManager sm = ScenarioManager.Instance;
        bool usable = sm != null && sm.Running && !sm.Finished && Time.time >= cooldownUntil;
        if (!usable || !action.IsPressed())
        {
            heldFor = 0f;
            announced = false;
            return;
        }

        heldFor += Time.deltaTime;
        if (!announced)
        {
            announced = true;
            sm.onFeedback.Invoke("Keep holding to SKIP: " + sm.Steps[sm.CompletedSteps].description);
        }
        if (heldFor < holdTime) return;

        heldFor = 0f;
        announced = false;
        cooldownUntil = Time.time + 1f;
        sm.SkipCurrentStep();
    }
}
