using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Playables;
using UnityEngine.Animations;

public class HandPositionPitchController : MonoBehaviour
{
    public enum TrackAxis
    {
        X,
        Y,
        Z
    }

    [Serializable]
    public class BoneAudioTrack
    {
        public string label = "Membre";
        public bool enabled = true;
        public HumanBodyBones bone = HumanBodyBones.RightHand;

        [Header("Audio")]
        public AudioMixer musicMixer;
        public string pitchParameterName = "";
        public AudioSource targetAudioSource;
        public string volumeParameterName = "";
        public bool controlAudioSourcePitch = false; // Utile si aucun AudioMixer n'est assigné

        [Header("Suivi & Plages")]
        public TrackAxis trackedAxis = TrackAxis.Y;
        public float minBoneValue = 0.20f;
        public float maxBoneValue = 1.80f;
        public float minPitch = 0.50f;
        public float maxPitch = 2.00f;
        public float minVolume = 0.25f;
        public float maxVolume = 1.00f;

        [NonSerialized] public float currentPitch = 1.0f;
        [NonSerialized] public float currentVolume = 0.8f;
    }

    [Header("Références Animation & Audio")]
    public Animator characterAnimator;
    public AnimationClip clipToPlay; // Optionnel : laissez vide si l'Animator joue déjà l'animation
    public HumanBodyBones handBone = HumanBodyBones.LeftHand;
    public AudioMixer musicMixer;
    public string pitchParameterName = "MusicPitch";

    [Header("Contrôle du Volume (optionnel)")]
    public AudioSource targetAudioSource; // Contrôle direct de .volume (0 à 1)
    public string volumeParameterName = ""; // Optionnel : paramètre exposé sur le Mixer (ex. "MusicVolume")
    public float defaultVolume = 0.80f;
    public float minVolume = 0.25f;
    public float maxVolume = 1.00f;

    [Header("Suivi de la main")]
    public TrackAxis trackedAxis = TrackAxis.Y;
    public bool useLocalSpace = false;
    public float minHandValue = 0.20f;
    public float maxHandValue = 1.80f;

    [Header("Plage de hauteur (Pitch)")]
    public float defaultPitch = 1.00f;
    public float minPitch = 0.50f;
    public float maxPitch = 2.00f;
    public float smoothSpeed = 12f;

    [Header("Autres membres (autre main, pieds, bassin)")]
    public List<BoneAudioTrack> additionalTracks = new List<BoneAudioTrack>
    {
        new BoneAudioTrack { label = "Autre main (Main droite)", bone = HumanBodyBones.RightHand },
        new BoneAudioTrack { label = "Pied gauche", bone = HumanBodyBones.LeftFoot, minBoneValue = 0.0f, maxBoneValue = 1.0f },
        new BoneAudioTrack { label = "Pied droit", bone = HumanBodyBones.RightFoot, minBoneValue = 0.0f, maxBoneValue = 1.0f },
        new BoneAudioTrack { label = "Bassin (Hips)", bone = HumanBodyBones.Hips, minBoneValue = 0.5f, maxBoneValue = 1.3f }
    };

    [Header("Debug")]
    public bool logValues = false;

    private PlayableGraph _graph;
    private AnimationClipPlayable _clipPlayable;
    private bool _graphInitialized;

    private float _currentPitch = 1.0f;
    private float _currentVolume = 0.8f;

