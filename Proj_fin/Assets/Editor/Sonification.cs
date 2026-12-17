using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu Tools > Sonification : 2 bandes son x 3 modes (vitesse, hauteur, mixte).
// Tout est calibré sur le mouvement Test_3_Baptiste et la scène est sauvegardée.
public static class Sonification
{
    enum Mode { Vitesse, Hauteur, Mixte }

    // ---------------------------------------------------------------- menus
    [MenuItem("Tools/Sonification/bande son orchestrale/vitesse")] static void OrchV() => Orchestrale(Mode.Vitesse);
    [MenuItem("Tools/Sonification/bande son orchestrale/hauteur")] static void OrchH() => Orchestrale(Mode.Hauteur);
    [MenuItem("Tools/Sonification/bande son orchestrale/mixte")]   static void OrchM() => Orchestrale(Mode.Mixte);
    [MenuItem("Tools/Sonification/bande son kung-fu/vitesse")]     static void KfV() => KungFu(BandeSonKungfu.Mode.Vitesse);
    [MenuItem("Tools/Sonification/bande son kung-fu/hauteur")]     static void KfH() => KungFu(BandeSonKungfu.Mode.Hauteur);
    [MenuItem("Tools/Sonification/bande son kung-fu/mixte")]       static void KfM() => KungFu(BandeSonKungfu.Mode.Mixte);

    // ------------------------------------------------------------- données
    struct Membre { public HumanBodyBones os; public string label, son; public bool note; public float vMin, vMax; }

    static readonly Membre[] Orch =
    {
        new Membre { os = HumanBodyBones.LeftHand,  label = "Main gauche - Flute",     son = "Audios/Flute.mp3",     vMin = 0.10f, vMax = 0.70f },
        new Membre { os = HumanBodyBones.RightHand, label = "Main droite - Harpe",     son = "Audios/Harpe.mp3",     vMin = 0.10f, vMax = 0.80f },
        new Membre { os = HumanBodyBones.LeftFoot,  label = "Pied gauche - Tambour",   son = "Audios/Tambour.mp3",   vMin = 0.15f, vMax = 0.90f },
        new Membre { os = HumanBodyBones.RightFoot, label = "Pied droit - Pizzicato",  son = "Audios/Pizzicato.mp3", vMin = 0.05f, vMax = 0.60f },
        new Membre { os = HumanBodyBones.Hips,      label = "Bassin - Piano",          son = "Audios/Piano.mp3",     vMin = 0.10f, vMax = 0.70f },
    };
    static readonly Membre[] Kf =
    {
        new Membre { os = HumanBodyBones.LeftFoot,  label = "Pied gauche - Percussion", son = "Audios/Kungfu/1_percussion.wav", vMin = 0.20f, vMax = 0.95f },
        new Membre { os = HumanBodyBones.RightFoot, label = "Pied droit - Basse",       son = "Audios/Kungfu/2_bass.wav",       vMin = 0.20f, vMax = 0.85f },
        new Membre { os = HumanBodyBones.Hips,      label = "Bassin - Nappe",           son = "Audios/Kungfu/3_pad.wav",        vMin = 0.30f, vMax = 0.70f },
        new Membre { os = HumanBodyBones.RightHand, label = "Main droite - Melodie",    son = "Audios/Kungfu/4_melody.wav",     vMin = 0.05f, vMax = 0.85f },
        new Membre { os = HumanBodyBones.LeftHand,  label = "Main gauche - Note A4",    son = "Audios/Kungfu/note_A4.wav",      vMin = 0.25f, vMax = 0.80f, note = true },
    };

    struct Calib { public float seuil, hMin, hMax; }

    // ------------------------------------------------------------- communs
    static bool Prepare(out Animator animator, out AnimationClip clip)
    {
        animator = null; clip = null;
        if (EditorApplication.isPlaying) { Debug.LogError("[Sonification] Arrête le mode Play d'abord."); return false; }
        clip = AssetDatabase.LoadAllAssetsAtPath("Assets/Animation/Test_3_Baptiste.fbx")
            .OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        animator = Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(a => a.isHuman);
        if (clip == null || animator == null) { Debug.LogError("[Sonification] clip Test_3_Baptiste ou avatar introuvable"); return false; }
        return true;
    }

