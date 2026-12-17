using System;
using System.Collections.Generic;
using UnityEngine;

// Bande son kung-fu : 4 boucles synchronisées (même départ, même tempo, 100 BPM)
// + une note (A4) jouée par la main gauche, transposée sur la gamme pentatonique de la mineur.
// Le mouvement ne change PAS la vitesse des boucles (sinon elles se décalent) :
//   vitesse du membre  -> volume
//   hauteur du membre  -> filtre (son plus brillant quand le membre monte)
public class BandeSonKungfu : MonoBehaviour
{
    public enum Mode { Vitesse, Hauteur, Mixte }
    [Tooltip("Vitesse : le mouvement règle le volume. Hauteur : la hauteur règle volume et brillance. Mixte : vitesse -> volume, hauteur -> brillance.")]
    public Mode mode = Mode.Mixte;

    [Serializable]
    public class Piste
    {
        public string label = "Membre";
        public HumanBodyBones membre = HumanBodyBones.Hips;
        public AudioClip son;
        [Tooltip("Coché : la note est rejouée à chaque geste, transposée selon la hauteur (pas de boucle)")]
        public bool noteMelodique = false;
        [Header("Vitesse -> volume")]
        public float seuilVitesse = 1f;      // m/s pour atteindre le volume max
        public float volumeMin = 0.1f;
        public float volumeMax = 0.9f;
        [Header("Hauteur -> filtre / note")]
        public float hauteurMin = 0f;        // hauteur locale au personnage (m)
        public float hauteurMax = 1f;
        public float coupureMinHz = 700f;
        public float coupureMaxHz = 16000f;

        [NonSerialized] public Transform os;
        [NonSerialized] public AudioSource src;
        [NonSerialized] public AudioLowPassFilter filtre;
        [NonSerialized] public AudioSource[] voix;
        [NonSerialized] public int prochaineVoix;
        [NonSerialized] public Vector3 posPrec;
        [NonSerialized] public float vitesseLisse;
        [NonSerialized] public double dernierDsp;
        [NonSerialized] public int dernierDegre = -1;
    }

    public Animator personnage;
    public float bpm = 100f;
    public float lissage = 5f;
    public List<Piste> pistes = new List<Piste>();

    static readonly int[] Pentatonique = { 0, 3, 5, 7, 10, 12, 15 }; // A C D E G A C (demi-tons depuis A4)
    double departDsp;

    void Start()
    {
        if (personnage == null)
            foreach (var a in FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (a.isHuman) { personnage = a; break; }
        if (personnage == null) { enabled = false; return; }

        departDsp = AudioSettings.dspTime + 0.25; // départ commun -> boucles calées entre elles
        foreach (var p in pistes)
        {
            p.os = personnage.GetBoneTransform(p.membre);
            if (p.os == null || p.son == null) continue;
            p.posPrec = p.os.position;
            var go = new GameObject("Son " + p.label);
            go.transform.SetParent(transform, false);
            if (p.noteMelodique)
            {
                p.voix = new AudioSource[6];
                for (int i = 0; i < p.voix.Length; i++)
                {
                    var s = go.AddComponent<AudioSource>();
                    s.clip = p.son; s.playOnAwake = false; s.loop = false; s.spatialBlend = 0f;
                    p.voix[i] = s;
                }
            }
            else
            {
                p.src = go.AddComponent<AudioSource>();
                p.src.clip = p.son; p.src.loop = true; p.src.playOnAwake = false; p.src.spatialBlend = 0f;
                p.src.volume = p.volumeMin;
                p.src.PlayScheduled(departDsp);
            }
            p.filtre = go.AddComponent<AudioLowPassFilter>();
            p.filtre.cutoffFrequency = p.coupureMaxHz;
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (personnage == null || dt <= 1e-5f) return;
        double croche = 60.0 / bpm / 2.0;

        foreach (var p in pistes)
        {
            if (p.os == null || p.son == null) continue;
            Vector3 pos = p.os.position;
            float v = (pos - p.posPrec).magnitude / dt;
            p.posPrec = pos;
            if (float.IsNaN(v) || float.IsInfinity(v)) v = 0f;
            p.vitesseLisse = Mathf.Lerp(p.vitesseLisse, v, 1f - Mathf.Exp(-lissage * dt));

            float nV = Mathf.Clamp01(p.vitesseLisse / Mathf.Max(0.01f, p.seuilVitesse));
            float h = personnage.transform.InverseTransformPoint(pos).y;
            float nH = Mathf.Clamp01(Mathf.InverseLerp(p.hauteurMin, p.hauteurMax, h));

            // Ce qui pilote le volume et la brillance selon le mode
            float pilVolume = mode == Mode.Hauteur ? nH : nV;
            float pilFiltre = mode == Mode.Vitesse ? 1f : nH;
            if (p.filtre != null)
                p.filtre.cutoffFrequency = p.coupureMinHz * Mathf.Pow(p.coupureMaxHz / p.coupureMinHz, pilFiltre);

            if (!p.noteMelodique)
            {
                float cible = Mathf.Lerp(p.volumeMin, p.volumeMax, pilVolume);
                p.src.volume = Mathf.Lerp(p.src.volume, cible, 1f - Mathf.Exp(-lissage * dt));
                continue;
            }

            // Note de la main gauche, toujours posée sur la grille de croches
            int degre; bool jouer;
            if (mode == Mode.Hauteur)
            {
                degre = Mathf.Clamp(Mathf.RoundToInt(nH * (Pentatonique.Length - 1)), 0, Pentatonique.Length - 1);
                jouer = degre != p.dernierDegre;              // une note à chaque changement de palier
            }
            else
            {
                float n = mode == Mode.Vitesse ? nV : nH;     // vitesse : plus vite = plus aigu
                degre = Mathf.Clamp(Mathf.RoundToInt(n * (Pentatonique.Length - 1)), 0, Pentatonique.Length - 1);
                jouer = nV > 0.35f;                           // une note par croche tant que la main bouge
            }
            if (!jouer) continue;
            double now = AudioSettings.dspTime;
            double k = Math.Ceiling((now + 0.02 - departDsp) / croche);
            double t = departDsp + k * croche;
            if (t - p.dernierDsp < croche - 1e-4) continue;
            var s = p.voix[p.prochaineVoix]; p.prochaineVoix = (p.prochaineVoix + 1) % p.voix.Length;
            s.pitch = Mathf.Pow(2f, Pentatonique[degre] / 12f);
            s.volume = Mathf.Lerp(p.volumeMin, p.volumeMax, mode == Mode.Hauteur ? Mathf.Max(nH, 0.5f) : nV);
            s.PlayScheduled(t);
            p.dernierDsp = t; p.dernierDegre = degre;
        }
    }
}
