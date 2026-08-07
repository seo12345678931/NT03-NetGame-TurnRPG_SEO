using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Audio;

[RequireComponent(typeof(Animator))]
public class CharacterVisual : MonoBehaviour
{
    public event Action ActionImpact;

    [Header("Walking Sound")]
    [SerializeField] private AudioSource walkingAudioSource;
    [SerializeField] private AudioMixerGroup sfxMixer;
    [SerializeField] private AudioClip walkingClip;
    [SerializeField, Range(0f, 1f)] private float walkingVolume = 1f;
    [SerializeField, Range(0.1f, 3f)] private float walkingPitch = 1f;

    [Header("Action Sounds")]
    [SerializeField] private AudioSource actionAudioSource;
    [SerializeField] private AudioClip attackClip;
    [SerializeField] private AudioClip hurtClip;
    [SerializeField] private AudioClip deathClip;
    [SerializeField] private AudioClip skill01Clip;
    [SerializeField] private AudioClip skill02Clip;
    [SerializeField] private AudioClip skill03Clip;
    [SerializeField, Range(0f, 1f)] private float actionVolume = 1f;
    [SerializeField, Range(0.1f, 3f)] private float actionPitch = 1f;
    [SerializeField, Min(0f)] private float actionSoundDuration = 1f;
    [SerializeField, Min(0f)] private float attackSoundDelay = 0f;
    [SerializeField, Min(0f)] private float skill01SoundDelay = 0f;
    [SerializeField, Min(0f)] private float skill02SoundDelay = 0f;
    [SerializeField, Min(0f)] private float skill01SoundDuration = 0f;
    [SerializeField, Min(0f)] private float skill01SoundPitch = 0f;
    [SerializeField, Min(1)] private int skill02SoundRepeatCount = 1;
    [SerializeField, Min(0f)] private float skill02SoundRepeatInterval = 0.18f;
    [SerializeField, Min(0f)] private float skill02SoundPitch = 0f;
    [SerializeField] private bool stopActionSoundAfterDuration = true;

    private Animator animator;
    private Coroutine actionSoundStopRoutine;

    

    void Awake()
    {
        animator = GetComponent<Animator>();
        if (walkingAudioSource == null)
        {
            walkingAudioSource = GetComponent<AudioSource>();
        }

        if (walkingAudioSource == null && walkingClip != null)
        {
            walkingAudioSource = gameObject.AddComponent<AudioSource>();
        }

        if (walkingAudioSource != null)
        {
            walkingAudioSource.playOnAwake = false;
            walkingAudioSource.loop = true;
            walkingAudioSource.clip = walkingClip;
            walkingAudioSource.volume = walkingVolume;
            walkingAudioSource.pitch = walkingPitch;
            walkingAudioSource.outputAudioMixerGroup = sfxMixer;
        }

        bool hasActionClips = attackClip != null
                              || hurtClip != null
                              || deathClip != null
                              || skill01Clip != null
                              || skill02Clip != null
                              || skill03Clip != null;

        if (actionAudioSource == null && hasActionClips)
        {
            actionAudioSource = walkingAudioSource == null ? GetComponent<AudioSource>() : null;
            if (actionAudioSource == null)
            {
                actionAudioSource = gameObject.AddComponent<AudioSource>();
            }
        }

        if (actionAudioSource != null)
        {
            actionAudioSource.playOnAwake = false;
            actionAudioSource.loop = false;
            actionAudioSource.volume = actionVolume;
            actionAudioSource.pitch = actionPitch;
            actionAudioSource.outputAudioMixerGroup = sfxMixer;
        }
    }


    public void PlayAttack()
    {
        ReleaseHeldPose();
        animator.SetTrigger("doAttack");
        PlayActionSoundForCurrentAnimation(attackClip, 0f, attackSoundDelay);
    }

    public void PlayHurt()
    {
        ReleaseHeldPose();
        animator.SetTrigger("doHurt");
        PlayActionSoundForCurrentAnimation(hurtClip);
    }

    public void StopHurtSound()
    {
        if (actionAudioSource == null || actionAudioSource.clip != hurtClip || !actionAudioSource.isPlaying)
        {
            return;
        }

        if (actionSoundStopRoutine != null)
        {
            StopCoroutine(actionSoundStopRoutine);
            actionSoundStopRoutine = null;
        }

        actionAudioSource.Stop();
    }

    public void PlayDeath()
    {
        ReleaseHeldPose();
        animator.SetTrigger("doDeath");
        PlayActionSoundForCurrentAnimation(deathClip);
    }

   
    public void SetWalking(bool isWalking)
    {
        animator.SetBool("isWalking", isWalking);
        SetWalkingSound(isWalking);
    }

    private void SetWalkingSound(bool isWalking)
    {
        if (walkingAudioSource == null || walkingClip == null)
        {
            return;
        }

        if (isWalking)
        {
            if (walkingAudioSource.clip != walkingClip)
            {
                walkingAudioSource.clip = walkingClip;
            }

            walkingAudioSource.volume = walkingVolume;
            walkingAudioSource.pitch = walkingPitch;
            if (!walkingAudioSource.isPlaying)
            {
                walkingAudioSource.Play();
            }
        }
        else if (walkingAudioSource.isPlaying)
        {
            walkingAudioSource.Stop();
        }
    }

