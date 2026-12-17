using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Ajoute le décor Geunjeongjeon (version allégée de Léandre) dans la scène ouverte,
// sous un objet parent "Decor_Geunjeongjeon".
public static class AjouterDecor
{
    const string ScenePath = "Assets/GeunjeongjeonComplex/Scenes/Demo_Geunjeongjeon - Copie.unity";
    const string NomRacine = "Decor_Geunjeongjeon";

    [MenuItem("Tools/Décor/ajouter le décor")]
    public static void Ajouter()
    {
        var log = new StringBuilder();
        Scene cible = SceneManager.GetActiveScene();

        // Évite les doublons si on relance le menu
        foreach (var go in cible.GetRootGameObjects())
            if (go.name == NomRacine) { Object.DestroyImmediate(go); log.AppendLine("ancien décor retiré"); }

        Scene decor = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        var racine = new GameObject(NomRacine);
        SceneManager.MoveGameObjectToScene(racine, decor);
        int n = 0, lumieres = 0, cams = 0;
        foreach (var go in decor.GetRootGameObjects())
        {
            if (go == racine) continue;
            // pas de caméra / AudioListener en double
            foreach (var c in go.GetComponentsInChildren<Camera>(true)) { c.gameObject.SetActive(false); cams++; }
            foreach (var a in go.GetComponentsInChildren<AudioListener>(true)) { a.enabled = false; }
            lumieres += go.GetComponentsInChildren<Light>(true).Length;
            go.transform.SetParent(racine.transform, true);
            n++;
        }
        EditorSceneManager.MergeScenes(decor, cible);
        SceneManager.SetActiveScene(cible);

        // Infos de placement
        Bounds b = new Bounds(); bool init = false;
        foreach (var r in racine.GetComponentsInChildren<Renderer>())
        { if (!init) { b = r.bounds; init = true; } else b.Encapsulate(r.bounds); }
        var anim = Object.FindFirstObjectByType<Animator>();
        log.AppendLine($"objets racine déplacés: {n}, lumières: {lumieres}, caméras désactivées: {cams}");
        log.AppendLine($"bounds décor: centre {b.center} taille {b.size}");
        if (anim != null)
        {
            Vector3 p = anim.transform.position;
            log.AppendLine($"personnage {anim.name} à {p}");
            // hauteur du sol sous le personnage
            float sol = float.NegativeInfinity; string nomSol = "";
            foreach (var r in racine.GetComponentsInChildren<Renderer>())
            {
                var rb = r.bounds;
                if (p.x >= rb.min.x && p.x <= rb.max.x && p.z >= rb.min.z && p.z <= rb.max.z && rb.max.y <= p.y + 1.5f && rb.max.y > sol)
                { sol = rb.max.y; nomSol = r.name; }
            }
            log.AppendLine($"sol estimé sous le personnage: y={sol} ({nomSol})");
        }
        EditorSceneManager.MarkSceneDirty(cible);
        EditorSceneManager.SaveScene(cible);
        log.AppendLine("scène sauvegardée: " + cible.path);
        File.WriteAllText("Logs/decor.txt", log.ToString());
        Debug.Log("[Décor] " + log);
    }
    // Point visé : milieu de l'estrade (woldae) devant le palais
    static readonly Vector2 PointEstrade = new Vector2(-5f, -30.5f);

    [MenuItem("Tools/Décor/placer le personnage sur l'estrade")]
    public static void PlacerSurEstrade()
    {
        var log = new StringBuilder();
        var decor = GameObject.Find(NomRacine);
        var anim = Object.FindFirstObjectByType<Animator>();
        if (decor == null || anim == null) { Debug.LogError("[Décor] décor ou personnage introuvable"); return; }

        // Colliders temporaires sur les objets sous le point, pour trouver le sol exact
        var temp = new System.Collections.Generic.List<MeshCollider>();
        foreach (var mf in decor.GetComponentsInChildren<MeshFilter>())
        {
            var r = mf.GetComponent<Renderer>(); if (r == null || mf.sharedMesh == null) continue;
            var b = r.bounds;
            if (PointEstrade.x >= b.min.x - 0.5f && PointEstrade.x <= b.max.x + 0.5f && PointEstrade.y >= b.min.z - 0.5f && PointEstrade.y <= b.max.z + 0.5f && b.min.y < 8f)
            {
                if (mf.GetComponent<Collider>() != null) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; temp.Add(mc);
            }
        }
        Physics.SyncTransforms();
        var hits = Physics.RaycastAll(new Vector3(PointEstrade.x, 8f, PointEstrade.y), Vector3.down, 20f);
        float sol = float.NaN; string nom = "";
        foreach (var h in hits)
        {
            if (h.point.y > 6f) continue; // ignore toitures / avant-toits
            if (float.IsNaN(sol) || h.point.y > sol) { sol = h.point.y; nom = h.collider.name; }
        }
        foreach (var h in hits) log.AppendLine($"  impact {h.collider.name} y={h.point.y:F3}");
        foreach (var mc in temp) Object.DestroyImmediate(mc);

        if (float.IsNaN(sol)) { log.AppendLine("aucun sol trouvé, personnage non déplacé"); }
        else
        {
            Undo.RecordObject(anim.transform, "Placer sur l'estrade");
            anim.transform.position = new Vector3(PointEstrade.x, sol, PointEstrade.y);
            anim.transform.rotation = Quaternion.identity; // dos au palais, face à la caméra
            log.AppendLine($"personnage placé à {anim.transform.position} (sol: {nom})");
        }

        var cam = Camera.main;
        if (cam != null)
        {
            Undo.RecordObject(cam.transform, "Caméra");
            cam.transform.position = anim.transform.position + new Vector3(0f, 1.6f, 5.4f);
            cam.transform.LookAt(anim.transform.position + Vector3.up * 1f);
            log.AppendLine("caméra placée devant le personnage");
        }
        Sauver(log, "estrade");
    }

    [MenuItem("Tools/Décor/éclairer la façade")]
    public static void EclairerFacade()
    {
        var log = new StringBuilder();
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type != LightType.Directional) continue;
            Undo.RecordObject(l.transform, "Soleil");
            log.AppendLine($"{l.name}: rotation avant {l.transform.eulerAngles}");
            // soleil derrière la caméra, en hauteur : éclaire la façade tournée vers +z
            l.transform.rotation = Quaternion.Euler(45f, 155f, 0f);
            log.AppendLine($"{l.name}: rotation après {l.transform.eulerAngles}");
        }
        Sauver(log, "soleil");
    }

    static void Sauver(StringBuilder log, string quoi)
    {
        var s = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(s);
        EditorSceneManager.SaveScene(s);
        File.AppendAllText("Logs/decor.txt", $"--- {quoi}\n" + log);
        Debug.Log("[Décor] " + log);
    }
}
