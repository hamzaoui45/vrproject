using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Menu Tools > VR > Self Test > Hotte et experience libre
// 1) Journée : la commande HOT PLATE est visible et atteignable au rayon, on chauffe à 60 °C puis OFF.
// 2) Expérience libre : plusieurs mélanges (réactions aléatoires), on note l'issue de chacun.
[InitializeOnLoad]
public static class FreeLabTest
{
    private const string Key = "FreeLabTestMode";
    static FreeLabTest()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if (s != PlayModeStateChange.EnteredPlayMode) return;
            int mode = EditorPrefs.GetInt(Key, 0);
            if (mode == 0) return;
            EditorPrefs.DeleteKey(Key);
            new GameObject("FreeLabTest").AddComponent<FreeLabTestRunner>().mode = mode;
        };
    }

    [MenuItem("Tools/VR/Self Test/Hotte et experience libre")]
    public static void Run() { EditorPrefs.SetInt(Key, 1); EditorApplication.EnterPlaymode(); }

    [MenuItem("Tools/VR/Self Test/Experience libre (melanges)")]
    public static void RunFree() { EditorPrefs.SetInt(Key, 2); EditorApplication.EnterPlaymode(); }
}

public class FreeLabTestRunner : MonoBehaviour
{
    public int mode;
    private readonly StringBuilder log = new StringBuilder();
    private void Log(string s) { log.AppendLine("[" + Time.time.ToString("F1") + "] " + s); File.WriteAllText("selftest_freelab.txt", log.ToString()); }

    private ChemicalBottle Bottle(Chemical c) => FindObjectsByType<ChemicalBottle>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(b => b.Chemical == c);

