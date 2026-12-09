using System;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

public static class RoomUtils
{
    public const int SampleRate = 44100;

    public static Transform Head => Camera.main != null ? Camera.main.transform : null;

    public static Quaternion FacingCamera(Vector3 position)
    {
        var head = Head;
        return head != null ? Quaternion.LookRotation(position - head.position, Vector3.up) : Quaternion.identity;
    }

    public static Vector3 Flatten(Vector3 direction, Vector3 fallback)
    {
        var flat = Vector3.ProjectOnPlane(direction, Vector3.up);
        return flat.sqrMagnitude < 1e-4f ? fallback : flat.normalized;
    }

    public static void SetPose(Rigidbody body, Vector3 position, Quaternion rotation)
    {
        body.transform.SetPositionAndRotation(position, rotation);
        body.position = position;
        body.rotation = rotation;
    }

    public static void Stop(Rigidbody body)
    {
        if (body.isKinematic)
            return;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
    }

    public static GameObject CreateVisual(PrimitiveType type, string name, Material material, bool castShadows)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        var renderer = go.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        if (!castShadows)
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    public static Material CreateUnlitMaterial(Color color)
    {
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        var material = new Material(shader != null ? shader : Shader.Find("Unlit/Color"));
        material.SetColor("_BaseColor", color);
        material.color = color;
        return material;
    }

    public static TextMeshPro CreateLabel(string name, float fontSize, Color color, float outlineWidth, Color outlineColor)
    {
        var label = new GameObject(name).AddComponent<TextMeshPro>();
        label.fontSize = fontSize;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.color = color;
        label.outlineWidth = outlineWidth;
        label.outlineColor = outlineColor;
        return label;
    }

    public static AudioSource AddSound(GameObject go, AudioClip clip, float minDistance)
    {
        var audio = go.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 1f;
        audio.minDistance = minDistance;
        audio.clip = clip;
        return audio;
    }

    public static AudioClip CreateClip(string name, int sampleCount, Func<float, float> waveform)
    {
        var samples = new float[sampleCount];
        for (var i = 0; i < sampleCount; i++)
            samples[i] = waveform((float)i / SampleRate);
        var clip = AudioClip.Create(name, sampleCount, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
