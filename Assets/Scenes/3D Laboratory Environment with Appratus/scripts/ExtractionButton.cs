using UnityEngine;

// Gros bouton « Extraction d'urgence » dans le labo : ventilation au maximum.
public class ExtractionButton : MonoBehaviour, IInteractable
{
    [SerializeField] private string stepId = "extraction";
    [SerializeField] private Transform cap;

    private bool pressed;

    public string Prompt => pressed ? "Extraction d'urgence en marche" : "E : activer l'extraction d'urgence";

    public void Interact()
    {
        if (pressed) return;
        pressed = true;
        if (cap != null) cap.localPosition += new Vector3(0f, 0f, -0.015f);
        if (VentilationSystem.Instance != null) VentilationSystem.Instance.SetMode(VentilationSystem.Mode.Boost);

        ScenarioManager sm = ScenarioManager.Instance;
        sm?.onFeedback.Invoke("Extraction d'urgence : ventilation au maximum");
        sm?.CompleteWhenCurrent(stepId);
    }
}
