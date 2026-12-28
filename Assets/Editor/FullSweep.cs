using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Object = UnityEngine.Object;

// Menu Tools > VR > Self Test > Balayage complet
// 1) Audit statique de la scène (scripts manquants, références vides, XR, physique, matériaux, scénarios)
// 2) Joue la journée puis chaque exercice du début à la fin (tâches passées une à une), en relevant
//    toute erreur console, tout objet tombé sous le sol et tout PNJ sorti du NavMesh.
[InitializeOnLoad]
public static class FullSweep
{
    private const string Key = "FullSweepQueue";
    public const string Report = "sweep_report.txt";

    static FullSweep()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            string queue = EditorPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(queue)) return;
            if (s == PlayModeStateChange.EnteredPlayMode)
            {
                int run = int.Parse(queue.Split(',')[0]);
                new GameObject("FullSweep").AddComponent<FullSweepRunner>().run = run;
            }
            else if (s == PlayModeStateChange.EnteredEditMode)
            {
                var rest = queue.Split(',').Skip(1).ToArray();
                if (rest.Length == 0) { EditorPrefs.DeleteKey(Key); File.AppendAllText(Report, "\n=== BALAYAGE TERMINÉ ===\n"); return; }
                EditorPrefs.SetString(Key, string.Join(",", rest));
                EditorApplication.delayCall += () => EditorApplication.EnterPlaymode();
            }
        };
    }

    [MenuItem("Tools/VR/Self Test/Balayage complet")]
    public static void Run()
    {
        File.WriteAllText(Report, StaticAudit());
        var director = Object.FindAnyObjectByType<ScenarioDirector>();
        int n = director.Scenarios.Count;
        // -1 = journée de travail, puis chaque exercice
        EditorPrefs.SetString(Key, string.Join(",", new[] { -1 }.Concat(Enumerable.Range(0, n))));
        EditorApplication.EnterPlaymode();
    }

    [MenuItem("Tools/VR/Self Test/Audit statique")]
    public static void RunStatic() => File.WriteAllText(Report, StaticAudit());

    private static string StaticAudit()
    {
        var sb = new StringBuilder("=== AUDIT STATIQUE " + DateTime.Now + " ===\n");
        var all = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        // Scripts manquants
        int missing = 0;
        foreach (var go in all)
        {
            int m = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
            if (m > 0) { missing += m; sb.AppendLine("SCRIPT MANQUANT : " + PathOf(go.transform)); }
        }
        sb.AppendLine("Scripts manquants : " + missing);

        // Références vides dans nos scripts (champs [SerializeField] / publics)
        int empty = 0;
        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mb == null) continue;
            var t = mb.GetType();
            if (t.Namespace != null || t.Assembly.GetName().Name != "Assembly-CSharp") continue;
            var so = new SerializedObject(mb);
            var it = so.GetIterator();
            while (it.NextVisible(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue != null) continue;
                if (it.propertyPath.Contains("Array.data") || it.name == "m_Script") continue;
                sb.AppendLine("vide : " + t.Name + "." + it.propertyPath + " sur " + PathOf(mb.transform) + (mb.gameObject.activeInHierarchy ? "" : " (inactif)"));
                empty++;
            }
        }
        sb.AppendLine("Références vides : " + empty);

        // Caméras, audio, EventSystem
        var cams = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Where(c => c.enabled && c.targetTexture == null).ToList();
        sb.AppendLine("Caméras actives : " + cams.Count + " (" + string.Join(", ", cams.Select(c => c.name)) + ")");
        var listeners = Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Where(l => l.enabled).ToList();
        sb.AppendLine("Audio Listeners actifs : " + listeners.Count);
        sb.AppendLine("EventSystems actifs : " + Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None).Length);

        // Objets saisissables
        foreach (var g in Object.FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var cols = g.GetComponentsInChildren<Collider>(true).Where(c => !c.isTrigger).ToList();
            if (cols.Count == 0) sb.AppendLine("PRISE SANS COLLIDER : " + g.name);
            var rb = g.GetComponent<Rigidbody>();
            if (rb == null) sb.AppendLine("PRISE SANS RIGIDBODY : " + g.name);
            if (rb != null && !rb.isKinematic && g.GetComponentsInChildren<MeshCollider>(true).Any(m => !m.convex))
                sb.AppendLine("MESHCOLLIDER NON CONVEXE SUR CORPS PHYSIQUE : " + g.name);
            if (g.GetComponent<GrabPullAssist>() == null) sb.AppendLine("sans GrabPullAssist : " + g.name);
        }
        foreach (var rb in Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (!rb.isKinematic && rb.GetComponentsInChildren<MeshCollider>(true).Any(m => !m.convex && m.enabled))
                sb.AppendLine("MESHCOLLIDER NON CONVEXE SUR RIGIDBODY DYNAMIQUE : " + PathOf(rb.transform));

        // Supports : acceptent-ils au moins un objet ?
        var grabs = Object.FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var s in Object.FindObjectsByType<XRSocketInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (!grabs.Any(g => (g.interactionLayers.value & s.interactionLayers.value) != 0))
                sb.AppendLine("SUPPORT QUI N'ACCEPTE AUCUN OBJET : " + PathOf(s.transform));

        // Matériaux roses / absents
        int pink = 0;
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            foreach (var m in r.sharedMaterials)
            {
                if (r is ParticleSystemRenderer) continue;
                if (m == null) { sb.AppendLine("matériau absent : " + PathOf(r.transform)); pink++; }
                else if (m.shader == null || !m.shader.isSupported || m.shader.name.Contains("InternalError")) { sb.AppendLine("SHADER NON SUPPORTÉ (rose) : " + m.name + " sur " + PathOf(r.transform)); pink++; }
            }
        sb.AppendLine("Matériaux à problème : " + pink);

        // Sons
        foreach (var a in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (a.playOnAwake && a.clip == null && a.GetComponent<NPCVoice>() == null) sb.AppendLine("son sans clip (playOnAwake) : " + PathOf(a.transform));

        // PNJ sur le NavMesh
        foreach (var ag in Object.FindObjectsByType<NavMeshAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            bool on = NavMesh.SamplePosition(ag.transform.position, out NavMeshHit hit, 0.5f, NavMesh.AllAreas);
            sb.AppendLine("PNJ " + ag.name + " sur le NavMesh : " + on);
        }

        // Scénarios : chaque tâche a-t-elle un objet dans la scène qui la valide ?
        var ids = new HashSet<string>();
        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mb == null) continue;
            foreach (var f in mb.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                if (f.FieldType == typeof(string) && f.Name.ToLower().Contains("id"))
                {
                    var v = f.GetValue(mb) as string;
                    if (!string.IsNullOrEmpty(v)) ids.Add(v.Trim().ToLowerInvariant());
                }
        }
        foreach (var guid in AssetDatabase.FindAssets("t:ScenarioDefinition"))
        {
            var def = AssetDatabase.LoadAssetAtPath<ScenarioDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            var dup = def.steps.GroupBy(s => s.id.Trim().ToLowerInvariant()).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            var orphan = def.steps.Select(s => s.id.Trim().ToLowerInvariant()).Where(id => !ids.Contains(id)).ToList();
            sb.AppendLine("Scénario « " + def.title + " » : " + def.steps.Count + " tâches" + (dup.Count > 0 ? " | TÂCHES EN DOUBLE : " + string.Join(", ", dup) : "")
                + (orphan.Count > 0 ? " | tâches validées par le code (pas d'objet avec cet id) : " + string.Join(", ", orphan) : ""));
        }

        // Validation OpenXR (Project Validation)
        try
        {
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("UnityEditor.XR.OpenXR.OpenXRProjectValidation")).FirstOrDefault(t => t != null);
            var ruleType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("UnityEngine.XR.OpenXR.Features.OpenXRFeature+ValidationRule")).FirstOrDefault(t => t != null);
            if (type != null && ruleType != null)
            {
                var list = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(ruleType));
                type.GetMethod("GetCurrentValidationIssues").Invoke(null, new object[] { list, BuildTargetGroup.Standalone });
                sb.AppendLine("Validation OpenXR (PC) : " + list.Count + " problème(s)");
                foreach (var r in list)
                    sb.AppendLine("   " + ((bool)ruleType.GetField("error").GetValue(r) ? "ERREUR " : "avertissement ") + ruleType.GetField("message").GetValue(r));
            }
            else sb.AppendLine("Validation OpenXR : API introuvable");
        }
        catch (Exception e) { sb.AppendLine("Validation OpenXR : " + e.Message); }

        sb.AppendLine("Version Unity : " + Application.unityVersion + " | pipeline : " + (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline ? UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.name : "Built-in"));
        return sb.ToString();
    }

    public static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}