    void Start()
    {
        _currentPitch = defaultPitch;
        _currentVolume = Mathf.Clamp01(defaultVolume);
        ApplyAudioParameters(_currentPitch, _currentVolume, targetAudioSource, musicMixer, pitchParameterName, volumeParameterName, false);

        if (additionalTracks != null)
        {
            foreach (var track in additionalTracks)
            {
                if (track == null)
                    continue;

                track.currentPitch = defaultPitch;
                track.currentVolume = Mathf.Clamp01(defaultVolume);

                if (track.enabled)
                {
                    ApplyAudioParameters(
                        track.currentPitch,
                        track.currentVolume,
                        track.targetAudioSource,
                        track.musicMixer,
                        track.pitchParameterName,
                        track.volumeParameterName,
                        track.controlAudioSourcePitch);
                }
            }
        }

        if (characterAnimator != null && clipToPlay != null)
        {
            _graph = PlayableGraph.Create("HandPositionPitchGraph");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);

            var playableOutput = AnimationPlayableOutput.Create(_graph, "Animation", characterAnimator);
            _clipPlayable = AnimationClipPlayable.Create(_graph, clipToPlay);
            playableOutput.SetSourcePlayable(_clipPlayable);
            _graphInitialized = true;
        }
    }

    void Update()
    {
        if (characterAnimator == null || !characterAnimator.isHuman)
            return;

        if (_graphInitialized && _graph.IsValid())
        {
            float evalTime = clipToPlay.isLooping
                ? Time.time % Mathf.Max(0.0001f, clipToPlay.length)
                : Mathf.Min(Time.time, clipToPlay.length);

            _clipPlayable.SetTime(evalTime);
            _graph.Evaluate(0f);
        }

        UpdateBoneTrack(
            handBone,
            trackedAxis,
            minHandValue,
            maxHandValue,
            minPitch,
            maxPitch,
            minVolume,
            maxVolume,
            ref _currentPitch,
            ref _currentVolume,
            targetAudioSource,
            musicMixer,
            pitchParameterName,
            volumeParameterName,
            false,
            "Principal");

        if (additionalTracks != null)
        {
            foreach (var track in additionalTracks)
            {
                if (track == null || !track.enabled)
                    continue;

                UpdateBoneTrack(
                    track.bone,
                    track.trackedAxis,
                    track.minBoneValue,
                    track.maxBoneValue,
                    track.minPitch,
                    track.maxPitch,
                    track.minVolume,
                    track.maxVolume,
                    ref track.currentPitch,
                    ref track.currentVolume,
                    track.targetAudioSource,
                    track.musicMixer,
                    track.pitchParameterName,
                    track.volumeParameterName,
                    track.controlAudioSourcePitch,
                    track.label);
            }
        }
    }

    private void UpdateBoneTrack(
        HumanBodyBones bone,
        TrackAxis axis,
        float minVal,
        float maxVal,
        float minP,
        float maxP,
        float minV,
        float maxV,
        ref float currentPitch,
        ref float currentVolume,
        AudioSource audioSource,
        AudioMixer mixer,
        string pitchParam,
        string volumeParam,
        bool controlSourcePitch,
        string logLabel)
    {
        Transform boneTransform = characterAnimator.GetBoneTransform(bone);
        if (boneTransform == null)
            return;

        Vector3 bonePos = useLocalSpace
            ? characterAnimator.transform.InverseTransformPoint(boneTransform.position)
            : boneTransform.position;

        float axisValue = GetAxisValue(bonePos, axis);
        float normalized = Mathf.InverseLerp(minVal, maxVal, axisValue);
        float targetPitch = Mathf.Lerp(minP, maxP, normalized);
        float targetVolume = Mathf.Lerp(minV, maxV, normalized);

        currentPitch = Mathf.Lerp(currentPitch, targetPitch, Time.deltaTime * smoothSpeed);
        currentVolume = Mathf.Lerp(currentVolume, targetVolume, Time.deltaTime * smoothSpeed);

        ApplyAudioParameters(currentPitch, currentVolume, audioSource, mixer, pitchParam, volumeParam, controlSourcePitch);

        if (logValues)
        {
            Debug.Log($"[{logLabel}] {bone} | {axis}: {axisValue:F3} | Pitch: {currentPitch:F3} | Vol: {currentVolume:F3}");
        }
    }

    private void ApplyAudioParameters(
        float pitchValue,
        float volumeValue,
        AudioSource audioSource,
        AudioMixer mixer,
        string pitchParam,
        string volumeParam,
        bool controlSourcePitch)
    {
        float clampedVol = Mathf.Clamp01(volumeValue);

        if (audioSource != null)
        {
            audioSource.volume = clampedVol;
            if (controlSourcePitch)
            {
                audioSource.pitch = pitchValue;
            }
        }

        if (mixer != null)
        {
            if (!string.IsNullOrEmpty(pitchParam))
            {
                mixer.SetFloat(pitchParam, pitchValue);
            }

            if (!string.IsNullOrEmpty(volumeParam))
            {
                float db = clampedVol <= 0.0001f ? -80f : Mathf.Log10(clampedVol) * 20f;
                mixer.SetFloat(volumeParam, db);
            }
        }
    }

    private float GetAxisValue(Vector3 pos, TrackAxis axis)
    {
        switch (axis)
        {
            case TrackAxis.X:
                return pos.x;
            case TrackAxis.Z:
                return pos.z;
            default:
                return pos.y;
        }
    }

    void OnDestroy()
    {
        if (_graphInitialized && _graph.IsValid())
        {
            _graph.Destroy();
        }
    }
}