    // Vitesse : 90e percentile. Hauteur (locale au personnage) : 5e..95e percentiles.
    static Calib[] Calibrer(Animator animator, AnimationClip clip, Membre[] membres)
    {
        const float fps = 60f;
        int n = Mathf.CeilToInt(clip.length * fps);
        var pos = new Vector3[membres.Length, n]; var h = new float[membres.Length, n];
        AnimationMode.StartAnimationMode();
        try
        {
            for (int i = 0; i < n; i++)
            {
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(animator.gameObject, clip, i / fps);
                AnimationMode.EndSampling();
                for (int j = 0; j < membres.Length; j++)
                {
                    var t = animator.GetBoneTransform(membres[j].os);
                    pos[j, i] = t.position;
                    h[j, i] = animator.transform.InverseTransformPoint(t.position).y;
                }
            }
        }
        finally { AnimationMode.StopAnimationMode(); }

        var res = new Calib[membres.Length];
        for (int j = 0; j < membres.Length; j++)
        {
            var v = Enumerable.Range(1, n - 1).Select(i => (pos[j, i] - pos[j, i - 1]).magnitude * fps).OrderBy(x => x).ToArray();
            var hs = Enumerable.Range(0, n).Select(i => h[j, i]).OrderBy(x => x).ToArray();
            float lo = hs[(int)(0.05f * (n - 1))];
            res[j] = new Calib
            {
                seuil = Mathf.Max(0.1f, Mathf.Round(v[(int)(0.9f * (v.Length - 1))] * 10f) / 10f),
                hMin = lo, hMax = Mathf.Max(hs[(int)(0.95f * (n - 1))], lo + 0.05f),
            };
        }
        return res;
    }

    // Retire tous les systèmes de son posés sur le personnage
    static void Nettoyer(Animator animator)
    {
        foreach (var c in animator.GetComponentsInChildren<HandPositionPitchController>(true)) Undo.DestroyObjectImmediate(c);
        foreach (var c in animator.GetComponentsInChildren<BandeSonKungfu>(true)) Undo.DestroyObjectImmediate(c);
        foreach (var c in animator.GetComponentsInChildren<MotionSonifier>(true)) Undo.DestroyObjectImmediate(c);
        foreach (var c in animator.GetComponentsInChildren<AudioLowPassFilter>(true)) Undo.DestroyObjectImmediate(c);
        foreach (var c in animator.GetComponentsInChildren<AudioSource>(true)) Undo.DestroyObjectImmediate(c);
    }

    static void Sauver(Animator animator, string titre, StringBuilder log)
    {
        EditorSceneManager.MarkSceneDirty(animator.gameObject.scene);
        EditorSceneManager.SaveScene(animator.gameObject.scene);
        System.IO.File.WriteAllText(System.IO.Path.Combine(Application.dataPath, "../Logs/sonification.txt"), titre + "\n" + log);
        Debug.Log($"[Sonification] {titre} installée, scène sauvegardée\n{log}");
    }

