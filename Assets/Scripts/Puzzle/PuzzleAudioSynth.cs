using UnityEngine;

/// <summary>
/// Generates simple synthesized musical tones and SFX clips at runtime so puzzles have audio feedback without external audio files.
/// </summary>
public static class PuzzleAudioSynth
{
    private const int SampleRate = 44100;

    public static AudioClip CreateTone(float frequency, float duration, float volume = 0.25f, bool decay = true)
    {
        int sampleCount = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / SampleRate;
            float env = 1f;
            if (decay)
            {
                float attack = Mathf.Clamp01(t / 0.015f);
                float release = Mathf.Clamp01(1f - (t / duration));
                env = attack * release * release;
            }

            // Fundamental + soft 2nd harmonic for warmer chime/piano tone
            float wave = Mathf.Sin(2f * Mathf.PI * frequency * t) * 0.78f
                       + Mathf.Sin(2f * Mathf.PI * frequency * 2f * t) * 0.22f;
            samples[i] = wave * env * volume;
        }

        AudioClip clip = AudioClip.Create($"Tone_{frequency:F0}", sampleCount, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    public static AudioClip CreateErrorTone(float duration = 0.22f, float volume = 0.2f)
    {
        int sampleCount = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / SampleRate;
            float env = 1f - (t / duration);
            float wave = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 155f * t)) * 0.5f
                       + Mathf.Sin(2f * Mathf.PI * 116f * t) * 0.5f;
            samples[i] = wave * env * volume;
        }

        AudioClip clip = AudioClip.Create("ErrorTone", sampleCount, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    public static AudioClip CreateSuccessFanfare(float volume = 0.22f)
    {
        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f }; // C5 E5 G5 C6
        float noteDur = 0.11f;
        int totalSamples = Mathf.RoundToInt(SampleRate * (noteDur * notes.Length + 0.15f));
        float[] samples = new float[totalSamples];

        for (int n = 0; n < notes.Length; n++)
        {
            int startSample = Mathf.RoundToInt(n * noteDur * SampleRate);
            int len = Mathf.RoundToInt((noteDur + 0.12f) * SampleRate);
            for (int i = 0; i < len && startSample + i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float dur = noteDur + 0.12f;
                float env = Mathf.Clamp01(t / 0.01f) * Mathf.Clamp01(1f - t / dur);
                samples[startSample + i] += Mathf.Sin(2f * Mathf.PI * notes[n] * t) * env * volume;
            }
        }

        AudioClip clip = AudioClip.Create("SuccessFanfare", totalSamples, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
