using UnityEngine;

// Bouton « RINSE » à côté de l'évier de la hotte : vide le bécher pour refaire un test
public class RinseButton : MonoBehaviour, IInteractable
{
    [SerializeField] private MixingStation station;
    public string Prompt => "E: rinse the beaker (new test)";
    public void Interact()
    {
        if (station != null) station.Rinse();
    }
}
