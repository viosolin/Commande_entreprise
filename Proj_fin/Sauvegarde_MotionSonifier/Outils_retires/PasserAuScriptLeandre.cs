using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Remplace les 5 MotionSonifier de la scène par un seul HandPositionPitchController (script de Léandre)
// qui pilote les 5 AudioSource existantes. Plages de hauteur calculées sur Test_3_Baptiste.
public static class PasserAuScriptLeandre
{
    static readonly (HumanBodyBones os, string label, float vMin, float vMax)[] Membres =
    {
        (HumanBodyBones.LeftHand,  "Main gauche - Flute",      0.10f, 0.70f),
        (HumanBodyBones.RightHand, "Main droite - Harpe",      0.10f, 0.80f),
        (HumanBodyBones.LeftFoot,  "Pied gauche - Tambour",    0.15f, 0.90f),
        (HumanBodyBones.RightFoot, "Pied droit - Pizzicato",   0.05f, 0.60f),
        (HumanBodyBones.Hips,      "Bassin - Piano",           0.10f, 0.70f),
    };

    [MenuItem("Tools/Sonification/Passer au script de Leandre (HandPositionPitchController)")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("[Leandre] Quitte le mode Play d'abord."); return; }
        var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/Animation/Test_3_Baptiste.fbx")
            .OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        var animator = Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(a => a.isHuman);
        if (clip == null || animator == null) { Debug.LogError("[Leandre] clip ou avatar introuvable"); return; }

        // Plages de hauteur (Y local au personnage) : 5e et 95e percentiles
        const int n = 300;
        var h = Membres.Select(_ => new List<float>()).ToArray();
        AnimationMode.StartAnimationMode();
        try
        {
            for (int i = 0; i < n; i++)
            {
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(animator.gameObject, clip, clip.length * i / (n - 1));
                AnimationMode.EndSampling();
                for (int j = 0; j < Membres.Length; j++)
                {
                    var t = animator.GetBoneTransform(Membres[j].os);
                    h[j].Add(animator.transform.InverseTransformPoint(t.position).y);
                }
            }
        }
        finally { AnimationMode.StopAnimationMode(); }

        var hp = animator.GetComponent<HandPositionPitchController>();
        if (hp == null) hp = Undo.AddComponent<HandPositionPitchController>(animator.gameObject);
        Undo.RecordObject(hp, "Script Leandre");
        hp.characterAnimator = animator;
        hp.clipToPlay = null;              // l'Animator joue déjà Test_3_Baptiste
        hp.useLocalSpace = true;           // hauteurs relatives au personnage
        hp.smoothSpeed = 6f;
        hp.defaultPitch = 1f; hp.defaultVolume = 0.5f;
        // piste principale neutralisée : les 5 membres passent par additionalTracks
        hp.musicMixer = null; hp.pitchParameterName = ""; hp.targetAudioSource = null; hp.volumeParameterName = "";
        hp.additionalTracks = new List<HandPositionPitchController.BoneAudioTrack>();

        var log = new System.Text.StringBuilder("Membre | instrument | hauteur min..max\n");
        for (int j = 0; j < Membres.Length; j++)
        {
            var m = Membres[j];
            var bone = animator.GetBoneTransform(m.os);
            var src = bone.GetComponent<AudioSource>();
            if (src == null) { Debug.LogWarning($"[Leandre] Pas d'AudioSource sur {m.os}"); continue; }
            src.loop = true; src.playOnAwake = true; src.pitch = 1f;
            EditorUtility.SetDirty(src);

            var ms = bone.GetComponent<MotionSonifier>();
            if (ms != null) Undo.DestroyObjectImmediate(ms);

            var s = h[j].OrderBy(x => x).ToArray();
            float lo = s[(int)(0.05f * (s.Length - 1))], hi = Mathf.Max(s[(int)(0.95f * (s.Length - 1))], lo + 0.05f);
            hp.additionalTracks.Add(new HandPositionPitchController.BoneAudioTrack
            {
                label = m.label, enabled = true, bone = m.os,
                targetAudioSource = src, controlAudioSourcePitch = true,
                trackedAxis = HandPositionPitchController.TrackAxis.Y,
                minBoneValue = lo, maxBoneValue = hi,
                minPitch = 0.85f, maxPitch = 1.25f,
                minVolume = m.vMin, maxVolume = m.vMax,
            });
            log.AppendLine($"{m.label} | {lo:F2}..{hi:F2}");
        }
        // MotionSonifier restant sur la racine du personnage (musique de fond d'origine) : retiré aussi, l'AudioSource reste
        foreach (var reste in animator.GetComponentsInChildren<MotionSonifier>(true)) Undo.DestroyObjectImmediate(reste);
        foreach (var bk in animator.GetComponentsInChildren<BandeSonKungfu>(true)) Undo.DestroyObjectImmediate(bk);
        EditorUtility.SetDirty(hp);
        EditorSceneManager.MarkSceneDirty(animator.gameObject.scene);
        EditorSceneManager.SaveScene(animator.gameObject.scene);
        System.IO.File.WriteAllText(System.IO.Path.Combine(Application.dataPath, "../Logs/leandre.txt"), log.ToString());
        Debug.Log("[Leandre] HandPositionPitchController en place, scène sauvegardée\n" + log);
    }
}
