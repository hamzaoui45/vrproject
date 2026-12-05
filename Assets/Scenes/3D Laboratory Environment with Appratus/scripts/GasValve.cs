using UnityEngine;

// Vanne de gaz de la paillasse : on la tourne d'un quart de tour pour fermer le gaz.
public class GasValve : MonoBehaviour, IInteractable
{
    [SerializeField] private GasLeak leak;
    [SerializeField] private Transform handle;
    [SerializeField] private string stepId = "fermer_gaz";

    private bool closed;

    public string Prompt => closed ? "Gas valve closed" : "E: close the gas valve";

    public void Interact()
    {
        if (closed) return;

        ScenarioManager sm = ScenarioManager.Instance;
        if (sm != null && !sm.TryCompleteStep(stepId)) return;

        closed = true;
        leak.Close();
        if (handle != null) handle.Rotate(0f, 90f, 0f, Space.Self);
    }
}