    public void PlaySkill_01()
    {
        ReleaseHeldPose();
        animator.SetTrigger("doSkill_01");
        PlayActionSoundForCurrentAnimation(skill01Clip, skill01SoundDuration, skill01SoundDelay, skill01SoundPitch);
    }

    public void PlaySkill_02()
    {
        ReleaseHeldPose();
        animator.SetTrigger("doSkill_02");
        if (skill02SoundRepeatCount > 1)
        {
            PlayRepeatedActionSound(skill02Clip, skill02SoundRepeatCount, skill02SoundRepeatInterval, skill02SoundDelay, skill02SoundPitch);
            return;
        }

        PlayActionSoundForCurrentAnimation(skill02Clip, 0f, skill02SoundDelay, skill02SoundPitch);
    }

    public void PlaySkill_03()
    {
        ReleaseHeldPose();
        animator.SetTrigger("doSkill_03");
        PlayActionSoundForCurrentAnimation(skill03Clip);
    }

    public void HoldCurrentPose()
    {
        animator.speed = 0f;
    }

    public void ReleaseHeldPose()
    {
        animator.speed = 1f;
    }

    private void PlayActionSoundForCurrentAnimation(AudioClip clip, float durationOverride = 0f, float startDelay = 0f, float pitchOverride = 0f)
    {
        if (actionAudioSource == null || clip == null)
        {
            return;
        }

        if (actionSoundStopRoutine != null)
        {
            StopCoroutine(actionSoundStopRoutine);
            actionSoundStopRoutine = null;
        }

        if (startDelay > 0f)
        {
            actionSoundStopRoutine = StartCoroutine(PlayActionSoundAfterDelay(clip, durationOverride, startDelay, pitchOverride));
            return;
        }

        PlayActionSoundNow(clip, durationOverride, pitchOverride);
    }

    private IEnumerator PlayActionSoundAfterDelay(AudioClip clip, float durationOverride, float startDelay, float pitchOverride)
    {
        yield return new WaitForSeconds(startDelay);
        PlayActionSoundNow(clip, durationOverride, pitchOverride);
    }

    private void PlayActionSoundNow(AudioClip clip, float durationOverride, float pitchOverride = 0f)
    {
        if (actionAudioSource == null || clip == null)
        {
            actionSoundStopRoutine = null;
            return;
        }

        actionAudioSource.volume = actionVolume;
        actionAudioSource.pitch = pitchOverride > 0f ? pitchOverride : actionPitch;
        actionAudioSource.loop = false;
        actionAudioSource.clip = clip;
        actionAudioSource.Play();

        if (stopActionSoundAfterDuration)
        {
            float duration = durationOverride > 0f ? durationOverride : actionSoundDuration;
            actionSoundStopRoutine = StartCoroutine(StopActionSoundAfterDuration(duration));
            return;
        }

        actionSoundStopRoutine = null;
    }

    private void PlayRepeatedActionSound(AudioClip clip, int repeatCount, float interval, float startDelay = 0f, float pitchOverride = 0f)
    {
        if (actionAudioSource == null || clip == null)
        {
            return;
        }

        if (actionSoundStopRoutine != null)
        {
            StopCoroutine(actionSoundStopRoutine);
        }

        actionSoundStopRoutine = StartCoroutine(PlayRepeatedActionSoundRoutine(clip, repeatCount, interval, startDelay, pitchOverride));
    }

    private IEnumerator PlayRepeatedActionSoundRoutine(AudioClip clip, int repeatCount, float interval, float startDelay, float pitchOverride)
    {
        repeatCount = Mathf.Max(1, repeatCount);
        interval = Mathf.Max(0f, interval);
        startDelay = Mathf.Max(0f, startDelay);

        if (startDelay > 0f)
        {
            yield return new WaitForSeconds(startDelay);
        }

        actionAudioSource.volume = actionVolume;
        actionAudioSource.pitch = pitchOverride > 0f ? pitchOverride : actionPitch;
        actionAudioSource.loop = false;

        for (int i = 0; i < repeatCount; i++)
        {
            actionAudioSource.PlayOneShot(clip, actionVolume);
            if (i < repeatCount - 1)
            {
                yield return new WaitForSeconds(interval);
            }
        }

        actionSoundStopRoutine = null;
    }

    private IEnumerator StopActionSoundAfterDuration(float duration)
    {
        float elapsed = 0f;
        duration = Mathf.Max(0f, duration);
        while (elapsed < duration && actionAudioSource != null && actionAudioSource.isPlaying)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        if (actionAudioSource != null && actionAudioSource.isPlaying)
        {
            actionAudioSource.Stop();
        }

        actionSoundStopRoutine = null;
    }

    // Animation Event에서 호출합니다. 공격/스킬 클립의 실제 타격 프레임에 추가하세요.
    public void OnActionImpact()
    {
        ActionImpact?.Invoke();
    }

    public void AnimationEvent_ActionImpact()
    {
        OnActionImpact();
    }

    public void AnimationEvent_Hit()
    {
        OnActionImpact();
    }
}
