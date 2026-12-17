using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Analyse Test_3_Baptiste pour trouver la partie du corps dont le mouvement donne
// la modulation la plus fluide (variation audible mais sans à-coups), puis y place la flûte.
public static class AnalyseFlute
{
    static readonly HumanBodyBones[] Candidats = {
        HumanBodyBones.RightHand, HumanBodyBones.LeftHand,
        HumanBodyBones.RightFoot, HumanBodyBones.LeftFoot };

    [MenuItem("Tools/Test Baptiste/Analyser et placer la flute sur la partie la plus harmonieuse")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("[AnalyseFlute] Quitte le mode Play d'abord."); return; }

        var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/Animation/Test_3_Baptiste.fbx")
            .OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        var flute = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audios/Flute.mp3");
        Animator animator = Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .FirstOrDefault(a => a.isHuman);
        if (clip == null || flute == null || animator == null) { Debug.LogError("[AnalyseFlute] clip, flûte ou avatar introuvable"); return; }

        const float fps = 60f;
        int n = Mathf.CeilToInt(clip.length * fps);
        var pos = new Dictionary<HumanBodyBones, Vector3[]>();
        var rel = new Dictionary<HumanBodyBones, float[]>();
        foreach (var b in Candidats) { pos[b] = new Vector3[n]; rel[b] = new float[n]; }

        AnimationMode.StartAnimationMode();
        try
        {
            for (int i = 0; i < n; i++)
            {
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(animator.gameObject, clip, i / fps);
                AnimationMode.EndSampling();
                Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                foreach (var b in Candidats)
                {
                    var t = animator.GetBoneTransform(b);
                    if (t == null) continue;
                    pos[b][i] = t.position;
                    rel[b][i] = (b == HumanBodyBones.Hips) ? t.position.y : hips.InverseTransformPoint(t.position).y;
                }
            }
        }
        finally { AnimationMode.StopAnimationMode(); }

        var sb = new StringBuilder();
        sb.AppendLine($"Clip {clip.name} : {clip.length:F1} s, {n} images");
        sb.AppendLine("Partie | v moy | v p90 (seuil) | amplitude | à-coups | hauteur min..max | score");
        HumanBodyBones best = HumanBodyBones.RightHand; float bestScore = -1f, bestT = 2f, bestMin = 0, bestMax = 1;
        foreach (var b in Candidats)
        {
            if (animator.GetBoneTransform(b) == null) continue;
            var v = new float[n];
            for (int i = 1; i < n; i++) v[i] = (pos[b][i] - pos[b][i - 1]).magnitude * fps;
            v[0] = v.Length > 1 ? v[1] : 0;
            var sorted = v.OrderBy(x => x).ToArray();
            float p90 = Mathf.Max(0.05f, sorted[(int)(0.9f * (n - 1))]);
            // même lissage que MotionSonifier (smoothSpeed = 4)
            float a = Mathf.Clamp01(4f / fps), s = 0; var norm = new float[n];
            for (int i = 0; i < n; i++) { s = Mathf.Lerp(s, Mathf.Clamp01(v[i] / p90), a); norm[i] = s; }
            var ns = norm.OrderBy(x => x).ToArray();
            float amplitude = ns[(int)(0.9f * (n - 1))] - ns[(int)(0.1f * (n - 1))];
            float jitter = 0; for (int i = 1; i < n; i++) jitter += Mathf.Abs(norm[i] - norm[i - 1]); jitter = jitter * fps / n;
            float score = amplitude / (1f + jitter);
            var h = rel[b].OrderBy(x => x).ToArray();
            float hmin = h[(int)(0.05f * (n - 1))], hmax = h[(int)(0.95f * (n - 1))];
            sb.AppendLine($"{b} | {v.Average():F2} | {p90:F2} | {amplitude:F2} | {jitter:F2} | {hmin:F2}..{hmax:F2} | {score:F3}");
            if (score > bestScore) { bestScore = score; best = b; bestT = p90; bestMin = hmin; bestMax = hmax; }
        }
        sb.AppendLine($"MEILLEUR : {best} (score {bestScore:F3}, seuil {bestT:F2} m/s)");
        File.WriteAllText(Path.Combine(Application.dataPath, "../Logs/analyse_flute.txt"), sb.ToString());
        Debug.Log("[AnalyseFlute]\n" + sb);

        // Retire la flûte des autres os et la place sur le meilleur
        foreach (var b in Candidats)
        {
            var t = animator.GetBoneTransform(b); if (t == null || b == best) continue;
            var ms = t.GetComponent<MotionSonifier>();
            var src = t.GetComponent<AudioSource>();
            if (ms != null && ms.audioClip == flute) { Undo.DestroyObjectImmediate(ms); if (src != null) Undo.DestroyObjectImmediate(src); var lp = t.GetComponent<AudioLowPassFilter>(); if (lp) Undo.DestroyObjectImmediate(lp); }
        }
        var bone = animator.GetBoneTransform(best);
        var source = bone.GetComponent<AudioSource>() ?? Undo.AddComponent<AudioSource>(bone.gameObject);
        source.clip = flute; source.playOnAwake = true; source.loop = true; source.spatialBlend = 0f;
        var son = bone.GetComponent<MotionSonifier>() ?? Undo.AddComponent<MotionSonifier>(bone.gameObject);
        son.mode = MotionSonifier.SonificationMode.LimbContinuous;
        son.audioClip = flute; son.boneToTrack = bone;
        son.referenceRoot = best == HumanBodyBones.Hips ? null : animator.GetBoneTransform(HumanBodyBones.Hips);
        son.maxVelocityThreshold = Mathf.Round(bestT * 10f) / 10f;
        son.minBoneValue = bestMin; son.maxBoneValue = bestMax;
        son.logValues = false;
        EditorUtility.SetDirty(son); EditorUtility.SetDirty(source);
        EditorSceneManager.MarkSceneDirty(animator.gameObject.scene);
        EditorSceneManager.SaveScene(animator.gameObject.scene);
        Selection.activeGameObject = bone.gameObject;
        Debug.Log($"[AnalyseFlute] Flûte placée sur {bone.name}, seuil {son.maxVelocityThreshold} m/s. Scène sauvegardée.");
    }
}
