using UnityEngine;
using UnityEditor;
using System.IO;
using System.Text;

public class AnimationSonifierAndExporter : EditorWindow
{
    public AnimationClip clipToExport;
    public GameObject targetCharacter;

    [MenuItem("Tools/Sonificador e Exportador de Animação CSV")]
    public static void ShowWindow()
    {
        GetWindow<AnimationSonifierAndExporter>("Sonificação e Exportação CSV");
    }

    private void OnGUI()
    {
        GUILayout.Label("Parâmetros de Exportação e Sonificação", EditorStyles.boldLabel);
        clipToExport = (AnimationClip)EditorGUILayout.ObjectField("Clip de Animação", clipToExport, typeof(AnimationClip), false);
        targetCharacter = (GameObject)EditorGUILayout.ObjectField("Personagem (Humanoid)", targetCharacter, typeof(GameObject), true);

        if (GUILayout.Button("Exportar Posição e Velocidade para CSV"))
        {
            if (clipToExport == null || targetCharacter == null)
            {
                EditorUtility.DisplayDialog("Erro", "Selecione um clip de animação e um personagem.", "OK");
                return;
            }

            ExportDataToCSV();
        }
    }

    private void ExportDataToCSV()
    {
        StringBuilder csvContent = new StringBuilder();
        // Cabeçalho incluindo a velocidade (Velocity)
        csvContent.AppendLine("Frame,Time,BoneName,PosX,PosY,PosZ,Velocity");

        GameObject tempChar = Instantiate(targetCharacter);
        Animator animator = tempChar.GetComponent<Animator>();

        if (animator == null || !animator.isHuman)
        {
            EditorUtility.DisplayDialog("Erro", "O personagem precisa ter um componente Animator configurado como Humanoid.", "OK");
            DestroyImmediate(tempChar);
            return;
        }

        float frameRate = clipToExport.frameRate;
        float totalFrames = clipToExport.length * frameRate;
        float deltaTime = 1f / frameRate;

        HumanBodyBones[] bonesToTrack = {
            HumanBodyBones.Hips,
            HumanBodyBones.Spine,
            HumanBodyBones.LeftUpperArm,
            HumanBodyBones.RightUpperArm,
            HumanBodyBones.LeftLowerArm,
            HumanBodyBones.RightLowerArm,
            HumanBodyBones.LeftHand,
            HumanBodyBones.RightHand,
            HumanBodyBones.Head
        };

        // Dicionário para armazenar as posições do quadro anterior para cálculo da velocidade
        System.Collections.Generic.Dictionary<HumanBodyBones, Vector3> prevPositions = 
            new System.Collections.Generic.Dictionary<HumanBodyBones, Vector3>();

        for (int frame = 0; frame <= totalFrames; frame++)
        {
            float currentTime = frame / frameRate;
            clipToExport.SampleAnimation(tempChar, currentTime);

            foreach (var boneId in bonesToTrack)
            {
                Transform boneTransform = animator.GetBoneTransform(boneId);
                if (boneTransform != null)
                {
                    Vector3 currentPos = boneTransform.position; // Posição global na cena
                    float velocity = 0f;

                    if (frame > 0 && prevPositions.ContainsKey(boneId))
                    {
                        // Cálculo da velocidade: v = d / dt = ||pos_atual - pos_anterior|| / deltaTime
                        Vector3 displacement = currentPos - prevPositions[boneId];
                        velocity = displacement.magnitude / deltaTime;
                    }

                    prevPositions[boneId] = currentPos;

                    string line = $"{frame},{currentTime:F3},{boneId},{currentPos.x:F4},{currentPos.y:F4},{currentPos.z:F4},{velocity:F4}";
                    csvContent.AppendLine(line);
                }
            }
        }

        string path = EditorUtility.SaveFilePanel("Salvar arquivo CSV", "", "AnimationData_With_Velocity.csv", "csv");
        if (!string.IsNullOrEmpty(path))
        {
            File.WriteAllText(path, csvContent.ToString(), Encoding.UTF8);
            EditorUtility.DisplayDialog("Sucesso", "Exportação concluída com sucesso!", "OK");
        }

        DestroyImmediate(tempChar);
    }
}