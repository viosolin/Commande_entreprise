using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Place la Main Camera face au personnage (direction moyenne du bassin sur Test_3_Baptiste)
public static class CameraFacePersonnage
{
    [MenuItem("Tools/Sonification/Camera face au personnage")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("[Camera] Quitte le mode Play d'abord."); return; }
        var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/Animation/Test_3_Baptiste.fbx")
            .OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        var animator = Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(a => a.isHuman);
        var cam = Camera.main != null ? Camera.main : Object.FindFirstObjectByType<Camera>();
        if (clip == null || animator == null || cam == null) { Debug.LogError("[Camera] clip, avatar ou camera introuvable"); return; }

        const int n = 120;
        Vector3 centre = Vector3.zero, avant = Vector3.zero;
        float yMin = float.MaxValue, yMax = float.MinValue, rayon = 0f;
        var pts = new Vector3[n];
        AnimationMode.StartAnimationMode();
        try
        {
            for (int i = 0; i < n; i++)
            {
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(animator.gameObject, clip, clip.length * i / (n - 1));
                AnimationMode.EndSampling();
                var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                var head = animator.GetBoneTransform(HumanBodyBones.Head);
                var f = animator.transform.forward; // repli
                var lu = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                var ru = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                if (lu && ru) f = Vector3.Cross(ru.position - lu.position, Vector3.up); // avant du bassin
                f.y = 0f; avant += f.normalized;
                pts[i] = hips.position; centre += hips.position;
                foreach (var b in new[] { HumanBodyBones.Head, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
                {
                    var t = animator.GetBoneTransform(b); if (!t) continue;
                    yMin = Mathf.Min(yMin, t.position.y); yMax = Mathf.Max(yMax, t.position.y);
                }
            }
        }
        finally { AnimationMode.StopAnimationMode(); }
        centre /= n;
        foreach (var p in pts) rayon = Mathf.Max(rayon, Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(centre.x, 0, centre.z)));
        avant.y = 0f; if (avant.sqrMagnitude < 1e-4f) avant = animator.transform.forward; avant.Normalize();

        float hauteur = Mathf.Max(1.6f, yMax - yMin);
        Vector3 cible = new Vector3(centre.x, yMin + hauteur * 0.55f, centre.z);
        float dist = 1.6f * (hauteur * 0.5f + rayon + 0.6f) / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) + rayon;
        Undo.RecordObject(cam.transform, "Camera face au personnage");
        cam.transform.position = cible + avant * dist + Vector3.up * 0.2f;
        cam.transform.LookAt(cible);
        var suivi = cam.GetComponent<CameraFaceSuivi>(); if (suivi == null) suivi = Undo.AddComponent<CameraFaceSuivi>(cam.gameObject);
        suivi.cible = animator; suivi.distance = dist;
        EditorUtility.SetDirty(suivi);
        EditorSceneManager.MarkSceneDirty(cam.gameObject.scene);
        EditorSceneManager.SaveScene(cam.gameObject.scene);
        Debug.Log($"[Camera] Placee face au personnage : pos {cam.transform.position}, cible {cible}, distance {dist:F1} m");
    }
}
