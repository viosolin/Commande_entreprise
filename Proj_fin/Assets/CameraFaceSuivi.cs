using UnityEngine;

// Garde la caméra face au personnage pendant le Play :
// elle suit l'orientation du bassin (lissée) et reste à distance fixe.
public class CameraFaceSuivi : MonoBehaviour
{
    public Animator cible;
    public float distance = 4.5f;
    public float hauteurRegard = 1.1f;   // au-dessus du sol
    public float hauteurCamera = 1.3f;
    public float lissage = 2.5f;          // plus grand = suit plus vite

    Vector3 avantLisse;

    void Start()
    {
        if (cible == null)
            foreach (var a in FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (a.isHuman) { cible = a; break; }
        avantLisse = AvantBassin();
    }

    Vector3 AvantBassin()
    {
        if (cible == null) return Vector3.forward;
        var lu = cible.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        var ru = cible.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        Vector3 f = (lu && ru) ? Vector3.Cross(ru.position - lu.position, Vector3.up) : cible.transform.forward;
        f.y = 0f;
        return f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;
    }

    void LateUpdate()
    {
        if (cible == null) return;
        avantLisse = Vector3.Slerp(avantLisse, AvantBassin(), 1f - Mathf.Exp(-lissage * Time.deltaTime));
        var hips = cible.GetBoneTransform(HumanBodyBones.Hips);
        Vector3 c = hips ? hips.position : cible.transform.position;
        float sol = cible.transform.position.y;
        Vector3 regard = new Vector3(c.x, sol + hauteurRegard, c.z);
        transform.position = new Vector3(c.x, sol + hauteurCamera, c.z) + avantLisse * distance;
        transform.LookAt(regard);
    }
}
