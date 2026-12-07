using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Retour visuel « comme dans un jeu VR » :
//  - l'objet visé reçoit un contour lumineux,
//  - une étiquette flottante au-dessus dit ce que fera le bouton (« Grip: call 190 (SAMU) »),
//  - petite vibration de la manette quand on passe sur une nouvelle cible.
// Fonctionne aussi en mode clavier (objet visé par la caméra).
public class AimHighlighter : MonoBehaviour
{
    private static readonly Color OutlineColor = new Color(0.25f, 0.95f, 1f, 1f);

    private NearFarInteractor right, left;
    private PlayerInteractor desktop;
    private Material outline, ringMat;
    private TextMeshPro label;
    private Component current;
    private readonly List<GameObject> shells = new List<GameObject>();

    private void Start()
    {
        foreach (NearFarInteractor nf in FindObjectsByType<NearFarInteractor>(FindObjectsSortMode.None))
        {
            string n = nf.transform.parent != null ? nf.transform.parent.name : nf.name;
            if (n.Contains("Right")) right = nf; else left = nf;
        }
        desktop = FindAnyObjectByType<PlayerInteractor>();

        // Contour : coque légèrement agrandie dont on ne dessine que l'arrière (silhouette)
        outline = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        outline.SetColor("_BaseColor", OutlineColor);
        outline.SetFloat("_Cull", 1f);   // faces avant cachées
        outline.renderQueue = 2450;
        ringMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        ringMat.SetColor("_BaseColor", OutlineColor);

        var go = new GameObject("Étiquette de visée");
        label = go.AddComponent<TextMeshPro>();
        label.alignment = TextAlignmentOptions.Center;
        label.fontStyle = FontStyles.Bold;
        label.color = Color.white;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.fontMaterial.EnableKeyword("OUTLINE_ON");
        label.outlineWidth = 0.25f;
        label.outlineColor = new Color(0f, 0.1f, 0.15f, 1f);
        go.SetActive(false);
    }

