using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;

// Diagnostic : ce que chaque main vise réellement pendant le jeu + matériaux bizarres
public static class AimDiagnostics
{
    [MenuItem("Tools/VR/Diagnostic visee")]
    public static void Dump()
    {
        var sb = new StringBuilder();
        var sk = Object.FindAnyObjectByType<SimulatorKeys>();
        if (sk != null) sb.AppendLine("Clavier téléportation : dernier impact " + sk.LastHit);
        if (Camera.main != null) sb.AppendLine("Caméra " + Path(Camera.main.transform) + " pos " + Camera.main.transform.position.ToString("F2") + " local " + Camera.main.transform.localPosition.ToString("F2") + " parent local " + Camera.main.transform.parent.localPosition.ToString("F2") + " crouched " + CrouchControl.Crouched);
        foreach (NearFarInteractor nf in Object.FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            sb.AppendLine("== " + Path(nf.transform) + " active " + nf.isActiveAndEnabled + " hover " + nf.hasHover + " sel " + nf.hasSelection
                + " filter " + (nf.targetFilter != null ? nf.targetFilter.GetType().Name : "none") + " hoverFilters " + nf.hoverFilters.count);
            foreach (var h in nf.interactablesHovered) sb.AppendLine("   hovered: " + ((Component)h).name);
            foreach (var h in nf.interactablesSelected) sb.AppendLine("   selected: " + ((Component)h).name);
            var far = nf.GetComponentInChildren<CurveInteractionCaster>(true);
            if (far != null && far.castOrigin != null)
            {
                sb.AppendLine("   far origin " + far.castOrigin.name + " pos " + far.castOrigin.position.ToString("F2") + " fwd " + far.castOrigin.forward.ToString("F2") + " cone " + far.coneCastAngle + " enabled " + far.enabled);
                var hits = Physics.RaycastAll(far.castOrigin.position, far.castOrigin.forward, 10f, ~0, QueryTriggerInteraction.Collide);
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                for (int i = 0; i < Mathf.Min(6, hits.Length); i++)
                    sb.AppendLine("     ray hit " + hits[i].distance.ToString("F2") + " " + Path(hits[i].collider.transform) + " layer " + LayerMask.LayerToName(hits[i].collider.gameObject.layer)
                        + " interactable " + (hits[i].collider.GetComponentInParent<XRBaseInteractable>() != null));
            }
            var list = new List<IXRInteractable>();
            nf.GetValidTargets(list);
            foreach (var t in list) sb.AppendLine("   valid: " + ((Component)t).name);
            sb.AppendLine("   interactionLayers " + nf.interactionLayers.value + " raycastMask? ");
        }
        sb.AppendLine("== Matériaux non URP sur des renderers actifs :");
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            foreach (Material m in r.sharedMaterials)
                if (m != null && m.shader != null && !m.shader.name.StartsWith("Universal") && !m.shader.name.StartsWith("TextMeshPro") && !m.shader.name.StartsWith("Shader Graphs") && !m.shader.name.StartsWith("Hidden/Universal"))
                    sb.AppendLine("   " + Path(r.transform) + " : " + m.name + " (" + m.shader.name + ")" + " pos " + r.bounds.center.ToString("F1"));
        sb.AppendLine("== CharacterControllers :");
        foreach (CharacterController cc in Object.FindObjectsByType<CharacterController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            sb.AppendLine("   " + Path(cc.transform) + " enabled " + cc.enabled + " r " + cc.radius + " h " + cc.height + " center " + cc.center + " pos " + cc.transform.position.ToString("F2") + " skin " + cc.skinWidth + " layer " + LayerMask.LayerToName(cc.gameObject.layer));
        foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            string n = mb.GetType().Name;
            if (n.Contains("BodyTransformer") || n.Contains("Locomotion") || n.Contains("ContinuousMove") || n.Contains("Gravity") || n.Contains("Teleportation") && !n.Contains("Area") && !n.Contains("Anchor"))
                sb.AppendLine("   comp " + n + " on " + Path(mb.transform) + " enabled " + mb.enabled);
        }
        sb.AppendLine("== Grands objets sans collider :");
        int count = 0;
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            Bounds b = r.bounds;
            if (b.size.y < 0.4f || Mathf.Max(b.size.x, b.size.z) < 0.35f || b.center.y > 2.2f) continue;
            if (b.size.x > 8f || b.size.z > 8f) continue;
            Transform root = r.transform;
            bool has = r.GetComponentInParent<Collider>() != null || r.GetComponentInChildren<Collider>() != null;
            if (!has && r.transform.parent != null) has = r.transform.parent.GetComponentInChildren<Collider>() != null;
            if (has) continue;
            if (count++ < 80) sb.AppendLine("   " + Path(r.transform) + " size " + b.size.ToString("F2") + " at " + b.center.ToString("F1"));
        }
        sb.AppendLine("   total " + count);
        File.WriteAllText("aim_diag.txt", sb.ToString());
        Debug.Log("Diagnostic écrit dans aim_diag.txt");
    }

    // Photo des personnages (vérifie leur matériau) : caméra temporaire devant chacun
    [MenuItem("Tools/VR/Photo personnages")]
    public static void PhotoNpcs()
    {
        int i = 0;
        var list = new List<Transform>();
        foreach (var n in Object.FindObjectsByType<NPCRoam>(FindObjectsSortMode.None)) list.Add(n.transform);
        foreach (var n in Object.FindObjectsByType<PanickedColleague>(FindObjectsSortMode.None)) list.Add(n.transform);
        foreach (Transform t in list)
        {
            var go = new GameObject("Photo");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 40f;
            go.transform.position = t.position + t.forward * 2.6f + Vector3.up * 1.2f;
            go.transform.LookAt(t.position + Vector3.up * 0.9f);
            var rt = new RenderTexture(640, 480, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(640, 480, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 640, 480), 0, 0);
            tex.Apply();
            File.WriteAllBytes("npc_" + (i++) + ".png", tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);
        }
        Debug.Log("Photos : " + i);
    }

    [MenuItem("Tools/VR/Demo hotte (Play)")]
    public static void DemoHood()
    {
        var d = Object.FindAnyObjectByType<ScenarioDirector>();
        if (d != null) d.StartWorkday();
        var st = Object.FindAnyObjectByType<MixingStation>();
        foreach (var b in Resources.FindObjectsOfTypeAll<ChemicalBottle>())
            if (b.gameObject.scene.IsValid() && (b.Chemical == Chemical.HCl || b.Chemical == Chemical.NaOH)) st.PourBottle(b);
        st.SetHeater(1);
    }

    [MenuItem("Tools/VR/Photo hotte et guide")]
    public static void PhotoHood()
    {
        Shot(new Vector3(-4.75f, 1.55f, 2.4f), new Vector3(-5.95f, 1.25f, 2.4f), "photo_hotte.png", 55f);
        Shot(new Vector3(-5.2f, 1.6f, 2.5f), new Vector3(-6.02f, 1.62f, 1.7f), "photo_ecran.png", 45f);
        Shot(new Vector3(-5.2f, 1.6f, 2.3f), new Vector3(-6.0f, 1.62f, 3.1f), "photo_affiche.png", 45f);
        var cam = Camera.main;
        if (cam != null) Shot(cam.transform.position, cam.transform.position + cam.transform.forward, "photo_vue.png", 70f);
    }

    static void Shot(Vector3 from, Vector3 at, string file, float fov)
    {
        var go = new GameObject("Photo");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = fov;
        go.transform.position = from;
        go.transform.LookAt(at);
        var rt = new RenderTexture(960, 640, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(960, 640, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 960, 640), 0, 0);
        tex.Apply();
        File.WriteAllBytes(file, tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(go);
    }

    [MenuItem("Tools/VR/Test prompt")]
    public static void TestPrompt()
    {
        var ui = Object.FindAnyObjectByType<InteractionPromptUI>();
        if (ui != null) ui.Show("Grip: take your badge");
    }

    private static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
}
