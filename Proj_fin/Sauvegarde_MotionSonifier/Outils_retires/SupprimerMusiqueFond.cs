using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Supprime de la scène toute AudioSource qui joue la musique "Outlaw Love" d'origine
public static class SupprimerMusiqueFond
{
    [MenuItem("Tools/Sonification/Supprimer la musique Outlaw Love")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("[Musique] Quitte le mode Play d'abord."); return; }
        int n = 0;
        foreach (var src in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(src);
            var res = so.FindProperty("m_Resource");
            Object clip = src.clip != null ? src.clip : (res != null ? res.objectReferenceValue : null);
            string path = clip != null ? AssetDatabase.GetAssetPath(clip) : "";
            if (path.Contains("Outlaw Love"))
            {
                Debug.Log($"[Musique] Suppression de l'AudioSource sur {src.gameObject.name} ({path})");
                Undo.DestroyObjectImmediate(src);
                n++;
            }
        }
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[Musique] {n} source(s) supprimée(s), scène sauvegardée");
    }
}
