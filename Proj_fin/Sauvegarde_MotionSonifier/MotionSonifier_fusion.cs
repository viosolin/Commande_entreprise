using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// MotionSonifier (version fusionnée) : transforme le mouvement d'une articulation en son.
///
/// Il réunit les deux approches du projet :
///  - VITESSE (ancien MotionSonifier, Maria) : plus l'os bouge vite, plus la musique
///    est jouée vite et fort.
///  - POSITION (HandPositionPitchController, Léandre) : plus l'os est haut, plus le son
///    est aigu (Pitch Shifter du Mixer) et brillant (filtre passe-bas).
///
/// Deux modes :
///  - LimbContinuous (mains, pieds) : un son en boucle modulé en continu.
///  - HipBeat (bassin) : un son percussif court rejoué comme un métronome,
///    dont le rythme accélère avec la vitesse du bassin.
///
/// Le script se place directement sur l'os à sonoriser (ex. mixamorig:RightHand).
/// Les noms des anciens champs sont conservés : les scènes existantes gardent leurs réglages.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class MotionSonifier : MonoBehaviour
{
    public enum SonificationMode
    {
        LimbContinuous, // Boucle continue (mains, pieds)
        HipBeat         // Pulsation rythmique (bassin)
    }

    public enum TrackAxis { X, Y, Z }

    [Header("Mode")]
    [Tooltip("LimbContinuous : son en boucle. HipBeat : son court rejoué en rythme.")]
    public SonificationMode mode = SonificationMode.LimbContinuous;

    [Header("Fichier de son")]
    [Tooltip("Boucle musicale (LimbContinuous) ou son percussif court de 0,1 à 0,4 s (HipBeat).")]
    public AudioClip audioClip;

    [Header("Cible de suivi")]
    [Tooltip("Os dont on mesure la vitesse et la hauteur. Vide = l'objet qui porte ce script.")]
    public Transform boneToTrack;
    [Tooltip("Repère pour mesurer la hauteur (ex. mixamorig:Hips). Vide = position dans le monde.")]
    public Transform referenceRoot;

    // ---------------------------------------------------------------- VITESSE
    [Header("Vitesse -> tempo et volume")]
    [Tooltip("Vitesse (m/s) à partir de laquelle le son atteint son maximum.")]
    public float maxVelocityThreshold = 2.0f;
    [Tooltip("Vitesse de lecture quand l'os est immobile.")]
    public float minPlaybackSpeed = 0.85f;
    [Tooltip("Vitesse de lecture à la vitesse maximale.")]
    public float maxPlaybackSpeed = 1.25f;
    [Tooltip("Lissage des variations (plus grand = plus réactif). Valeur conseillée : 4.")]
    public float smoothSpeed = 4.0f;
    [Tooltip("Volume à l'arrêt. Mettre 0 pour que le silence soit possible.")]
    public float minVolume = 0.2f;
    public float maxVolume = 1.0f;

    // --------------------------------------------------------------- POSITION
    [Header("Hauteur -> pitch et filtre")]
    [Tooltip("Active la partie position (hauteur de l'os).")]
    public bool usePosition = true;
    public TrackAxis trackedAxis = TrackAxis.Y;
    [Tooltip("Valeur de l'axe (en m) quand l'os est en position basse.")]
    public float minBoneValue = -0.6f;
    [Tooltip("Valeur de l'axe (en m) quand l'os est en position haute.")]
    public float maxBoneValue = 0.8f;

    [Tooltip("Mixer contenant un Pitch Shifter dont le paramètre Pitch est exposé (optionnel).")]
    public AudioMixer musicMixer;
    [Tooltip("Nom exact du paramètre exposé (ex. PitchParam). Vide = pas de Pitch Shifter.")]
    public string pitchParameterName = "";
    public float minPitch = 0.75f;
    public float maxPitch = 1.5f;
    [Tooltip("Compense le changement de hauteur causé par la vitesse de lecture, pour que " +
             "le tempo suive la vitesse et la hauteur suive uniquement la position.")]
    public bool compensateSpeedPitch = true;

    [Tooltip("Filtre passe-bas piloté par la hauteur (ajouté automatiquement).")]
    public bool useLowPassFilter = true;
    public float minCutoffHz = 450f;
    public float maxCutoffHz = 9000f;

    // ---------------------------------------------------------------- HIPBEAT
    [Header("HipBeat (bassin)")]
    [Tooltip("Intervalle entre deux battements quand le bassin est immobile (s).")]
    public float slowBeatInterval = 0.9f;
    [Tooltip("Intervalle entre deux battements à vitesse maximale (s).")]
    public float fastBeatInterval = 0.3f;
    [Tooltip("En dessous de cette vitesse (m/s), aucun battement n'est joué.")]
    public float beatVelocityGate = 0.05f;

    [Header("Debug")]
    public bool logValues = false;

    // État interne
    private AudioSource audioSource;
    private AudioLowPassFilter lowPass;
    private Vector3 previousPosition;
    private float currentVelocity;
    private float smoothedVelocity01;
    private float smoothedHeight01 = 0.5f;
    private float beatTimer;

    void Start()
    {
        if (boneToTrack == null) boneToTrack = transform;

        audioSource = GetComponent<AudioSource>();
        if (audioClip != null) audioSource.clip = audioClip;

        if (mode == SonificationMode.LimbContinuous)
        {
            // Boucle continue modulée en temps réel
            audioSource.loop = true;
            if (audioSource.clip != null && !audioSource.isPlaying) audioSource.Play();
        }
        else
        {
            // HipBeat : le son est rejoué en PlayOneShot, la source ne boucle pas
            audioSource.loop = false;
            audioSource.playOnAwake = false;
            audioSource.Stop();
        }

        if (usePosition && useLowPassFilter)
        {
            lowPass = GetComponent<AudioLowPassFilter>();
            if (lowPass == null) lowPass = gameObject.AddComponent<AudioLowPassFilter>();
        }

        previousPosition = boneToTrack.position;
        audioSource.pitch = minPlaybackSpeed;
        audioSource.volume = minVolume;
    }

    void Update()
    {
        // Protection contre la division par zéro (ex. démarrage de l'Unity Recorder)
        if (boneToTrack == null || audioSource == null || Time.deltaTime <= 0.00001f) return;

        float lerp = Mathf.Clamp01(Time.deltaTime * smoothSpeed);

        // 1. VITESSE : distance parcourue depuis la dernière image / temps écoulé
        Vector3 currentPosition = boneToTrack.position;
        currentVelocity = Vector3.Distance(currentPosition, previousPosition) / Time.deltaTime;
        previousPosition = currentPosition;
        if (float.IsNaN(currentVelocity) || float.IsInfinity(currentVelocity)) currentVelocity = 0f;

        float velocity01 = Mathf.Clamp01(currentVelocity / Mathf.Max(0.01f, maxVelocityThreshold));
        smoothedVelocity01 = Mathf.Lerp(smoothedVelocity01, velocity01, lerp);

        // 2. POSITION : hauteur de l'os, mesurée par rapport au repère choisi
        if (usePosition)
        {
            Vector3 p = referenceRoot != null
                ? referenceRoot.InverseTransformPoint(currentPosition)
                : currentPosition;
            float axisValue = trackedAxis == TrackAxis.X ? p.x : trackedAxis == TrackAxis.Z ? p.z : p.y;
            float height01 = Mathf.InverseLerp(minBoneValue, maxBoneValue, axisValue);
            smoothedHeight01 = Mathf.Lerp(smoothedHeight01, height01, lerp);
        }

        // 3. Application au son
        float playbackSpeed = Mathf.Lerp(minPlaybackSpeed, maxPlaybackSpeed, smoothedVelocity01);
        float volume = Mathf.Lerp(minVolume, maxVolume, smoothedVelocity01);

        if (mode == SonificationMode.LimbContinuous)
        {
            audioSource.pitch = playbackSpeed; // tempo (et hauteur) suivent la vitesse
            audioSource.volume = volume;
        }
        else
        {
            UpdateHipBeat(volume);
        }

        if (usePosition) ApplyPositionEffects(mode == SonificationMode.LimbContinuous ? playbackSpeed : 1f);

        if (logValues)
        {
            Debug.Log($"[{name}] v={currentVelocity:F2} m/s | vitesse={smoothedVelocity01:F2} | " +
                      $"hauteur={smoothedHeight01:F2} | lecture={audioSource.pitch:F2} | vol={audioSource.volume:F2}");
        }
    }

    // HipBeat : rejoue le son à intervalle régulier, plus vite quand le bassin bouge vite
    private void UpdateHipBeat(float volume)
    {
        AudioClip clip = audioClip != null ? audioClip : audioSource.clip;
        if (clip == null) return;

        beatTimer -= Time.deltaTime;
        if (currentVelocity < beatVelocityGate) return; // bassin immobile : silence

        if (beatTimer <= 0f)
        {
            audioSource.PlayOneShot(clip, Mathf.Clamp01(volume));
            beatTimer = Mathf.Lerp(slowBeatInterval, fastBeatInterval, smoothedVelocity01);
        }
    }

    // Hauteur de l'os -> Pitch Shifter du Mixer et filtre passe-bas
    private void ApplyPositionEffects(float playbackSpeed)
    {
        if (musicMixer != null && !string.IsNullOrEmpty(pitchParameterName))
        {
            float targetPitch = Mathf.Lerp(minPitch, maxPitch, smoothedHeight01);
            // Le Pitch Shifter corrige la hauteur ajoutée par la vitesse de lecture
            if (compensateSpeedPitch && playbackSpeed > 0.01f) targetPitch /= playbackSpeed;
            musicMixer.SetFloat(pitchParameterName, Mathf.Clamp(targetPitch, 0.5f, 2f));
        }

        if (lowPass != null)
        {
            // Interpolation logarithmique : la variation paraît régulière à l'oreille
            float cutoff = Mathf.Exp(Mathf.Lerp(Mathf.Log(minCutoffHz), Mathf.Log(maxCutoffHz), smoothedHeight01));
            lowPass.cutoffFrequency = cutoff;
        }
    }
}