public class FullSweepRunner : MonoBehaviour
{
    public int run;
    private readonly StringBuilder log = new StringBuilder();
    private readonly Dictionary<string, int> errors = new Dictionary<string, int>();
    private readonly Dictionary<string, int> warnings = new Dictionary<string, int>();
    private readonly HashSet<string> fallen = new HashSet<string>();

    private void Log(string s) => log.AppendLine("  [" + Time.time.ToString("F0") + "] " + s);

    private void OnLog(string msg, string stack, LogType type)
    {
        string key = msg.Split('\n')[0];
        if (key.Length > 220) key = key.Substring(0, 220);
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
        {
            string where = stack.Split('\n').FirstOrDefault(l => l.Contains("Assets/")) ?? "";
            key += where.Length > 0 ? "  <" + where.Trim() + ">" : "";
            errors[key] = errors.TryGetValue(key, out int n) ? n + 1 : 1;
        }
        else if (type == LogType.Warning) warnings[key] = warnings.TryGetValue(key, out int n) ? n + 1 : 1;
    }

    private IEnumerator Start()
    {
        Application.logMessageReceived += OnLog;
        yield return new WaitForSeconds(1f);
        var director = FindAnyObjectByType<ScenarioDirector>();
        var sm = ScenarioManager.Instance;
        string name = run < 0 ? "Journée de travail" : director.Scenarios[run].title;
        log.AppendLine("\n=== " + name + " ===");
        sm.onFeedback.AddListener(m => { if (m.Contains("!")) Log("feedback : " + m); });

        if (run < 0) director.StartWorkday(); else director.StartDrill(run);
        float t0 = Time.time;
        bool emergencyBegun = run >= 0;
        int skipped = 0;
        string lastStep = "";

        // On laisse chaque tâche 5 s (les PNJ réagissent), puis on la passe
        while (Time.time - t0 < 240f)
        {
            yield return new WaitForSeconds(5f);
            Check();
            if (sm.Current != null && !sm.Current.isWorkday) emergencyBegun = true;
            if (sm.Finished && emergencyBegun) break;
            if (sm.Running && !sm.Finished)
            {
                string step = sm.Steps[sm.CompletedSteps].id;
                if (step == lastStep || true)
                {
                    sm.SkipCurrentStep();
                    skipped++;
                }
                lastStep = step;
            }
            else if (!emergencyBegun && run < 0 && sm.Finished)
            {
                // Journée finie : l'urgence arrive quelques secondes plus tard
            }
        }
        yield return new WaitForSeconds(4f);
        Check();
        Log("Fin : scénario « " + (sm.Current ? sm.Current.title : "-") + " » " + sm.CompletedSteps + "/" + sm.Steps.Count + " | tâches passées " + skipped
            + " | durée " + (Time.time - t0).ToString("F0") + " s" + (sm.Finished && emergencyBegun ? " | TERMINÉ" : " | NON TERMINÉ"));

        foreach (var npc in FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None))
            Log("PNJ " + npc.name + " : position " + npc.transform.position.ToString("F1") + " | sur le NavMesh " + npc.isOnNavMesh);

