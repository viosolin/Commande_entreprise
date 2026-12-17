using UnityEngine;
using UnityEngine;
using UnityEditor;
using System.IO;
using System.Text;



public class AnimationDataExporter : EditorWindow
{
    public AnimationClip clipToExport;
    public GameObject targetCharacter;

    [MenuItem("Tools/Exporter Positions Animation CSV")]
    public static void ShowWindow()
    {
        GetWindow<AnimationDataExporter>("Exportateur Animation CSV");
    }

    private void OnGUI()
    {
        GUILayout.Label("Param�tres d'exportation", EditorStyles.boldLabel);
        clipToExport = (AnimationClip)EditorGUILayout.ObjectField("Clip d'Animation", clipToExport, typeof(AnimationClip), false);
        targetCharacter = (GameObject)EditorGUILayout.ObjectField("Personnage (Prefab/Mod�le)", targetCharacter, typeof(GameObject), true);

        if (GUILayout.Button("Exporter en CSV"))
        {
            if (clipToExport == null || targetCharacter == null)
            {
                EditorUtility.DisplayDialog("Erreur", "Veuillez s�lectionner un clip d'animation et un personnage.", "OK");
                return;
            }

            ExportAnimationToCSV();
        }
    }

    private void ExportAnimationToCSV()
    {
        StringBuilder csvContent = new StringBuilder();
        csvContent.AppendLine("Frame,Time,BoneName,PosX,PosY,PosZ");

        // Instancier temporairement le personnage dans la sc�ne pour lire les os
        GameObject tempChar = Instantiate(targetCharacter);
        Animator animator = tempChar.GetComponent<Animator>();

        if (animator == null || !animator.isHuman)
        {
            EditorUtility.DisplayDialog("Erreur", "Le personnage doit avoir un composant Animator configur� en Humanoid.", "OK");
            DestroyImmediate(tempChar);
            return;
        }

        float frameRate = clipToExport.frameRate;
        float totalFrames = clipToExport.length * frameRate;

        // Liste des principaux os humano�des � suivre (vous pouvez l'adapter)
        HumanBodyBones[] bonesToTrack = {
            HumanBodyBones.Hips,
            HumanBodyBones.Spine,
            HumanBodyBones.LeftUpperArm,
            HumanBodyBones.RightUpperArm,
            HumanBodyBones.LeftLowerArm,
            HumanBodyBones.RightLowerArm,
            HumanBodyBones.Head
        };

        for (int frame = 0; frame <= totalFrames; frame++)
        {
            float currentTime = frame / frameRate;

            // Appliquer l'animation � ce moment pr�cis
            clipToExport.SampleAnimation(tempChar, currentTime);

            foreach (var boneId in bonesToTrack)
            {
                Transform boneTransform = animator.GetBoneTransform(boneId);
                if (boneTransform != null)
                {
                    Vector3 pos = boneTransform.localPosition;
                    string line = $"{frame},{currentTime:F3},{boneId},{pos.x:F4},{pos.y:F4},{pos.z:F4}";
                    csvContent.AppendLine(line);
                }
            }
        }

        // Sauvegarder le fichier CSV sur le disque
        string path = EditorUtility.SaveFilePanel("Sauvegarder le fichier CSV", "", "AnimationData.csv", "csv");
        if (!string.IsNullOrEmpty(path))
        {
            File.WriteAllText(path, csvContent.ToString(), Encoding.UTF8);
            EditorUtility.DisplayDialog("Succ�s", "Exportation termin�e avec succ�s !", "OK");
        }

        DestroyImmediate(tempChar);
    }
}

    
