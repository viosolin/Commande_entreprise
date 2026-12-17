using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// Importe les FBX de Assets/Animation/Enregistrement_client/ en Humanoid + boucle,
// puis connecte automatiquement le clip à l'Avatar et recalibre tous les MotionSonifier de la scène.
public class ImportEnregistrements : AssetPostprocessor
{
    private const string Dossier = "Assets/Animation/Enregistrement_client/";
    private static readonly HashSet<string> NouveauxFbx = new HashSet<string>();

    private static bool EstFbxGere(string path)
    {
        return !string.IsNullOrEmpty(path) &&
               path.StartsWith(Dossier, StringComparison.OrdinalIgnoreCase) &&
               path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);
    }

    void OnPreprocessModel()
    {
        if (!EstFbxGere(assetPath))
            return;

        var mi = (ModelImporter)assetImporter;
        if (mi.importSettingsMissing)
        {
            NouveauxFbx.Add(assetPath);
        }

        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = true;
    }

    void OnPreprocessAnimation()
    {
        if (!EstFbxGere(assetPath))
            return;

        var mi = (ModelImporter)assetImporter;
        var clips = mi.defaultClipAnimations;
        if (clips != null && clips.Length > 0)
        {
            foreach (var c in clips)
                c.loopTime = true;

            mi.clipAnimations = clips;
        }
    }

    static void OnPostprocessAllAssets(
        string[] importedAssets,
        string[] deletedAssets,
        string[] movedAssets,
        string[] movedFromAssetPaths)
    {
        if (importedAssets == null || importedAssets.Length == 0)
            return;

        var aConnecter = new List<string>();
        foreach (string path in importedAssets)
        {
            if (NouveauxFbx.Remove(path))
                aConnecter.Add(path);
        }

        if (aConnecter.Count == 0)
            return;

        EditorApplication.delayCall += () =>
        {
            foreach (string path in aConnecter)
                ConnecterFbxAMotionSonifier(path);
        };
    }

    [MenuItem("Tools/Enregistrements/Connecter le FBX sélectionné à MotionSonifier")]
    private static void ConnecterSelection()
    {
        if (Selection.activeObject == null)
            return;

        string path = AssetDatabase.GetAssetPath(Selection.activeObject);
        if (!string.IsNullOrEmpty(path) && path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
        {
            ConnecterFbxAMotionSonifier(path);
        }
    }

    private static void ConnecterFbxAMotionSonifier(string fbxPath)
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Enregistrements] Arrêtez le mode Play pour connecter un FBX.");
            return;
        }

        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(fbxPath)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal));

        if (clip == null)
        {
            Debug.LogWarning($"[Enregistrements] Aucun AnimationClip trouvé dans : {fbxPath}");
            return;
        }

        // 1. Trouver l'Avatar Humanoid de la scène (ex. Kachujin)
        Animator animator = UnityEngine.Object
            .FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .FirstOrDefault(a => a.isHuman);

        if (animator == null)
        {
            Debug.LogWarning("[Enregistrements] Aucun Animator Humanoid trouvé dans la scène active.");
            return;
        }

        // 2. Connecter le clip à l'AnimatorController de l'Avatar
        if (animator.runtimeAnimatorController is AnimatorController ctrl &&
            ctrl.layers != null && ctrl.layers.Length > 0)
        {
            var sm = ctrl.layers[0].stateMachine;
            var etat = sm.defaultState ?? (sm.states.Length > 0 ? sm.states[0].state : null);
            if (etat != null)
            {
                Undo.RecordObject(etat, "Assigner AnimationClip à l'Avatar");
                etat.motion = clip;
                EditorUtility.SetDirty(etat);
                EditorUtility.SetDirty(ctrl);
            }
        }

        // 3. Connecter et recalibrer tous les MotionSonifier de la scène sur ce nouveau clip
        MotionSonifier[] sonifiers = UnityEngine.Object
            .FindObjectsByType<MotionSonifier>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        if (sonifiers.Length == 0)
        {
            Debug.LogWarning($"[Enregistrements] Clip '{clip.name}' mis sur l'Avatar, mais aucun MotionSonifier trouvé dans la scène.");
            EditorSceneManager.MarkSceneDirty(animator.gameObject.scene);
            return;
        }

        CalibrerMotionSonifiers(animator, clip, sonifiers);
        EditorSceneManager.MarkSceneDirty(animator.gameObject.scene);
        Debug.Log($"[Enregistrements] '{clip.name}' connecté à l'Avatar '{animator.name}' et calibré sur {sonifiers.Length} MotionSonifier(s).");
    }

    private static void CalibrerMotionSonifiers(Animator animator, AnimationClip clip, MotionSonifier[] sonifiers)
    {
        const float fps = 60f;
        int n = Mathf.Max(2, Mathf.CeilToInt(clip.length * fps));

        var positions = new Vector3[sonifiers.Length, n];
        var valeursAxe = new float[sonifiers.Length, n];

        AnimationMode.StartAnimationMode();
        try
        {
            for (int i = 0; i < n; i++)
            {
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(animator.gameObject, clip, i / fps);
                AnimationMode.EndSampling();

                for (int j = 0; j < sonifiers.Length; j++)
                {
                    var ms = sonifiers[j];
                    Transform cible = ms.boneToTrack != null ? ms.boneToTrack : ms.transform;
                    Transform repere = ms.referenceRoot != null ? ms.referenceRoot : animator.transform;

                    positions[j, i] = cible.position;
                    Vector3 localPos = repere.InverseTransformPoint(cible.position);
                    valeursAxe[j, i] = ms.trackedAxis == MotionSonifier.TrackAxis.X ? localPos.x
                                     : ms.trackedAxis == MotionSonifier.TrackAxis.Z ? localPos.z
                                     : localPos.y;
                }
            }
        }
        finally
        {
            AnimationMode.StopAnimationMode();
        }

        for (int j = 0; j < sonifiers.Length; j++)
        {
            var ms = sonifiers[j];
            Undo.RecordObject(ms, "Calibrer MotionSonifier depuis FBX");

            if (ms.boneToTrack == null)
                ms.boneToTrack = ms.transform;

            if (ms.referenceRoot == null)
                ms.referenceRoot = animator.transform;

            // 90e percentile des vitesses -> maxVelocityThreshold
            float[] vitesses = new float[n - 1];
            for (int i = 1; i < n; i++)
                vitesses[i - 1] = Vector3.Distance(positions[j, i], positions[j, i - 1]) * fps;

            Array.Sort(vitesses);
            int idx90 = Mathf.Clamp(Mathf.FloorToInt((n - 1) * 0.90f), 0, vitesses.Length - 1);
            ms.maxVelocityThreshold = Mathf.Max(0.1f, vitesses[idx90]);

            // 5e..95e percentiles sur l'axe suivi -> minBoneValue / maxBoneValue
            float[] hauteurs = new float[n];
            for (int i = 0; i < n; i++)
                hauteurs[i] = valeursAxe[j, i];

            Array.Sort(hauteurs);
            float hMin = hauteurs[Mathf.Clamp(Mathf.FloorToInt(n * 0.05f), 0, n - 1)];
            float hMax = hauteurs[Mathf.Clamp(Mathf.FloorToInt(n * 0.95f), 0, n - 1)];
            if (Mathf.Abs(hMax - hMin) < 0.05f)
                hMax = hMin + 0.1f;

            ms.minBoneValue = hMin;
            ms.maxBoneValue = hMax;

            EditorUtility.SetDirty(ms);
        }
    }

    // Réimporte en Humanoid les FBX ajoutés avant ce script
    [InitializeOnLoadMethod]
    static void VerifierAuChargement()
    {
        EditorApplication.delayCall += () =>
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Animation/Enregistrement_client" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is ModelImporter mi && mi.animationType != ModelImporterAnimationType.Human)
                {
                    mi.clipAnimations = new ModelImporterClipAnimation[0];
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    Debug.Log("[Enregistrements] Réimporté en Humanoid : " + path);
                }
            }
        };
    }
}
