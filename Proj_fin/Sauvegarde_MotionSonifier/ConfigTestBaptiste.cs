using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Configure la scène de test : avatar animé par Test_3_Baptiste, flûte sur la main droite.
public static class ConfigTestBaptiste
{
    [MenuItem("Tools/Test Baptiste/Configurer (Test_3_Baptiste + flute main droite)")]
    public static void Configure()
    {
        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/PersonagemController.controller");
        var flute = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audios/Flute.mp3");
        if (controller == null || flute == null) { Debug.LogError("[TestBaptiste] Controller ou Flute.mp3 introuvable"); return; }

        Animator animator = null;
        foreach (var a in Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (a.isHuman) { animator = a; break; }
        if (animator == null) { Debug.LogError("[TestBaptiste] Aucun avatar Humanoid actif dans la scène"); return; }

        Undo.RecordObject(animator, "Config Test Baptiste");
        animator.runtimeAnimatorController = controller; // joue l'état Test_3_Baptiste
        animator.applyRootMotion = false;

        Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        if (hand == null) { Debug.LogError("[TestBaptiste] Os RightHand introuvable"); return; }

        var source = hand.GetComponent<AudioSource>();
        if (source == null) source = Undo.AddComponent<AudioSource>(hand.gameObject);
        source.clip = flute;
        source.playOnAwake = true;
        source.loop = true;
        source.spatialBlend = 0f;

        var sonifier = hand.GetComponent<MotionSonifier>();
        if (sonifier == null) sonifier = Undo.AddComponent<MotionSonifier>(hand.gameObject);
        sonifier.mode = MotionSonifier.SonificationMode.LimbContinuous;
        sonifier.audioClip = flute;
        sonifier.boneToTrack = hand;
        sonifier.referenceRoot = hips;
        sonifier.logValues = true;
        EditorUtility.SetDirty(sonifier);
        EditorUtility.SetDirty(source);
        EditorUtility.SetDirty(animator);

        var scene = animator.gameObject.scene;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = hand.gameObject;
        Debug.Log($"[TestBaptiste] OK : {animator.name} -> {controller.name} (Test_3_Baptiste), flûte sur {hand.name}. Scène {scene.name} sauvegardée.");
    }
}
