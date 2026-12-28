using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// Aide des commandes sur la main gauche (comme une montre) : visible au début de la session,
// puis affichée / masquée avec le bouton Menu (≡) de la manette gauche, ou F2 au clavier.
public class ControlsHelpPanel : MonoBehaviour
{
    public const string Text =
        "<color=#FFC72C><b>CONTROLS</b></color>\n" +
        "<color=#FFC72C>Left stick</color>  walk\n" +
        "<color=#FFC72C>Right stick ← →</color>  turn 45°\n" +
        "<color=#FFC72C>Right stick ↑</color>  aim teleport, release to go\n" +
        "<color=#FFC72C>Grip</color>  grab / take\n" +
        "<color=#FFC72C>Trigger</color>  press buttons, use held object\n" +
        "<color=#FFC72C>Hold A / X</color>  skip task (-15 pts)\n" +
        "<color=#FFC72C>Menu (≡)</color>  show / hide this help";

    [SerializeField] private float showAtStart = 25f;

    private InputAction toggle;
    private GameObject panel;
    private Transform head;
    private bool visible = true;
    private float hideAt;

    private void Awake()
    {
        toggle = new InputAction("Aide", InputActionType.Button);
        toggle.AddBinding("<XRController>{LeftHand}/{MenuButton}");
        toggle.AddBinding("<XRController>{LeftHand}/menu");
        toggle.AddBinding("<Keyboard>/m");
        toggle.performed += _ => { visible = !visible; hideAt = float.MaxValue; };
        Build();
        hideAt = Time.time + showAtStart;
    }

    private void OnEnable() => toggle.Enable();
    private void OnDisable() => toggle.Disable();

    private void Build()
    {
        panel = new GameObject("Aide des commandes");
        panel.transform.SetParent(transform, false);
        panel.transform.localPosition = new Vector3(0.02f, 0.09f, 0.03f);

        var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(bg.GetComponent<Collider>());
        bg.transform.SetParent(panel.transform, false);
        bg.transform.localPosition = new Vector3(0.005f, 0.0275f, 0.002f);
        bg.transform.localScale = new Vector3(0.205f, 0.095f, 1f);
        var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        mat.SetColor("_BaseColor", new Color(0.043f, 0.075f, 0.12f, 1f));   // bleu nuit de l'interface
        bg.GetComponent<MeshRenderer>().sharedMaterial = mat;

        // Liseré jaune sécurité en haut du panneau (même identité que le HUD)
        var bar = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(bar.GetComponent<Collider>());
        bar.transform.SetParent(panel.transform, false);
        bar.transform.localPosition = new Vector3(0.005f, 0.0775f, 0.0015f);
        bar.transform.localScale = new Vector3(0.205f, 0.006f, 1f);
        var barMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        barMat.SetColor("_BaseColor", new Color(1f, 0.78f, 0.17f, 1f));
        bar.GetComponent<MeshRenderer>().sharedMaterial = barMat;

        var textGo = new GameObject("Texte");
        textGo.transform.SetParent(panel.transform, false);
        var t = textGo.AddComponent<TextMeshPro>();
        t.text = Text;
        t.fontSize = 0.075f;
        t.color = Color.white;
        t.alignment = TextAlignmentOptions.TopLeft;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.rectTransform.sizeDelta = new Vector2(0.19f, 0.135f);
    }

    private void LateUpdate()
    {
        if (Time.time > hideAt) { visible = false; hideAt = float.MaxValue; }
        if (panel.activeSelf != visible) panel.SetActive(visible);
        if (!visible) return;
        if (head == null && Camera.main != null) head = Camera.main.transform;
        if (head != null) panel.transform.rotation = Quaternion.LookRotation(panel.transform.position - head.position, Vector3.up);
    }
}
