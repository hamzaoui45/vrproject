using UnityEngine;

// Une touche du téléphone d'urgence
public class PhoneKey : MonoBehaviour, IInteractable
{
    [SerializeField] private EmergencyPhone phone;
    [SerializeField] private string number = "198";
    [SerializeField] private string service = "Protection civile";

    public string Prompt => "E : appeler le " + number + " (" + service + ")";

    public void Interact()
    {
        phone.Dial(number, service);
    }
}
