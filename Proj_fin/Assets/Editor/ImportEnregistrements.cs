using UnityEditor;
using UnityEngine;

// Les FBX du dossier Assets/Animation/Enregistrement_client sont importés comme Test_3_Baptiste :
// rig Humanoid (avatar créé depuis le fichier) et animation en boucle, donc utilisables sur Kachujin.
public class ImportEnregistrements : AssetPostprocessor
{
    const string Dossier = "Assets/Animation/Enregistrement_client/";

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Dossier)) return;
        var mi = (ModelImporter)assetImporter;
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = true;
    }

    void OnPreprocessAnimation()
    {
        if (!assetPath.StartsWith(Dossier)) return;
        var mi = (ModelImporter)assetImporter;
        var clips = mi.defaultClipAnimations;
        foreach (var c in clips) c.loopTime = true;
        mi.clipAnimations = clips;
    }

    // Si des fichiers ont été importés avant ce script, on les réimporte une fois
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
                    mi.clipAnimations = new ModelImporterClipAnimation[0]; // repartir des clips par défaut
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    Debug.Log("[Enregistrements] Réimporté en Humanoid : " + path);
                }
            }
        };
    }
}
