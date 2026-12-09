using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

public class OVRLogFilter : MonoBehaviour
{
#if UNITY_EDITOR
    const int k_MaxDistinct = 300;
    const string k_RepeatNote = " (las repeticiones de este mensaje no se muestran)";

    static readonly HashSet<string> s_Seen = new HashSet<string>();
    static readonly OVRPlugin.LogCallback2DelegateType s_Callback = Filter;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (FindAnyObjectByType<OVRLogFilter>() == null)
            new GameObject("RA Room Log Filter").AddComponent<OVRLogFilter>();
    }

    IEnumerator Start()
    {
        Install();
        yield return new WaitForSeconds(1f);
        Install();
    }

    void OnDestroy() => OVRPlugin.SetLogCallback2(null);

    static void Install()
    {
        lock (s_Seen)
            s_Seen.Clear();
        OVRPlugin.SetLogCallback2(s_Callback);
    }

    [AOT.MonoPInvokeCallback(typeof(OVRPlugin.LogCallback2DelegateType))]
    static void Filter(OVRPlugin.LogLevel logLevel, IntPtr message, int size)
    {
        var text = Marshal.PtrToStringAnsi(message, size);
        lock (s_Seen)
        {
            if (s_Seen.Count >= k_MaxDistinct || !s_Seen.Add(text))
                return;
        }
        if (logLevel <= OVRPlugin.LogLevel.Info)
            Debug.Log("[OVRPlugin] " + text + k_RepeatNote);
        else
            Debug.LogWarning("[OVRPlugin] " + text + k_RepeatNote);
    }
#endif
}
