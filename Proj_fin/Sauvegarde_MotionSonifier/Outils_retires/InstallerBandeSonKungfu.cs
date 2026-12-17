using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Branche la bande son kung-fu (Assets/Audios/Kungfu) sur les 5 membres, calibrée sur Test_3_Baptiste.
// Retire les anciens MotionSonifier / HandPositionPitchController et leurs AudioSource sur les membres.
public static class InstallerBandeSonKungfu
{
    static readonly (HumanBodyBones os, string label, string fichier, bool note, float vMin, float vMax)[] Membres =
    {
        (HumanBodyBones.LeftFoot,  "Pied gauche - Percussion", "1_percussion", false, 0.20f, 0.95f),
        (HumanBodyBones.RightFoot, "Pied droit - Basse",       "2_bass",       false, 0.20f, 0.85f),
        (HumanBodyBones.Hips,      "Bassin - Nappe",           "3_pad",        false, 0.30f, 0.70f),
        (HumanBodyBones.RightHand, "Main droite - Melodie",    "4_melody",     false, 0.05f, 0.85f),
        (HumanBodyBones.LeftHand,  "Main gauche - Note A4",    "note_A4",      true,  0.25f, 0.80f),
    };

    [MenuItem("Tools/Sonification/bande son kung-fu (5 membres)")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("[Kungfu] Quitte le mode Play d'abord."); return; }
        var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/Animation/Test_3_Baptiste.fbx")
            .OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        var animator = Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(a => a.isHuman);
        if (clip == null || animator == null) { Debug.LogError("[Kungfu] clip ou avatar introuvable"); return; }

        const float fps = 60f;
        int n = Mathf.CeilToInt(clip.length * fps);
        var pos = new Vector3[Membres.Length, n]; var h = new float[Membres.Length, n];
        AnimationMode.StartAnimationMode();
        try
        {
            for (int i = 0; i < n; i++)
            {
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(animator.gameObject, clip, i / fps);
                AnimationMode.EndSampling();
                for (int j = 0; j < Membres.Length; j++)
                {
                    var t = animator.GetBoneTransform(Membres[j].os);
                    pos[j, i] = t.position;
                    h[j, i] = animator.transform.InverseTransformPoint(t.position).y;
                }
            }
        }
        finally { AnimationMode.StopAnimationMode(); }

        // Nettoyage des anciens systèmes de son sur le personnage
        foreach (var hp in animator.GetComponentsInChildren<HandPositionPitchController>(true)) Undo.DestroyObjectImmediate(hp);
        foreach (var ms in animator.GetComponentsInChildren<MotionSonifier>(true)) Undo.DestroyObjectImmediate(ms);
        foreach (var lp in animator.GetComponentsInChildren<AudioLowPassFilter>(true)) Undo.DestroyObjectImmediate(lp);
        foreach (var src in animator.GetComponentsInChildren<AudioSource>(true)) Undo.DestroyObjectImmediate(src);
        foreach (var old in animator.GetComponentsInChildren<BandeSonKungfu>(true)) Undo.DestroyObjectImmediate(old);

        var bs = Undo.AddComponent<BandeSonKungfu>(animator.gameObject);
        bs.personnage = animator; bs.bpm = 100f; bs.pistes = new List<BandeSonKungfu.Piste>();
        var log = new StringBuilder("Membre | son | seuil vitesse | hauteur min..max\n");
        for (int j = 0; j < Membres.Length; j++)
        {
            var m = Membres[j];
            var son = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audios/Kungfu/{m.fichier}.wav");
            if (son == null) { Debug.LogError($"[Kungfu] Fichier manquant : {m.fichier}.wav"); continue; }
            var v = Enumerable.Range(1, n - 1).Select(i => (pos[j, i] - pos[j, i - 1]).magnitude * fps).OrderBy(x => x).ToArray();
            float seuil = Mathf.Max(0.1f, Mathf.Round(v[(int)(0.9f * (v.Length - 1))] * 10f) / 10f);
            var hs = Enumerable.Range(0, n).Select(i => h[j, i]).OrderBy(x => x).ToArray();
            float lo = hs[(int)(0.05f * (n - 1))], hi = Mathf.Max(hs[(int)(0.95f * (n - 1))], lo + 0.05f);
            bs.pistes.Add(new BandeSonKungfu.Piste
            {
                label = m.label, membre = m.os, son = son, noteMelodique = m.note,
                seuilVitesse = seuil, volumeMin = m.vMin, volumeMax = m.vMax,
                hauteurMin = lo, hauteurMax = hi,
                coupureMinHz = m.os == HumanBodyBones.LeftFoot || m.os == HumanBodyBones.RightFoot ? 1500f : 700f,
                coupureMaxHz = 16000f,
            });
            log.AppendLine($"{m.label} | {m.fichier} | {seuil:F1} m/s | {lo:F2}..{hi:F2}");
        }
        EditorUtility.SetDirty(bs);
        EditorSceneManager.MarkSceneDirty(animator.gameObject.scene);
        EditorSceneManager.SaveScene(animator.gameObject.scene);
        System.IO.File.WriteAllText(System.IO.Path.Combine(Application.dataPath, "../Logs/kungfu.txt"), log.ToString());
        Debug.Log("[Kungfu] Bande son installée, scène sauvegardée\n" + log);
    }
}