    // ---------------------------------------------------------- orchestrale
    static void Orchestrale(Mode mode)
    {
        if (!Prepare(out var animator, out var clip)) return;
        var cal = Calibrer(animator, clip, Orch);
        Nettoyer(animator);
        var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        var log = new StringBuilder("Membre | seuil vitesse | hauteur min..max\n");

        HandPositionPitchController hp = null;
        if (mode == Mode.Hauteur)
        {
            // Script de Léandre : la hauteur règle le pitch et le volume
            hp = Undo.AddComponent<HandPositionPitchController>(animator.gameObject);
            hp.characterAnimator = animator; hp.clipToPlay = null; hp.useLocalSpace = true;
            hp.smoothSpeed = 6f; hp.defaultPitch = 1f; hp.defaultVolume = 0.5f;
            hp.musicMixer = null; hp.pitchParameterName = ""; hp.targetAudioSource = null; hp.volumeParameterName = "";
            hp.additionalTracks = new List<HandPositionPitchController.BoneAudioTrack>();
        }

        for (int j = 0; j < Orch.Length; j++)
        {
            var m = Orch[j]; var c = cal[j];
            var son = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/" + m.son);
            var bone = animator.GetBoneTransform(m.os);
            var src = Undo.AddComponent<AudioSource>(bone.gameObject);
            src.clip = son; src.loop = true; src.playOnAwake = true; src.spatialBlend = 0f; src.pitch = 1f;
            src.volume = m.vMin;

            if (mode == Mode.Hauteur)
            {
                hp.additionalTracks.Add(new HandPositionPitchController.BoneAudioTrack
                {
                    label = m.label, enabled = true, bone = m.os,
                    targetAudioSource = src, controlAudioSourcePitch = true,
                    trackedAxis = HandPositionPitchController.TrackAxis.Y,
                    minBoneValue = c.hMin, maxBoneValue = c.hMax,
                    minPitch = 0.85f, maxPitch = 1.25f, minVolume = m.vMin, maxVolume = m.vMax,
                });
            }
            else
            {
                // MotionSonifier fusionné : vitesse seule, ou vitesse + hauteur (mixte)
                var ms = Undo.AddComponent<MotionSonifier>(bone.gameObject);
                ms.mode = MotionSonifier.SonificationMode.LimbContinuous;
                ms.audioClip = son; ms.boneToTrack = bone;
                ms.maxVelocityThreshold = c.seuil;
                ms.minVolume = m.vMin; ms.maxVolume = m.vMax;
                ms.usePosition = mode == Mode.Mixte;
                ms.referenceRoot = animator.transform;
                ms.minBoneValue = c.hMin; ms.maxBoneValue = c.hMax;
                ms.logValues = false;
                EditorUtility.SetDirty(ms);
            }
            EditorUtility.SetDirty(src);
            log.AppendLine($"{m.label} | {c.seuil:F1} m/s | {c.hMin:F2}..{c.hMax:F2}");
        }
        if (hp != null) EditorUtility.SetDirty(hp);
        Sauver(animator, $"bande son orchestrale / {mode.ToString().ToLower()}", log);
    }

    // ------------------------------------------------------------- kung-fu
    static void KungFu(BandeSonKungfu.Mode mode)
    {
        if (!Prepare(out var animator, out var clip)) return;
        var cal = Calibrer(animator, clip, Kf);
        Nettoyer(animator);
        var bs = Undo.AddComponent<BandeSonKungfu>(animator.gameObject);
        bs.personnage = animator; bs.bpm = 100f; bs.mode = mode;
        bs.pistes = new List<BandeSonKungfu.Piste>();
        var log = new StringBuilder("Membre | seuil vitesse | hauteur min..max\n");
        for (int j = 0; j < Kf.Length; j++)
        {
            var m = Kf[j]; var c = cal[j];
            var son = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/" + m.son);
            if (son == null) { Debug.LogError($"[Sonification] Fichier manquant : {m.son}"); continue; }
            bool pied = m.os == HumanBodyBones.LeftFoot || m.os == HumanBodyBones.RightFoot;
            bs.pistes.Add(new BandeSonKungfu.Piste
            {
                label = m.label, membre = m.os, son = son, noteMelodique = m.note,
                seuilVitesse = c.seuil, volumeMin = m.vMin, volumeMax = m.vMax,
                hauteurMin = c.hMin, hauteurMax = c.hMax,
                coupureMinHz = pied ? 1500f : 700f, coupureMaxHz = 16000f,
            });
            log.AppendLine($"{m.label} | {c.seuil:F1} m/s | {c.hMin:F2}..{c.hMax:F2}");
        }
        EditorUtility.SetDirty(bs);
        Sauver(animator, $"bande son kung-fu / {mode.ToString().ToLower()}", log);
    }
}
