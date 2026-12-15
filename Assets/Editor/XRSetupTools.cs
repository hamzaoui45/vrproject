using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

// Configuration XR du projet (chapitre 5 du cours) : installe OpenXR (+ XR Plug-in Management)
public static class XRSetupTools
{
    private static AddAndRemoveRequest request;

    [MenuItem("Tools/VR/Installer OpenXR")]
    public static void InstallOpenXR()
    {
        request = Client.AddAndRemove(new[] { "com.unity.xr.openxr", "com.unity.xr.hands" }, null);   // OpenXR + modèles de mains (sample Hand Visualizer)
        EditorApplication.update += Progress;
    }

    private static void Progress()
    {
        if (request == null || !request.IsCompleted) return;
        EditorApplication.update -= Progress;
        string msg = request.Status == StatusCode.Success ? "OK " + string.Join(", ", System.Linq.Enumerable.Select(request.Result, p => p.packageId)) : "ECHEC " + request.Error?.message;
        System.IO.File.WriteAllText("xr_setup.txt", msg);
        Debug.Log("Installation OpenXR : " + msg);
    }
}
