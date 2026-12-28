using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

// Menu Tools > VR > Self Test > PNJ chute et yeux
// Fait tomber le technicien, mesure s'il touche le sol, vérifie qu'on peut le viser, le relève,
// puis rejoue la projection dans les yeux et le guidage vers la douche oculaire (photos + journal).
[InitializeOnLoad]
public static class NpcTest
{
    private const string Key = "NpcTestMode";

    static NpcTest()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if (s != PlayModeStateChange.EnteredPlayMode || !EditorPrefs.GetBool(Key, false)) return;
            EditorPrefs.DeleteKey(Key);
            new GameObject("NpcTest").AddComponent<NpcTestRunner>();
        };
    }

    [MenuItem("Tools/VR/Self Test/PNJ chute et yeux")]
    public static void Run()
    {
        EditorPrefs.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }
}

public class NpcTestRunner : MonoBehaviour
{
    private readonly StringBuilder log = new StringBuilder();
    private NPCRoam npc;
    private Animator anim;
    private static readonly string[] States = { "Locomotion", "PickUp", "Wave", "Dizzy", "Collapse", "LyingCough", "GetUp", "InjuredWalk" };

    private void Log(string s)
    {
        log.AppendLine("[" + Time.time.ToString("F1") + "] " + s);
        File.WriteAllText("selftest_npc.txt", log.ToString());
    }

    private void Call(string method) =>
        typeof(NPCRoam).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(npc, null);

    private string AnimState()
    {
        var info = anim.GetCurrentAnimatorStateInfo(0);
        foreach (string n in States) if (info.IsName(n)) return n + " " + info.normalizedTime.ToString("F2");
        return "?";
    }

    private void Measure(string label)
    {
        var smr = npc.GetComponentInChildren<SkinnedMeshRenderer>();
        Bounds b = smr.bounds;
        var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
        var head = anim.GetBoneTransform(HumanBodyBones.Head);
        float floor = npc.transform.position.y;
        if (Physics.Raycast(hips.position + Vector3.up * 0.1f, Vector3.down, out RaycastHit hit, 5f, ~0, QueryTriggerInteraction.Ignore))
            floor = hit.collider.transform.IsChildOf(npc.transform) ? floor : hit.point.y;
        float lowest = float.MaxValue;
        foreach (var bone in new[] { HumanBodyBones.Hips, HumanBodyBones.Head, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.Chest })
        {
            var t = anim.GetBoneTransform(bone);
            if (t != null) lowest = Mathf.Min(lowest, t.position.y);
        }
        var cap = npc.GetComponent<CapsuleCollider>();
        Log(label + " | anim " + AnimState() + " | sol " + floor.ToString("F2") + " | racine " + npc.transform.position.y.ToString("F2")
            + " | bassin " + (hips.position.y - floor).ToString("F2") + " m | tête " + (head.position.y - floor).ToString("F2")
            + " m | os le plus bas " + (lowest - floor).ToString("F2") + " m | mesh bas " + (b.min.y - floor).ToString("F2")
            + " haut " + (b.max.y - floor).ToString("F2") + " | décalage bassin/racine " + Flat(hips.position - npc.transform.position).ToString("F2")
            + " m | collider " + (cap ? cap.bounds.center.ToString("F2") + " taille " + cap.bounds.size.ToString("F2") : "-")
            + " | bassin dans collider " + (cap != null && cap.bounds.Contains(hips.position)));
    }

    private static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }

    private void AimCheck(string label)
    {
        var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
        var chest = anim.GetBoneTransform(HumanBodyBones.Chest) ?? hips;
        int ok = 0, n = 0;
        foreach (Vector3 dir in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
        {
            Vector3 from = chest.position + dir * 1.6f + Vector3.up * 1.2f;
            n++;
            if (Physics.Raycast(from, (chest.position - from).normalized, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<NPCRoam>() == npc) ok++;
        }
        Log(label + " : rayon vers le torse depuis 4 côtés -> touche le technicien " + ok + "/" + n);
    }

    private void Photo(string file, Vector3 offset)
    {
        var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
        var go = new GameObject("Photo");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 55f;
        cam.nearClipPlane = 0.05f;
        go.transform.position = hips.position + offset;
        go.transform.LookAt(hips.position);
        var rt = new RenderTexture(800, 520, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(800, 520, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 800, 520), 0, 0);
        tex.Apply();
        File.WriteAllBytes(file, tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Destroy(rt);
        Destroy(go);
    }

    private IEnumerator Start()
    {
        yield return new WaitForSeconds(1f);
        npc = FindAnyObjectByType<NPCRoam>();
        anim = npc.GetComponentInChildren<Animator>();
        Application.logMessageReceived += (m, st, t) => { if (t == LogType.Error || t == LogType.Exception) Log("ERREUR CONSOLE : " + m); };
        var agent = npc.GetComponent<NavMeshAgent>();

        // Endroit dégagé du labo pour les photos
        if (NavMesh.SamplePosition(new Vector3(-2.5f, 0f, 3.5f), out NavMeshHit open, 3f, NavMesh.AllAreas)) agent.Warp(open.position);
        yield return new WaitForSeconds(0.5f);
        Measure("Debout");

        // --- Malaise et chute ---
        Call("StartDizzy");
        yield return new WaitForSeconds(1.5f);
        Measure("Vertige");
        for (int i = 0; i < 6; i++) { yield return new WaitForSeconds(1f); Measure("Chute +" + (i + 1) + " s"); }
        AimCheck("Au sol");
        Photo("npc_sol_cote.png", new Vector3(2.2f, 0.9f, 0.4f));
        Photo("npc_sol_dessus.png", new Vector3(0.3f, 2.2f, -1.2f));

        // --- Se relève puis marche blessé ---
        Call("StartGettingUp");
        for (int i = 0; i < 7; i++) { yield return new WaitForSeconds(1f); Measure("Relevé +" + (i + 1) + " s"); }
        Photo("npc_releve.png", new Vector3(1.8f, 0.6f, 1.2f));
        yield return new WaitForSeconds(1.5f);
        Log("Marche blessé : vitesse " + agent.velocity.magnitude.ToString("F2") + " | anim " + AnimState());

        // --- Projection dans les yeux puis guidage ---
        agent.ResetPath();
        if (NavMesh.SamplePosition(new Vector3(-2.5f, 0f, 3.5f), out open, 3f, NavMesh.AllAreas)) agent.Warp(open.position);
        typeof(NPCRoam).GetField("state", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(npc, 0);   // Patrol
        typeof(NPCRoam).GetMethod("SetLying", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(npc, new object[] { false });
        npc.GetComponent<NPCAnimator>().SetInjured(false);
        yield return new WaitForSeconds(1f);
        npc.SufferEyeSplash();
        yield return new WaitForSeconds(2f);
        Measure("Yeux touchés");
        Call("GuideToEyewash");
        for (int i = 0; i < 4; i++)
        {
            yield return new WaitForSeconds(1f);
            Log("Guidé +" + (i + 1) + " s : vitesse " + agent.velocity.magnitude.ToString("F2") + " | anim " + AnimState());
        }
        Photo("npc_guide.png", new Vector3(1.8f, 0.6f, 1.2f));
        Log("FIN DU TEST");
        EditorApplication.ExitPlaymode();
    }
}
