using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
public static class HandDump
{
    [MenuItem("Tools/VR/Dump mains")]
    public static void Dump()
    {
        var sb = new StringBuilder();
        foreach (string p in new[] { "Assets/Models/Mains/LeftHand.fbx", "Assets/Models/Mains/RightHand.fbx" })
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            sb.AppendLine("== " + p + " " + (go != null));
            if (go == null) continue;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) sb.AppendLine("renderer " + r.name + " " + r.GetType().Name + " bounds " + r.bounds.size.ToString("F3") + " mats " + r.sharedMaterials.Length);
            Walk(go.transform, 0, sb);
        }
        File.WriteAllText("hand_dump.txt", sb.ToString());
    }
    static void Walk(Transform t, int d, StringBuilder sb)
    {
        Vector3 childDir = t.childCount > 0 ? t.InverseTransformPoint(t.GetChild(0).position).normalized : Vector3.zero;
        sb.AppendLine(new string(' ', d * 2) + t.name + " pos " + t.localPosition.ToString("F3") + " rot " + t.localEulerAngles.ToString("F0") + " childDirLocal " + childDir.ToString("F2"));
        foreach (Transform c in t) Walk(c, d + 1, sb);
    }
}
