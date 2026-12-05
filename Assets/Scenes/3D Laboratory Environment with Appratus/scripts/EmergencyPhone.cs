using UnityEngine;

// Téléphone d'urgence du labo. Chaque touche appelle un service (198, 190, 197).
public class EmergencyPhone : MonoBehaviour
{
    [SerializeField] private string stepId = "appeler";

    private AudioSource audioSource;

    private void Awake()
    {
        audioSource = SoundFactory.Source3D(gameObject, SoundFactory.Beep("Bip", 440f, 0.8f, 0.4f), false, 6f);
    }

    public void Dial(string number, string service)
    {
        audioSource.Play();

        ScenarioManager sm = ScenarioManager.Instance;
        if (sm == null || !sm.Running) return;

        if (!sm.HasStep(stepId))
        {
            sm.onFeedback.Invoke("Call to " + number + ": not needed for this emergency");
            return;
        }

        // Bon service pour cette urgence ?
        string expected = sm.Current != null ? sm.Current.emergencyNumber : "198";
        if (number != expected)
        {
            sm.ReportMistake("Wrong number! " + service + " is not the right service here");
            return;
        }

        if (sm.TryCompleteStep(stepId))
            sm.onFeedback.Invoke(service + ": 'Help is on the way, get to safety'");
    }
}
