using System.Collections;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Menu Tools > VR > Self Test > Prise en main
// Prend chaque objet dans la main droite, fait marcher et tourner le joueur, et mesure l'écart
// maximal entre l'objet et la main (retard / tremblement), puis photographie l'objet tenu.
[InitializeOnLoad]
public static class GrabTest
{
    private const string Key = "GrabTestMode";

    static GrabTest()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if (s != PlayModeStateChange.EnteredPlayMode || !EditorPrefs.GetBool(Key, false)) return;
            EditorPrefs.DeleteKey(Key);
            new GameObject("GrabTest").AddComponent<GrabTestRunner>();
        };
    }

    [MenuItem("Tools/VR/Self Test/Prise en main")]
    public static void Run()
    {
        EditorPrefs.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }
}

public class GrabTestRunner : MonoBehaviour
{
    private readonly StringBuilder log = new StringBuilder();
    private void Log(string s)
    {
        log.AppendLine("[" + Time.time.ToString("F1") + "] " + s);
        File.WriteAllText("selftest_prise.txt", log.ToString());
    }

    private IEnumerator Start()
    {
        yield return new WaitForSeconds(1f);
        Application.logMessageReceived += (m, st, t) => { if (t == LogType.Error || t == LogType.Exception) Log("ERREUR CONSOLE : " + m); };
        NearFarInteractor hand = null;
        foreach (var nf in FindObjectsByType<NearFarInteractor>(FindObjectsSortMode.None))
            if ((nf.transform.parent != null ? nf.transform.parent.name : nf.name).Contains("Right")) hand = nf;
        var manager = hand.interactionManager;
        var origin = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        var cc = origin.GetComponent<CharacterController>();
        Camera cam = Camera.main;
        int manip = 0, total = 0;
        foreach (var ac in FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Attachment.InteractionAttachController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        { total++; if (ac.useManipulationInput) manip++; }
        Log("Joystick qui fait tourner l'objet tenu (manipulation) : actif sur " + manip + "/" + total + " mains (attendu 0)");

        string[] names = { "Badge", "Extincteur", "Extincteur CO2", "Flacon Hydrochloric acid (HCl)", "Lampe torche" };
        int shot = 0;
        foreach (string n in names)
        {
            XRGrabInteractable grab = null;
            foreach (var g in FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (g.name == n) grab = g;
            if (grab != null && !grab.gameObject.activeInHierarchy) grab.gameObject.SetActive(true);
            if (grab == null) { Log(n + " : introuvable"); continue; }

            // Le joueur se place à côté de l'objet, regarde devant lui
            Vector3 p = grab.transform.position; p.y = origin.transform.position.y;
            cc.enabled = false;
            origin.transform.position = p - origin.transform.forward * 0.6f;
            cc.enabled = true;
            yield return null;

            if (grab.isSelected) manager.CancelInteractableSelection((IXRSelectInteractable)grab);
            yield return null;
            manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)grab);
            yield return new WaitForSeconds(0.4f);

            Transform a = grab.attachTransform;
            Transform h = hand.GetAttachTransform(grab);
            float maxGap = 0f;
            // Marche 1,5 s puis rotation 45° x2 (snap) puis rotation continue de la tête
            for (float t = 0; t < 1.5f; t += Time.deltaTime)
            {
                cc.Move(origin.transform.forward * 1.5f * Time.deltaTime);
                yield return null;
                maxGap = Mathf.Max(maxGap, Vector3.Distance(a.position, h.position));
            }
            origin.RotateAroundCameraUsingOriginUp(45f);
            yield return null; maxGap = Mathf.Max(maxGap, Vector3.Distance(a.position, h.position));
            origin.RotateAroundCameraUsingOriginUp(-45f);
            for (int i = 0; i < 20; i++)
            {
                hand.transform.parent.Rotate(0f, 3f, 0f, Space.Self);   // geste de la main
                yield return null;
                maxGap = Mathf.Max(maxGap, Vector3.Distance(a.position, h.position));
            }
            hand.transform.parent.Rotate(0f, -60f, 0f, Space.Self);
            yield return new WaitForSeconds(0.2f);

            // Extincteur : main inclinée vers le bas -> le corps doit rester vertical, le jet suivre la main
            var ext = grab.GetComponent<FireExtinguisher>();
            if (ext != null)
            {
                float maxTilt = 0f, maxAim = 0f;
                for (int i = 0; i < 30; i++)
                {
                    hand.transform.parent.Rotate(2f, 0f, 1f, Space.Self);   // pique et roule la manette
                    yield return null;
                    maxTilt = Mathf.Max(maxTilt, Vector3.Angle(grab.transform.up, Vector3.up));
                    var nz = ext.GetComponentInChildren<ParticleSystem>(true).transform;
                    maxAim = Mathf.Max(maxAim, Vector3.Angle(nz.forward, h.forward));
                }
                hand.transform.parent.Rotate(-60f, 0f, -30f, Space.Self);
                Log("   extincteur : inclinaison max du corps " + maxTilt.ToString("F1") + "° (attendu ~0) | écart jet/main " + maxAim.ToString("F1") + "° (attendu ~0) | poignée-main " + Vector3.Distance(a.position, h.position).ToString("F3") + " m");
            }
            Log(n + " : tenu " + grab.isSelected + " | mode " + grab.movementType + " | écart max objet-main pendant la marche et les gestes " + maxGap.ToString("F3") + " m | point de prise " + a.name + " " + a.localPosition.ToString("F2"));

            // Photo de la main qui tient l'objet
            var go = new GameObject("Photo");
            var pc = go.AddComponent<Camera>();
            pc.fieldOfView = 50f; pc.nearClipPlane = 0.02f;
            go.transform.position = h.position + cam.transform.right * 0.45f + Vector3.up * 0.15f - cam.transform.forward * 0.1f;
            go.transform.LookAt(h.position);
            var rt = new RenderTexture(640, 480, 24);
            pc.targetTexture = rt; pc.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(640, 480, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 640, 480), 0, 0); tex.Apply();
            File.WriteAllBytes("prise_" + (shot++) + ".png", tex.EncodeToPNG());
            RenderTexture.active = null; pc.targetTexture = null; Destroy(rt); Destroy(go);

            manager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)grab);
            yield return new WaitForSeconds(0.6f);
            var rb = grab.GetComponent<Rigidbody>();
            Log("   lâché : vitesse " + (rb ? rb.linearVelocity.magnitude.ToString("F2") : "-") + " m/s");
        }
        Log("FIN DU TEST");
        EditorApplication.ExitPlaymode();
    }
}
