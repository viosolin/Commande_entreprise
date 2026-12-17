using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Associe un instrument à chacun des 5 membres et règle chaque MotionSonifier
// à partir du mouvement Test_3_Baptiste (seuil de vitesse et plage de hauteur).
public static class Orchestre5Membres
{
    struct Piste { public HumanBodyBones os; public string son; public float volMin, volMax;
        public Piste(HumanBodyBones o, string s, float a, float b) { os = o; son = s; volMin = a; volMax = b; } }

    static readonly Piste[] Pistes = {
        new Piste(HumanBodyBones.LeftHand,  "Flute",     0.10f, 0.70f), // flûte traversière
        new Piste(HumanBodyBones.RightHand, "Harpe",     0.10f, 0.80f), // harpe
        new Piste(HumanBodyBones.LeftFoot,  "Tambour",   0.15f, 0.90f), // tambour grave
        new Piste(HumanBodyBones.RightFoot, "Pizzicato", 0.05f, 0.60f), // basse acoustique (pizzicato)
        new Piste(HumanBodyBones.Hips,      "Piano",     0.10f, 0.70f), // piano
    };

    [MenuItem("Tools/Sonification/bande son orchestrale")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("[Orchestre] Quitte le mode Play d'abord."); return; }
        var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/Animation/Test_3_Baptiste.fbx")
            .OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        Animator animator = Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .FirstOrDefault(a => a.isHuman);
        if (clip == null || animator == null) { Debug.LogError("[Orchestre] clip ou avatar introuvable"); return; }

        const float fps = 60f;
        int n = Mathf.CeilToInt(clip.length * fps);
        int k = Pistes.Length;
        var pos = new Vector3[k, n]; var h = new float[k, n];
        AnimationMode.StartAnimationMode();
        try
        {
            for (int i = 0; i < n; i++)
            {
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(animator.gameObject, clip, i / fps);
                AnimationMode.EndSampling();
                var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                for (int j = 0; j < k; j++)
                {
                    var t = animator.GetBoneTransform(Pistes[j].os);
                    pos[j, i] = t.position;
                    h[j, i] = Pistes[j].os == HumanBodyBones.Hips ? t.position.y : hips.InverseTransformPoint(t.position).y;
                }
            }
        }
        finally { AnimationMode.StopAnimationMode(); }

        var sb = new StringBuilder("Membre | instrument | seuil vitesse | hauteur min..max\n");
        for (int j = 0; j < k; j++)
        {
            var p = Pistes[j];
            var v = Enumerable.Range(1, n - 1).Select(i => (pos[j, i] - pos[j, i - 1]).magnitude * fps).OrderBy(x => x).ToArray();
            float seuil = Mathf.Max(0.1f, Mathf.Round(v[(int)(0.9f * (v.Length - 1))] * 10f) / 10f);
            var hs = Enumerable.Range(0, n).Select(i => h[j, i]).OrderBy(x => x).ToArray();
            float hmin = hs[(int)(0.05f * (n - 1))], hmax = Mathf.Max(hs[(int)(0.95f * (n - 1))], hmin + 0.05f);

            var clipSon = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audios/{p.son}.mp3");
            var bone = animator.GetBoneTransform(p.os);
            var src = bone.GetComponent<AudioSource>(); if (src == null) src = Undo.AddComponent<AudioSource>(bone.gameObject);
            src.clip = clipSon; src.playOnAwake = true; src.loop = true; src.spatialBlend = 0f; src.outputAudioMixerGroup = null;
            var ms = bone.GetComponent<MotionSonifier>(); if (ms == null) ms = Undo.AddComponent<MotionSonifier>(bone.gameObject);
            // Réglage par nom de champ : marche avec l'ancien et le nouveau MotionSonifier
            var so = new SerializedObject(ms);
            void F(string n, float v) { var sp = so.FindProperty(n); if (sp != null) sp.floatValue = v; }
            void O(string n, Object v) { var sp = so.FindProperty(n); if (sp != null) sp.objectReferenceValue = v; }
            void B(string n, bool v) { var sp = so.FindProperty(n); if (sp != null) sp.boolValue = v; }
            var modeProp = so.FindProperty("mode"); if (modeProp != null) modeProp.enumValueIndex = 0; // LimbContinuous
            O("audioClip", clipSon); O("boneToTrack", bone);
            O("referenceRoot", p.os == HumanBodyBones.Hips ? null : animator.GetBoneTransform(HumanBodyBones.Hips));
            F("maxVelocityThreshold", seuil);
            F("minBoneValue", hmin); F("maxBoneValue", hmax);
            F("minVolume", p.volMin); F("maxVolume", p.volMax);
            B("logValues", false);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(ms); EditorUtility.SetDirty(src);
            sb.AppendLine($"{p.os} | {p.son} | {seuil:F1} m/s | {hmin:F2}..{hmax:F2}");
        }
        // Retire le script de Léandre s'il est présent (sinon deux scripts piloteraient les mêmes sons)
        foreach (var hp in animator.GetComponentsInChildren<HandPositionPitchController>(true)) Undo.DestroyObjectImmediate(hp);
        foreach (var bk in animator.GetComponentsInChildren<BandeSonKungfu>(true)) Undo.DestroyObjectImmediate(bk);
        EditorSceneManager.MarkSceneDirty(animator.gameObject.scene);
        EditorSceneManager.SaveScene(animator.gameObject.scene);
        File.WriteAllText(Path.Combine(Application.dataPath, "../Logs/orchestre.txt"), sb.ToString());
        Debug.Log("[Orchestre] Configuré et scène sauvegardée\n" + sb);
    }
}