    private void Update()
    {
        // Le panneau des tâches flottant (UI Toolkit dans le monde) a un collider invisible
        // d'1,3 m devant le joueur : il arrêtait le rayon des manettes. Il n'a pas de bouton -> on l'enlève.
        if (Time.frameCount % 20 != 0) return;
        foreach (UnityEngine.UIElements.UIDocument doc in FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None))
            foreach (Collider c in doc.GetComponentsInChildren<Collider>())
                if (c.enabled) c.enabled = false;
    }

    private void LateUpdate()
    {
        NearFarInteractor hand;
        Component target = TargetOf(right, out hand);
        if (target == null) target = TargetOf(left, out hand);
        if (target == null && hand == null && desktop != null && desktop.isActiveAndEnabled)
            target = desktop.Current as Component;

        if (target != current)
        {
            Clear();
            current = target;
            if (current != null)
            {
                BuildOutline(current);
                Buzz(hand);
            }
        }
        UpdateLabel();
    }

    // Ce que vise la main (rien si elle tient déjà quelque chose)
    private static Component TargetOf(NearFarInteractor h, out NearFarInteractor hand)
    {
        hand = null;
        if (h == null || !h.isActiveAndEnabled || h.hasSelection || !h.hasHover) return null;
        hand = h;
        return h.interactablesHovered[0] as Component;
    }

    private void BuildOutline(Component target)
    {
        int count = 0;
        // Objet fusionné par le « static batching » : son maillage d'origine n'est plus accessible -> contour de sa boîte
        foreach (Renderer r in target.GetComponentsInChildren<Renderer>())
            if (r.isPartOfStaticBatch)
            {
                Bounds b = BoundsOf(target);
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(box.GetComponent<Collider>());
                box.name = "Contour";
                box.transform.position = b.center;
                box.transform.localScale = b.size * 1.04f + Vector3.one * 0.01f;
                box.GetComponent<MeshRenderer>().sharedMaterial = outline;
                shells.Add(box);
                return;
            }
        foreach (Renderer r in target.GetComponentsInChildren<Renderer>())
        {
            if (count >= 40 || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer || r.GetComponent<TMP_Text>() != null) continue;
            if (r is MeshRenderer mr)
            {
                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var shell = new GameObject("Contour");
                shell.transform.SetParent(mr.transform, false);
                float s = Grow(mr.bounds);
                shell.transform.localScale = Vector3.one * s;
                shell.transform.localPosition = mf.sharedMesh.bounds.center * (1f - s);   // agrandi autour de son centre
                shell.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var sr = shell.AddComponent<MeshRenderer>();
                sr.sharedMaterials = Fill(outline, mf.sharedMesh.subMeshCount);
                sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                shells.Add(shell);
                count++;
            }
            else if (r is SkinnedMeshRenderer && count < 40)
            {
                // Personnage animé : anneau lumineux à ses pieds
                var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(ring.GetComponent<Collider>());
                ring.name = "Contour";
                ring.transform.SetParent(target.transform, false);
                ring.transform.localPosition = new Vector3(0f, 0.02f, 0f);
                ring.transform.localScale = new Vector3(0.9f, 0.01f, 0.9f);
                ring.GetComponent<MeshRenderer>().sharedMaterial = ringMat;
                shells.Add(ring);
                count = 40;
            }
        }
    }

    // Petits objets : contour plus épais (en proportion) pour rester visible
    private static float Grow(Bounds b)
    {
        float size = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        return 1f + Mathf.Clamp(0.012f / Mathf.Max(size, 0.01f), 0.02f, 0.12f);
    }

    private static Material[] Fill(Material m, int n)
    {
        var arr = new Material[Mathf.Max(1, n)];
        for (int i = 0; i < arr.Length; i++) arr[i] = m;
        return arr;
    }

    private void Clear()
    {
        foreach (GameObject s in shells) if (s != null) Destroy(s);
        shells.Clear();
    }

    private void UpdateLabel()
    {
        Camera cam = Camera.main;
        string text = current != null ? PromptFor(current) : null;
        if (label == null) return;
        if (cam == null || string.IsNullOrEmpty(text)) { label.gameObject.SetActive(false); return; }

        Bounds b = BoundsOf(current);
        Vector3 pos = b.center + Vector3.up * (Mathf.Min(b.extents.y, 0.6f) + 0.08f);
        float dist = Vector3.Distance(cam.transform.position, pos);
        label.text = text;
        label.fontSize = Mathf.Clamp(dist * 0.32f, 0.22f, 1.3f);
        label.transform.position = Vector3.MoveTowards(pos, cam.transform.position, 0.05f);   // un peu vers le joueur
        label.transform.rotation = Quaternion.LookRotation(label.transform.position - cam.transform.position);
        label.gameObject.SetActive(true);
    }

    private static string PromptFor(Component target)
    {
        var interactable = target.GetComponentInParent<IInteractable>();
        string text = interactable?.Prompt;
        if (string.IsNullOrEmpty(text)) return null;
        bool vr = target.GetComponentInParent<XRBaseInteractable>() != null && FindAnyObjectByType<NearFarInteractor>() != null
                  && FindAnyObjectByType<NearFarInteractor>().isActiveAndEnabled;
        return vr ? text.Replace("Left click", "Trigger").Replace("E:", "Grip:").Replace("| E", "| Grip") : text;
    }

    private static Bounds BoundsOf(Component c)
    {
        Renderer[] rs = c.GetComponentsInChildren<Renderer>();
        Bounds b = new Bounds(c.transform.position, Vector3.zero);
        bool init = false;
        foreach (Renderer r in rs)
        {
            if (r is ParticleSystemRenderer || r.GetComponent<TMP_Text>() != null || !r.enabled) continue;
            if (!init) { b = r.bounds; init = true; } else b.Encapsulate(r.bounds);
        }
        return b;
    }

    private static void Buzz(NearFarInteractor hand)
    {
        if (hand == null) return;
        var haptics = hand.GetComponentInParent<HapticImpulsePlayer>();
        if (haptics == null) haptics = hand.transform.parent != null ? hand.transform.parent.GetComponentInChildren<HapticImpulsePlayer>() : null;
        if (haptics != null) haptics.SendHapticImpulse(0.3f, 0.05f);
    }
}
