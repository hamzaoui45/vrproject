using UnityEngine;

// Lampe torche : E pour la prendre (clavier) ou Grip (VR, XR Grab Interactable).
// L'étape « lampe » est validée quand on la prend, même si ce n'est pas encore son tour.
public class Flashlight : HandHeldItem
{
    [SerializeField] private string stepId = "lampe";

    private bool taken;

    public override string Prompt => held ? "E: put down the flashlight" : "E: take the flashlight";

    private void Start()
    {
        if (ScenarioManager.Instance != null)
            ScenarioManager.Instance.onStepCompleted.AddListener(CheckScenarioStep);
    }

    private void OnDestroy()
    {
        if (ScenarioManager.Instance != null)
            ScenarioManager.Instance.onStepCompleted.RemoveListener(CheckScenarioStep);
    }

    protected override void PickUp()
    {
        base.PickUp();
        OnTaken();
    }

    // Branchée sur selectEntered du XR Grab Interactable (VR)
    public void OnTaken()
    {
        taken = true;
        CheckScenarioStep();
    }

    private void CheckScenarioStep()
    {
        ScenarioManager sm = ScenarioManager.Instance;
        if (taken && sm != null && sm.IsCurrentStep(stepId))
            sm.TryCompleteStep(stepId);
    }
}
