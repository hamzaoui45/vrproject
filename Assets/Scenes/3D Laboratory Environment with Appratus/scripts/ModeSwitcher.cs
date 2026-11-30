using UnityEngine;
using UnityEngine.UIElements;

// Choix du mode de jeu dans l'Inspector :
// Desktop = joueur FPS clavier/souris, VR = XR Origin (casque ou simulateur).
// En VR, l'interface passe dans le monde (devant le casque) car l'écran n'existe pas dans un casque.
[DefaultExecutionOrder(-1000)]
public class ModeSwitcher : MonoBehaviour
{
    [SerializeField] private bool desktopMode = true;
    [SerializeField] private GameObject desktopPlayer;
    [SerializeField] private GameObject xrOrigin;
    [SerializeField] private GameObject xrSimulator;

    [Header("Interface en VR")]
    [SerializeField] private UIDocument hud;
    [SerializeField] private PanelSettings worldSpacePanel;
    [SerializeField] private HudFollower hudFollower;
    [SerializeField] private VRHoverPrompts hoverPrompts;

    private void Awake()
    {
        desktopPlayer.SetActive(desktopMode);
        desktopPlayer.tag = desktopMode ? "Player" : "Untagged";

        xrOrigin.SetActive(!desktopMode);
        xrOrigin.tag = desktopMode ? "Untagged" : "Player";

        if (xrSimulator != null) xrSimulator.SetActive(!desktopMode);

        if (!desktopMode && hud != null && worldSpacePanel != null) hud.panelSettings = worldSpacePanel;
        if (hudFollower != null) hudFollower.enabled = !desktopMode;
        if (hoverPrompts != null) hoverPrompts.enabled = !desktopMode;
    }
}