        log.AppendLine("  Erreurs console : " + errors.Values.Sum());
        foreach (var e in errors) log.AppendLine("    ERREUR x" + e.Value + " : " + e.Key);
        log.AppendLine("  Avertissements console : " + warnings.Values.Sum() + " (" + warnings.Count + " différents)");
        foreach (var w in warnings.OrderByDescending(w => w.Value).Take(8)) log.AppendLine("    avert. x" + w.Value + " : " + w.Key);
        File.AppendAllText(FullSweep.Report, log.ToString());
        Application.logMessageReceived -= OnLog;
        UnityEditor.EditorApplication.ExitPlaymode();
    }

    // Objets tombés à travers le sol, PNJ hors NavMesh
    private void Check()
    {
        foreach (var rb in FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
            if (rb.transform.position.y < -1f && fallen.Add(rb.name)) Log("OBJET TOMBÉ SOUS LE SOL : " + FullSweep.PathOf(rb.transform) + " y=" + rb.transform.position.y.ToString("F1"));
        foreach (var ag in FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None))
            if (ag.enabled && !ag.isOnNavMesh && fallen.Add("nav " + ag.name)) Log("PNJ HORS NAVMESH : " + ag.name + " " + ag.transform.position.ToString("F1"));
        var cam = Camera.main;
        if (cam != null && cam.transform.position.y < -0.5f && fallen.Add("cam")) Log("JOUEUR SOUS LE SOL : " + cam.transform.position);
    }
}
