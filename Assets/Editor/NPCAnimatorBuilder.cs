using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Menu Tools > Rebuild NPC Animator : recrée l'Animator Controller du NPC.
public static class NPCAnimatorBuilder
{
    private const string Root = "Assets/Scenes/3D Laboratory Environment with Appratus/Characters/";

    [MenuItem("Tools/Rebuild NPC Animator")]
    public static void Build()
    {
        string path = Root + "NPCController.controller";
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);

        // On vide l'ancien contenu
        while (controller.parameters.Length > 0) controller.RemoveParameter(0);
        while (controller.layers.Length > 0) controller.RemoveLayer(0);
        controller.AddLayer("Base Layer");
        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        // Paramètres
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Work", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Wave", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Dizzy", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Collapse", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("GetUp", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Injured", AnimatorControllerParameterType.Bool);

        // Locomotion : Blend Tree Idle / Walk / Run sur Speed
        AnimatorState locomotion = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        tree.AddChild(Clip("Animations/NPC@Idle.fbx"), 0f);
        tree.AddChild(Clip("Walking.fbx"), 1f);
        tree.AddChild(Clip("Animations/NPC@Run.fbx"), 2f);
        sm.defaultState = locomotion;

        // Autres états
        AnimatorState pickUp      = AddState(sm, "PickUp",      "Animations/NPC@PickUp.fbx",      new Vector3(300, 300), 1f);
        AnimatorState wave        = AddState(sm, "Wave",        "Animations/NPC@Wave.fbx",        new Vector3(550, 300), 1f);
        AnimatorState dizzy       = AddState(sm, "Dizzy",       "Animations/NPC@Dizzy.fbx",       new Vector3(550, 0), 1f);
        AnimatorState collapse    = AddState(sm, "Collapse",    "Animations/NPC@Collapse.fbx",    new Vector3(800, 0), 1f);
        AnimatorState lyingCough  = AddState(sm, "LyingCough",  "Animations/NPC@LyingCough.fbx",  new Vector3(1050, 0), 1f);
        AnimatorState getUp       = AddState(sm, "GetUp",       "Animations/NPC@GetUp.fbx",       new Vector3(1050, 200), 1.5f);
        AnimatorState injuredWalk = AddState(sm, "InjuredWalk", "Animations/NPC@InjuredWalk.fbx", new Vector3(800, 380), 1f);

        // Transitions
        OnCondition(locomotion, pickUp, "Work");
        AfterClip(pickUp, locomotion, 0.9f);

        OnCondition(locomotion, wave, "Wave");
        AfterClip(wave, locomotion, 4f);          // le clip boucle 4 fois

        OnCondition(locomotion, dizzy, "Dizzy");
        OnCondition(dizzy, collapse, "Collapse");
        OnCondition(locomotion, collapse, "Collapse");
        AfterClip(collapse, lyingCough, 0.95f);

        OnCondition(lyingCough, getUp, "GetUp");
        OnCondition(collapse, getUp, "GetUp");
        AfterClip(getUp, injuredWalk, 0.95f);

        // Victime aveuglée (vertige) que le joueur guide : elle marche blessée au lieu de glisser en vertige
        AnimatorStateTransition dizzyWalk = dizzy.AddTransition(injuredWalk);
        dizzyWalk.hasExitTime = false;
        dizzyWalk.duration = 0.3f;
        dizzyWalk.AddCondition(AnimatorConditionMode.If, 0f, "Injured");

        AnimatorStateTransition toWalk = locomotion.AddTransition(injuredWalk);
        toWalk.hasExitTime = false;
        toWalk.duration = 0.3f;
        toWalk.AddCondition(AnimatorConditionMode.If, 0f, "Injured");

        AnimatorStateTransition back = injuredWalk.AddTransition(locomotion);
        back.hasExitTime = false;
        back.duration = 0.3f;
        back.AddCondition(AnimatorConditionMode.IfNot, 0f, "Injured");

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("NPCController reconstruit : " + sm.states.Length + " états");
    }

    private static AnimationClip Clip(string file)
    {
        return AssetDatabase.LoadAllAssetsAtPath(Root + file)
            .OfType<AnimationClip>()
            .First(c => !c.name.StartsWith("__preview__"));
    }

    private static AnimatorState AddState(AnimatorStateMachine sm, string name, string file, Vector3 position, float speed)
    {
        AnimatorState state = sm.AddState(name, position);
        state.motion = Clip(file);
        state.speed = speed;
        return state;
    }

    private static void OnCondition(AnimatorState from, AnimatorState to, string trigger)
    {
        AnimatorStateTransition t = from.AddTransition(to);
        t.hasExitTime = false;
        t.duration = 0.2f;
        t.AddCondition(AnimatorConditionMode.If, 0f, trigger);
    }

    private static void AfterClip(AnimatorState from, AnimatorState to, float exitTime)
    {
        AnimatorStateTransition t = from.AddTransition(to);
        t.hasExitTime = true;
        t.exitTime = exitTime;
        t.duration = 0.25f;
    }
}
