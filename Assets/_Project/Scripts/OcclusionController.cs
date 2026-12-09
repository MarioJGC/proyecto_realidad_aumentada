using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class OcclusionController : MonoBehaviour
{
    const string k_RoomMeshShader = "RARoom/RoomMeshGrid";
    const string k_OccluderShader = "RARoom/RoomMeshOccluder";
    const float k_SearchInterval = 2f;

    public static OcclusionController Instance { get; private set; }

    readonly Dictionary<MeshFilter, MeshRenderer> m_Occluders = new Dictionary<MeshFilter, MeshRenderer>();
    Material m_Material;

    public bool Enabled { get; private set; } = true;
    public bool Ready => m_Occluders.Count > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (FindAnyObjectByType<OcclusionController>() == null)
            new GameObject("RA Room Occlusion").AddComponent<OcclusionController>();
    }

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    IEnumerator Start()
    {
        var shader = Shader.Find(k_OccluderShader);
        if (shader == null)
        {
            Debug.LogWarning("[RA Room] Oclusión: no se encuentra el shader " + k_OccluderShader + "; no habrá oclusión.");
            yield break;
        }
        m_Material = new Material(shader) { name = "RA Room Oclusor" };

        var announced = false;
        while (true)
        {
            AddMissingOccluders();
            if (!announced && Ready)
            {
                announced = true;
                Debug.Log("[RA Room] Oclusión: malla de la habitación lista para ocultar los muebles (" + m_Occluders.Count
                    + " partes); oclusión " + (Enabled ? "activada" : "desactivada") + ".");
            }
            yield return new WaitForSeconds(k_SearchInterval);
        }
    }

    public bool Toggle()
    {
        Enabled = !Enabled;
        foreach (var occluder in m_Occluders.Values)
        {
            if (occluder != null)
                occluder.enabled = Enabled;
        }
        Debug.Log("[RA Room] Oclusión: " + (Enabled ? "activada" : "desactivada") + ".");
        return Enabled;
    }

    void AddMissingOccluders()
    {
        foreach (var renderer in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
        {
            if (!IsRoomMesh(renderer))
                continue;
            var filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || m_Occluders.ContainsKey(filter))
                continue;
            m_Occluders[filter] = CreateOccluder(renderer.transform, filter.sharedMesh);
        }
    }

    static bool IsRoomMesh(Renderer renderer)
    {
        var material = renderer.sharedMaterial;
        return material != null && material.shader != null && material.shader.name == k_RoomMeshShader;
    }

    MeshRenderer CreateOccluder(Transform parent, Mesh mesh)
    {
        var go = new GameObject("Oclusor");
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var occluder = go.AddComponent<MeshRenderer>();
        occluder.sharedMaterial = m_Material;
        occluder.shadowCastingMode = ShadowCastingMode.Off;
        occluder.receiveShadows = false;
        occluder.enabled = Enabled;
        return occluder;
    }
}
