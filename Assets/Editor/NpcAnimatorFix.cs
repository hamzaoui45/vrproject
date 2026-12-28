using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Menu Tools > VR > Corriger animations PNJ
// Ajoute au contrôleur existant la transition Vertige -> Marche blessée (victime aveuglée guidée
// vers la douche oculaire : sans elle, le technicien glissait au sol en jouant le vertige).
public static class NpcAnimatorFix
{
    private const string Path = "Assets/Scenes/3D Laboratory Environment with Appratus/Characters/NPCController.controller";

    [MenuItem("Tools/VR/Corriger animations PNJ")]
    public static void Run()
    {
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Path);
        var sm = ctrl.layers[0].stateMachine;
        AnimatorState dizzy = sm.states.Select(s => s.state).First(s => s.name == "Dizzy");
        AnimatorState walk = sm.states.Select(s => s.state).First(s => s.name == "InjuredWalk");
        bool has = dizzy.transitions.Any(t => t.destinationState == walk);
        if (!has)
        {
            var t = dizzy.AddTransition(walk);
            t.hasExitTime = false;
            t.duration = 0.3f;
            t.AddCondition(AnimatorConditionMode.If, 0f, "Injured");
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
        }
        var log = new System.Text.StringBuilder("Dizzy -> InjuredWalk : " + (has ? "deja presente" : "ajoutee") + "\n");

        // Toux au sol : le clip Mixamo gardait le bassin à hauteur debout (le technicien flottait).
        // On mesure la hauteur du bassin sur le vrai modèle et on corrige le décalage vertical du clip.
        FixHeight("NPC@LyingCough", 0.22f, 0.5f, log);
        System.IO.File.WriteAllText("npc_fix.txt", log.ToString());
        Debug.Log(log.ToString());
    }

    private const string Anims = "Assets/Scenes/3D Laboratory Environment with Appratus/Characters/Animations/";

    private static void FixHeight(string file, float targetHips, float at, System.Text.StringBuilder log)
    {
        string path = Anims + file + ".fbx";
        var mi = (ModelImporter)AssetImporter.GetAtPath(path);
        var clips = mi.clipAnimations.Length > 0 ? mi.clipAnimations : mi.defaultClipAnimations;
        clips[0].heightFromFeet = false;
        clips[0].keepOriginalPositionY = true;
        clips[0].lockRootHeightY = true;
        clips[0].heightOffset = 0f;
        mi.clipAnimations = clips;
        mi.SaveAndReimport();
        float h0 = HipsHeight(path, at);
        clips = mi.clipAnimations;
        clips[0].heightOffset = targetHips - h0;
        mi.clipAnimations = clips;
        mi.SaveAndReimport();
        float h1 = HipsHeight(path, at);
        if (Mathf.Abs(h1 - targetHips) > 0.1f)
        {
            clips = mi.clipAnimations;
            clips[0].heightOffset = h0 - targetHips;   // l'autre signe
            mi.clipAnimations = clips;
            mi.SaveAndReimport();
            h1 = HipsHeight(path, at);
        }
        log.AppendLine(file + " : bassin " + h0.ToString("F2") + " m -> " + h1.ToString("F2") + " m (offset " + mi.clipAnimations[0].heightOffset.ToString("F2") + ")");
    }

    // Hauteur du bassin au-dessus de la racine, clip joué sur le modèle du technicien
    private static float HipsHeight(string clipPath, float at)
    {
        var clip = AssetDatabase.LoadAllAssetsAtPath(clipPath).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Scientifiques/Medical_Male_01/Medical_Male_01.fbx");
        var go = Object.Instantiate(prefab);
        go.transform.position = new Vector3(0, -300, 0);
        var anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
        anim.avatar = AssetDatabase.LoadAllAssetsAtPath("Assets/Characters/Scientifiques/Medical_Male_01/Medical_Male_01.fbx").OfType<Avatar>().First();
        clip.SampleAnimation(go, clip.length * at);
        float h = anim.GetBoneTransform(HumanBodyBones.Hips).position.y - go.transform.position.y;
        Object.DestroyImmediate(go);
        return h;
    }
}
