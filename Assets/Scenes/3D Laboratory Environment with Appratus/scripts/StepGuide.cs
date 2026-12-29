using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;

// Guide de la tâche en cours : un faisceau lumineux au-dessus de l'objet à utiliser,
// avec le nom de la tâche et la distance. Toujours visible pendant la journée de travail
// (apprentissage) ; pendant une urgence, il n'apparaît qu'après 30 s sans progrès (indice).
public class StepGuide : MonoBehaviour
{
    private static readonly string[] IdFields = { "stepId", "equipmentId", "helpStepId", "evacuateStepId", "guideStepId", "heatStepId", "id" };
    private static readonly Color GuideColor = new Color(0.3f, 0.95f, 1f);

    private readonly Dictionary<string, List<Component>> map = new Dictionary<string, List<Component>>();
    private GameObject beam, ring;
    private TextMeshPro label;
    private int lastCompleted = -1;
    private string lastStep;
    private float stepSince, nextCheck;
    private Transform target;
    private string text;

    private void Start()
    {
        var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        mat.SetColor("_BaseColor", GuideColor);
        beam = Prim(PrimitiveType.Cylinder, mat, "Guide - faisceau");
        ring = Prim(PrimitiveType.Cylinder, mat, "Guide - anneau");
        var go = new GameObject("Guide - texte");
        label = go.AddComponent<TextMeshPro>();
        label.alignment = TextAlignmentOptions.Center;
        label.fontStyle = FontStyles.Bold;
        label.color = Color.white;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.fontMaterial.EnableKeyword("OUTLINE_ON");
        label.outlineWidth = 0.25f;
        label.outlineColor = new Color(0f, 0.15f, 0.2f, 1f);
        BuildMap();
        Show(false);
    }

    private GameObject Prim(PrimitiveType type, Material mat, string name)
    {
        var g = GameObject.CreatePrimitive(type);
        g.name = name;
        Destroy(g.GetComponent<Collider>());
        var r = g.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g;
    }

