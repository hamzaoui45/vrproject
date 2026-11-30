using System.Collections;
using UnityEngine;

// Fenêtre du labo : elle s'ouvre (rotation autour de la charnière) pour aérer.
public class LabWindow : MonoBehaviour, IInteractable
{
    [SerializeField] private Transform hinge;
    [SerializeField] private float openAngle = 70f;
    [SerializeField] private GasLeak leak;
    [SerializeField] private string stepId = "aerer";

    private bool open;

    public string Prompt => open ? "Fenêtre ouverte" : "E : ouvrir la fenêtre";

    public void Interact()
    {
        if (open) return;

        ScenarioManager sm = ScenarioManager.Instance;
        if (sm != null && sm.HasStep(stepId) && !sm.TryCompleteStep(stepId)) return;

        open = true;
        if (leak != null) leak.Ventilate();
        StartCoroutine(Open());
    }

    private IEnumerator Open()
    {
        Quaternion start = hinge.localRotation;
        Quaternion end = start * Quaternion.Euler(0f, openAngle, 0f);
        for (float t = 0f; t < 1f; t += Time.deltaTime)
        {
            hinge.localRotation = Quaternion.Slerp(start, end, t);
            yield return null;
        }
        hinge.localRotation = end;
    }
}