    private IEnumerator Start()
    {
        yield return new WaitForSeconds(1f);
        Application.logMessageReceived += (m, st, t) => { if (t == LogType.Error || t == LogType.Exception) Log("ERREUR CONSOLE : " + m); };
        var sm = ScenarioManager.Instance;
        sm.onFeedback.AddListener(m => Log("   feedback: " + m));
        var director = FindAnyObjectByType<ScenarioDirector>();
        var station = FindAnyObjectByType<MixingStation>();
        Log("Commande HOT PLATE : " + (station.HeatControl != null ? station.HeatControl.position.ToString("F2") : "ABSENTE"));

        if (mode == 1)
        {
            director.StartWorkday();
            yield return new WaitForSeconds(0.5f);
            // Visée : depuis la place du joueur devant la hotte, le rayon touche-t-il la commande ?
            Vector3 panel = station.HeatControl.position;
            Vector3 toRoom = (panel - station.transform.Find("Bécher").position); toRoom.y = 0; toRoom.Normalize();
            Vector3 eye = panel + toRoom * 0.9f + Vector3.up * 0.35f;
            bool hit = Physics.Raycast(eye, (panel - eye).normalized, out RaycastHit h, 3f, ~0, QueryTriggerInteraction.Ignore);
            Log("Rayon depuis la place du joueur vers la commande : touche " + (hit ? h.collider.name : "rien") + (hit && h.collider.transform == station.HeatControl ? " (OK)" : " (BLOQUÉ)"));

            // Joueur devant la hotte, regard vers le bécher : photo de la vue
            var cam = Camera.main;
            var origin = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
            var cc = origin.GetComponent<CharacterController>();
            cc.enabled = false;
            Vector3 stand = panel + toRoom * 0.75f; stand.y = origin.transform.position.y;
            origin.transform.position = stand + (origin.transform.position - cam.transform.position).WithY(0f);
            cc.enabled = true;

            // HCl + NaOH puis chauffe via la commande (sélection VR simulée)
            while (!sm.IsCurrentStep("melange")) sm.SkipCurrentStep();
            station.PourBottle(Bottle(Chemical.HCl));
            station.PourBottle(Bottle(Chemical.NaOH));
            yield return new WaitForSeconds(0.3f);
            Log("Étape : " + sm.Steps[Mathf.Min(sm.CompletedSteps, sm.Steps.Count - 1)].id);
            var simple = station.HeatControl.GetComponent<XRSimpleInteractable>();
            NearFarInteractor hand = FindObjectsByType<NearFarInteractor>(FindObjectsSortMode.None).First(n => n.transform.parent.name.Contains("Right"));
            hand.interactionManager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)simple);
            yield return null;
            hand.interactionManager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)simple);
            Log("Après un appui VR sur la commande : plaque " + station.HeaterLevel + " (1 = LOW attendu)");
            Time.timeScale = 6f;
            while (station.Temperature < 60.5f) yield return null;
            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.5f);
            Shot(cam.transform.position, station.transform.Find("Bécher").position + Vector3.up * 0.15f, "photo_hotte_chauffe.png");
            hand.interactionManager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)simple); yield return null;
            hand.interactionManager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)simple); yield return null;
            hand.interactionManager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)simple); yield return null;
            hand.interactionManager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)simple);
            yield return new WaitForSeconds(0.5f);
            Log("Chauffe : " + station.Temperature.ToString("F0") + " °C, plaque " + station.HeaterLevel + " | étapes " + sm.CompletedSteps + "/" + sm.Steps.Count + (sm.Finished ? " TERMINÉ" : ""));
        }
        else
        {
            director.StartFreeLab();
            yield return new WaitForSeconds(0.5f);
            Log("Scénario : " + sm.Current.title + " | mode libre " + MixingStation.FreeMode);
            var mixes = new[]
            {
                new[] { Chemical.HCl, Chemical.NaOH },
                new[] { Chemical.Ethanol, Chemical.NaOH },
                new[] { Chemical.HCl, Chemical.Ammoniaque },
                new[] { Chemical.Javel, Chemical.Ethanol },
                new[] { Chemical.HCl, Chemical.NaOH, Chemical.Ammoniaque },
                new[] { Chemical.Javel, Chemical.HCl },
            };
            foreach (var mix in mixes)
            {
                station.Rinse();
                yield return new WaitForSeconds(0.2f);
                foreach (var c in mix) { station.PourBottle(Bottle(c)); yield return new WaitForSeconds(0.2f); }
                Log("MÉLANGE " + string.Join(" + ", mix) + " -> échoué " + station.Failed + " | " + station.LastEvent + " | feu " + FireHazard.AnyBurning);
                if (!station.Failed && station.Temperature < 60f)
                {
                    station.SetHeater(2);
                    Time.timeScale = 6f;
                    float t0 = Time.time;
                    while (!station.Failed && station.Temperature < 80f && Time.time - t0 < 40f) yield return null;
                    Time.timeScale = 1f;
                    station.SetHeater(0);
                    Log("   chauffé HIGH -> " + station.Temperature.ToString("F0") + " °C | échoué " + station.Failed + " | " + station.LastEvent);
                }
                if (mix.Length == 3) Shot(station.transform.Find("Bécher").position + new Vector3(1.4f, 0.4f, 0.6f), station.transform.Find("Bécher").position, "photo_melange_libre.png");
            }
            Log("Urgence déclenchée : " + (sm.Current != null ? sm.Current.title : "-"));
            // Explosion forcée (elle est aléatoire) : vérifie qu'elle s'exécute sans erreur
            station.Rinse();
            yield return new WaitForSeconds(0.2f);
            station.PourBottle(Bottle(Chemical.Ethanol));
            typeof(MixingStation).GetMethod("Explosion", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(station, new object[] { "TEST explosion" });
            yield return new WaitForSeconds(0.08f);
            Vector3 bk = station.transform.Find("Bécher").position;
            Shot(bk + new Vector3(1.6f, 0.5f, -0.6f), bk, "photo_explosion.png");
            yield return new WaitForSeconds(1f);
            Log("Explosion : échoué " + station.Failed + " | feu " + FireHazard.AnyBurning + " | " + station.LastEvent);
        }
        Log("FIN DU TEST");
        EditorApplication.ExitPlaymode();
    }

    private void Shot(Vector3 from, Vector3 at, string file)
    {
        var go = new GameObject("Photo");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 65f; cam.nearClipPlane = 0.05f;
        go.transform.position = from;
        go.transform.LookAt(at);
        var rt = new RenderTexture(960, 640, 24);
        cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(960, 640, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 960, 640), 0, 0); tex.Apply();
        File.WriteAllBytes(file, tex.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null; Destroy(rt); Destroy(go);
    }
}

static class Vec3Ext
{
    public static Vector3 WithY(this Vector3 v, float y) => new Vector3(v.x, y, v.z);
}