    // Quel objet de la scène correspond à quel identifiant de tâche ?
    private void BuildMap()
    {
        foreach (MonoBehaviour mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            for (System.Type t = mb.GetType(); t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                foreach (string name in IdFields)
                {
                    FieldInfo f = t.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                    if (f == null || f.FieldType != typeof(string)) continue;
                    string id = (f.GetValue(mb) as string)?.Trim().ToLowerInvariant();
                    if (string.IsNullOrEmpty(id)) continue;
                    if (!map.TryGetValue(id, out var list)) map[id] = list = new List<Component>();
                    if (!list.Contains(mb)) list.Add(mb);
                }
        }
    }

    private Transform Resolve(string id)
    {
        if (id == "badge_entree" && !BadgeCard.PlayerHasBadge)
        {
            var badge = FindAnyObjectByType<BadgeCard>();
            if (badge != null) return badge.transform;
        }
        if (id == "eteindre")
        {
            FireExtinguisher held = null;
            foreach (var fe in FindObjectsByType<FireExtinguisher>(FindObjectsSortMode.None))
                if (fe.IsHeld || (fe.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>() is var g && g != null && g.isSelected && !(g.firstInteractorSelecting is UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor))) held = fe;
            if (held == null)
            {
                var fe = FindAnyObjectByType<FireExtinguisher>();
                if (fe != null) return fe.transform;
            }
        }
        // Hotte : chauffe -> panneau HOT PLATE ; expérience libre -> bécher
        if (id == "chauffer" || id == "chauffer_libre" || id == "verser" || id == "melanger")
        {
            var station = FindAnyObjectByType<MixingStation>();
            if (station != null)
            {
                if ((id == "chauffer" || id == "chauffer_libre") && station.HeatControl != null) return station.HeatControl;
                Transform beaker = station.transform.Find("Bécher");
                return beaker != null ? beaker : station.transform;
            }
        }
        if (!map.TryGetValue(id, out var list)) return null;
        foreach (Component c in list)
        {
            if (c == null || !c.gameObject.activeInHierarchy) continue;
            if (c is MixingStation)
            {
                Transform beaker = c.transform.Find("Bécher");
                return beaker != null ? beaker : c.transform;
            }
            return c.transform;
        }
        return null;
    }

    private void Update()
    {
        ScenarioManager sm = ScenarioManager.Instance;
        if (Time.time >= nextCheck)
        {
            nextCheck = Time.time + 0.3f;
            target = null;
            if (sm != null && sm.Running && !sm.Finished)
            {
                string id = sm.Steps[sm.CompletedSteps].id.Trim().ToLowerInvariant();
                if (id != lastStep || sm.CompletedSteps != lastCompleted) { lastStep = id; lastCompleted = sm.CompletedSteps; stepSince = Time.time; }
                bool workday = sm.Current != null && sm.Current.isWorkday;
                if (workday || Time.time - stepSince > 30f)
                {
                    target = Resolve(id);
                    text = sm.Steps[sm.CompletedSteps].description.Replace(": ", ":\n");
                }
            }
        }

        if (target == null) { Show(false); return; }
        Show(true);

        Bounds b = new Bounds(target.position, Vector3.zero);
        bool init = false;
        foreach (Renderer r in target.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r.GetComponent<TMP_Text>() != null || !r.enabled) continue;
            if (!init) { b = r.bounds; init = true; } else b.Encapsulate(r.bounds);
        }
        float top = Mathf.Min(b.max.y, target.position.y + 2.2f);
        Vector3 basePos = new Vector3(b.center.x, top + 0.03f, b.center.z);
        float pulse = 1f + Mathf.Sin(Time.time * 4f) * 0.12f;

        // Faisceau vers le haut, arrêté par la planche ou le plafond au-dessus (il ne traverse plus l'étagère)
        float beamLength = 1.2f;
        if (Physics.Raycast(basePos + Vector3.up * 0.02f, Vector3.up, out RaycastHit above, 1.2f, ~LayerMask.GetMask("Ignore Raycast", "UI"), QueryTriggerInteraction.Ignore))
            beamLength = Mathf.Max(0.05f, above.distance - 0.02f);
        beam.transform.position = basePos + Vector3.up * (beamLength * 0.5f);
        beam.transform.localScale = new Vector3(0.02f, beamLength * 0.5f, 0.02f);
        // Anneau lumineux qui « respire » autour de l'objet
        float ringSize = Mathf.Clamp(Mathf.Max(b.size.x, b.size.z) * 1.6f, 0.15f, 0.8f) * pulse;
        ring.transform.position = new Vector3(b.center.x, b.min.y + 0.01f, b.center.z);
        ring.transform.localScale = new Vector3(ringSize, 0.004f, ringSize);

        Camera cam = Camera.main;
        if (cam == null) return;
        float dist = Vector3.Distance(cam.transform.position, target.position);
        // Étiquette devant l'objet, côté joueur, à hauteur des yeux de l'objet
        Vector3 toCam = cam.transform.position - b.center; toCam.y = 0f;
        Vector3 labelPos = b.center + (toCam.sqrMagnitude > 0.01f ? toCam.normalized * Mathf.Min(0.45f, dist * 0.4f) : Vector3.zero) + Vector3.up * (b.extents.y + 0.18f);
        label.text = text + "\n<color=#9FEFFF>" + dist.ToString("0.0") + " m</color>";
        label.transform.position = labelPos;
        label.fontSize = Mathf.Clamp(dist * 0.18f, 0.35f, 1.6f);
        label.transform.rotation = Quaternion.LookRotation(label.transform.position - cam.transform.position);
    }

    private void Show(bool on)
    {
        if (beam.activeSelf != on) { beam.SetActive(on); ring.SetActive(on); label.gameObject.SetActive(on); }
    }
}
