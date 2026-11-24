using UnityEngine;

// Choix du mode de jeu dans l'Inspector :
//  - Desktop : ancien joueur FPS (ZQSD / souris / E), pratique pour tester sans casque
//  - VR      : XR Origin + simulateur (ou casque)
[DefaultExecutionOrder(-100)]
public class ModeSwitcher : MonoBehaviour
{
    [SerializeField] private bool desktopMode = true;
    [SerializeField] private GameObject desktopPlayer;
    [SerializeField] private GameObject xrOrigin;
    [SerializeField] private GameObject xrSimulator;

    private void Awake()
    {
        if (desktopPlayer != null)
        {
            desktopPlayer.SetActive(desktopMode);
            desktopPlayer.tag = desktopMode ? "Player" : "Untagged";
        }
        if (xrOrigin != null)
        {
            xrOrigin.SetActive(!desktopMode);
            xrOrigin.tag = desktopMode ? "Untagged" : "Player";
        }
        if (xrSimulator != null) xrSimulator.SetActive(!desktopMode);
    }
}
