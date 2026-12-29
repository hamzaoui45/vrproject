using System.Collections;
using System.IO;
using System.Text;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEngine;

// Menu Tools > VR > Self Test > Gaz et feu sur le joueur
// Place le joueur dans le nuage toxique puis près du feu ; mesure l'exposition, photographie la vue,
// vérifie le malaise et le réveil dehors.
[InitializeOnLoad]
public static class HazardTest
{
    private const string Key = "HazardTestMode";
    static HazardTest()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if (s != PlayModeStateChange.EnteredPlayMode || !EditorPrefs.GetBool(Key, false)) return;
            EditorPrefs.DeleteKey(Key);
            new GameObject("HazardTest").AddComponent<HazardTestRunner>();
        };
    }

    [MenuItem("Tools/VR/Self Test/Gaz et feu sur le joueur")]
    public static void Run() { EditorPrefs.SetBool(Key, true); EditorApplication.EnterPlaymode(); }
}

public class HazardTestRunner : MonoBehaviour
{
    private readonly StringBuilder log = new StringBuilder();
    private void Log(string s) { log.AppendLine("[" + Time.time.ToString("F1") + "] " + s); File.WriteAllText("selftest_hazard.txt", log.ToString()); }

    private void MoveTo(Vector3 p)
    {
        var origin = FindAnyObjectByType<XROrigin>();
        var cam = Camera.main;
        var cc = origin.GetComponent<CharacterController>();
        cc.enabled = false;
        Vector3 off = cam.transform.position - origin.transform.position; off.y = 0f;
        origin.transform.position = new Vector3(p.x, origin.transform.position.y, p.z) - off;
        cc.enabled = true;
    }

    private IEnumerator Start()
    {
        yield return new WaitForSeconds(1f);
        Application.logMessageReceived += (m, st, t) => { if (t == LogType.Error || t == LogType.Exception) Log("ERREUR CONSOLE : " + m); };
        var sm = ScenarioManager.Instance;
        sm.onFeedback.AddListener(m => Log("   feedback: " + m));
        FindAnyObjectByType<ScenarioDirector>().StartWorkday();
        yield return new WaitForSeconds(0.5f);

        // --- Gaz ---
        var cloud = FindAnyObjectByType<ToxicCloud>(FindObjectsInactive.Include);
        cloud.gameObject.SetActive(true);
        cloud.Release();
        MoveTo(cloud.transform.position + new Vector3(0.8f, 0f, 0f));
        yield return new WaitForSeconds(5f);
        Log("Gaz 5 s : exposition " + PlayerHazardEffects.Toxic.ToString("F2") + " | niveau nuage " + cloud.Level.ToString("F2"));
        ScreenCapture.CaptureScreenshot("hazard_gaz.png");
        float t0 = Time.time;
        Vector3 before = Camera.main.transform.position;
        while (PlayerHazardEffects.Toxic < 0.99f && Time.time - t0 < 30f) yield return null;
        Log("Exposition max après " + (Time.time - t0 + 5f).ToString("F0") + " s");
        yield return new WaitForSeconds(5f);
        Vector3 after = Camera.main.transform.position;
        Log("Malaise : joueur déplacé de " + Vector3.Distance(before, after).ToString("F1") + " m | exposition " + PlayerHazardEffects.Toxic.ToString("F2"));

        // --- Feu ---
        var fire = FindAnyObjectByType<FireHazard>(FindObjectsInactive.Include);
        for (Transform t = fire.transform; t != null; t = t.parent) if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
        Vector3 spot = fire.transform.position;
        fire.IgniteAt(spot, FireHazard.FireClass.Solvent, 0f);
        yield return new WaitForSeconds(0.5f);
        MoveTo(spot + new Vector3(0.5f, 0f, 0f));
        yield return new WaitForSeconds(2.5f);
        Log("Feu 2,5 s : chaleur " + PlayerHazardEffects.Heat.ToString("F2") + " | feu " + fire.IsBurning);
        ScreenCapture.CaptureScreenshot("hazard_feu.png");
        yield return new WaitForSeconds(6f);
        Log("Feu 8,5 s : chaleur " + PlayerHazardEffects.Heat.ToString("F2"));
        Log("FIN DU TEST");
        EditorApplication.ExitPlaymode();
    }
}
