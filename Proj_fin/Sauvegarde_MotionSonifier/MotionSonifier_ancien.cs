using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class MotionSonifier : MonoBehaviour
{
    [Header("Arquivo de Som")]
    public AudioClip audioClip;

    [Header("Alvo de Rastreamento")]
    public Transform boneToTrack;

    [Header("Parâmetros Cinemáticos")]
    public float maxVelocityThreshold = 2.0f;

    [Header("Velocidade da Música (Ritmo Natural)")]
    public float minPlaybackSpeed = 0.85f;
    public float maxPlaybackSpeed = 1.25f;
    public float smoothSpeed = 4.0f;

    [Header("Volume")]
    public float minVolume = 0.2f;
    public float maxVolume = 1.0f;

    private AudioSource audioSource;
    private Vector3 previousPosition;
    private float currentVelocity;
    private float targetPitch;

    void Start()
    {
        audioSource = GetComponent<AudioSource>();

        if (audioClip != null)
        {
            audioSource.clip = audioClip;
            audioSource.loop = true;
            audioSource.playOnAwake = true;
            if (!audioSource.isPlaying)
            {
                audioSource.Play();
            }
        }

        if (boneToTrack != null)
        {
            previousPosition = boneToTrack.position;
        }

        targetPitch = minPlaybackSpeed;
    }

    void Update()
    {
        // Proteção contra divisão por zero quando o Unity Recorder inicia
        if (boneToTrack == null || Time.deltaTime <= 0.00001f) return;

        // 1. Calcula a velocidade instantânea do osso
        Vector3 currentPosition = boneToTrack.position;
        float distanceTravelled = Vector3.Distance(currentPosition, previousPosition);
        currentVelocity = distanceTravelled / Time.deltaTime;
        previousPosition = currentPosition;

        // Garante que nunca seja NaN
        if (float.IsNaN(currentVelocity) || float.IsInfinity(currentVelocity))
        {
            currentVelocity = 0f;
        }

        // 2. Normaliza entre 0 e 1
        float normalizedVelocity = Mathf.Clamp01(currentVelocity / Mathf.Max(0.01f, maxVelocityThreshold));

        // 3. Calcula os alvos de velocidade e volume
        targetPitch = Mathf.Lerp(minPlaybackSpeed, maxPlaybackSpeed, normalizedVelocity);
        float targetVolume = Mathf.Lerp(minVolume, maxVolume, normalizedVelocity);

        // 4. Se o volume ou pitch anterior virou NaN, reseta antes do Lerp
        if (float.IsNaN(audioSource.pitch)) audioSource.pitch = minPlaybackSpeed;
        if (float.IsNaN(audioSource.volume)) audioSource.volume = minVolume;

        audioSource.pitch = Mathf.Lerp(audioSource.pitch, targetPitch, Time.deltaTime * smoothSpeed);
        audioSource.volume = Mathf.Lerp(audioSource.volume, targetVolume, Time.deltaTime * smoothSpeed);
    }
}
