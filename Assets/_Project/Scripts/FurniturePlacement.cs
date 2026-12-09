using System;
using Meta.XR.MRUtilityKit;
using Oculus.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

public enum PlacementRule
{
    Floor,
    Table,
    Wall,
    Free,
}

public class FurniturePlacement : MonoBehaviour
{
    const float k_WallSnapDistance = 0.5f;
    const float k_WallGap = 0.003f;
    const float k_SurfaceGap = 0.005f;
    const float k_DownSearch = 3f;
    const float k_Skin = 0.005f;
    const float k_OverlapTolerance = 0.03f;
    const float k_ScaleLabelTime = 1.5f;
    const MRUKAnchor.SceneLabels k_WallLabels = MRUKAnchor.SceneLabels.WALL_FACE | MRUKAnchor.SceneLabels.INVISIBLE_WALL_FACE;

    static Material s_ValidMaterial;
    static Material s_InvalidMaterial;
    static readonly Collider[] s_Overlaps = new Collider[32];

    readonly RaycastHit[] m_Hits = new RaycastHit[16];

    string m_Name;
    PlacementRule m_Rule;
    Vector3 m_BaseSize;
    float m_BaseScale;
    Rigidbody m_Body;
    Grabbable m_Grabbable;
    Collider[] m_OwnColliders;

    Vector3 m_HeldPosition;
    Quaternion m_HeldRotation;
    Vector3 m_HeldScale;
    bool m_WasGrabbed;

    bool m_HasValidPose;
    Vector3 m_ValidPosition;
    Quaternion m_ValidRotation;

    Transform m_Preview;
    Renderer m_PreviewRenderer;
    TextMeshPro m_ScaleLabel;
    float m_ShowScaleUntil;

    public PlacementRule Rule => m_Rule;
    public float ScaleFactor => transform.localScale.x / m_BaseScale;
    public Vector3 Size => m_BaseSize * ScaleFactor;

    static MRUKRoom CurrentRoom => MRUK.Instance != null ? MRUK.Instance.GetCurrentRoom() : null;
    static float FloorY => RoomFurniture.Instance != null ? RoomFurniture.Instance.FloorY : 0f;
    bool IsGrabbed => m_Grabbable != null && m_Grabbable.SelectingPointsCount > 0;
    bool IsWallItem => m_Rule == PlacementRule.Wall;

    public void Init(string displayName, PlacementRule rule, Vector3 size)
    {
        m_Name = displayName;
        m_Rule = rule;
        m_BaseSize = size;
        m_BaseScale = Mathf.Max(transform.localScale.x, 1e-4f);
        m_Body = GetComponent<Rigidbody>();
        m_Grabbable = GetComponent<Grabbable>();
        m_OwnColliders = GetComponentsInChildren<Collider>(true);
    }

    public void AfterSpawn()
    {
        if (!IsWallItem)
        {
            Remember(transform.position, transform.rotation);
            return;
        }
        if (TryGetWallInFront(out var position, out var rotation, out var wall))
        {
            Apply(position, rotation);
            Remember(position, rotation);
            Debug.Log("[RA Room] Colocación: '" + m_Name + "' en la pared de delante (" + wall.name + ").");
        }
        else
        {
            Debug.LogWarning("[RA Room] Colocación: no se ha encontrado ninguna pared para '" + m_Name + "'.");
        }
    }

    public void PlaceAt(Vector3 position, Quaternion rotation)
    {
        Apply(position, rotation);
        if (TryGetTarget(out var target, out var targetRotation, out _))
        {
            position = target;
            rotation = targetRotation;
            Apply(position, rotation);
        }
        Remember(position, rotation);
    }

    void LateUpdate()
    {
        var grabbed = IsGrabbed;
        if (grabbed)
        {
            if (!m_WasGrabbed)
                OnGrabbed();
            ConstrainToRoom();
            if (m_Rule != PlacementRule.Free)
                ShowPreview();
        }
        else if (m_WasGrabbed && m_Rule != PlacementRule.Free)
        {
            OnReleased();
        }
        m_WasGrabbed = grabbed;
        UpdateScaleLabel();
    }

    void OnDestroy()
    {
        if (m_Preview != null)
            Destroy(m_Preview.gameObject);
        if (m_ScaleLabel != null)
            Destroy(m_ScaleLabel.gameObject);
    }

    void OnGrabbed()
    {
        m_HeldPosition = transform.position;
        m_HeldRotation = transform.rotation;
        m_HeldScale = transform.localScale;
        if (RoomFurniture.Instance != null)
            RoomFurniture.Instance.Select(this);
    }

    void OnReleased()
    {
        HidePreview();
        if (TryGetTarget(out var position, out var rotation, out var where))
        {
            Apply(position, rotation);
            Remember(position, rotation);
            Debug.Log("[RA Room] Colocación: '" + m_Name + "' " + where + ".");
        }
        else if (m_HasValidPose)
        {
            Apply(m_ValidPosition, m_ValidRotation);
            Debug.Log("[RA Room] Colocación: '" + m_Name + "' " + where + "; vuelve a donde estaba.");
        }
    }

    void Apply(Vector3 position, Quaternion rotation)
    {
        m_Body.isKinematic = IsWallItem;
        RoomUtils.Stop(m_Body);
        RoomUtils.SetPose(m_Body, position, rotation);
    }

    void Remember(Vector3 position, Quaternion rotation)
    {
        m_HasValidPose = true;
        m_ValidPosition = position;
        m_ValidRotation = rotation;
    }

    void ConstrainToRoom()
    {
        var desiredPosition = transform.position;
        var desiredRotation = transform.rotation;
        var position = SweepAgainstRoom(m_HeldPosition, desiredPosition, desiredRotation);
        var rotation = desiredRotation;

        if (OverlapsRoom(position, rotation) && !OverlapsRoom(m_HeldPosition, m_HeldRotation))
        {
            rotation = m_HeldRotation;
            if (OverlapsRoom(position, rotation))
                position = m_HeldPosition;
        }
        if (position != desiredPosition || rotation != desiredRotation)
            transform.SetPositionAndRotation(position, rotation);

        ConstrainScale(position, rotation);
        m_HeldPosition = position;
        m_HeldRotation = rotation;
        m_HeldScale = transform.localScale;
    }

    Vector3 SweepAgainstRoom(Vector3 from, Vector3 to, Quaternion rotation)
    {
        var delta = to - from;
        var distance = delta.magnitude;
        if (distance <= 1e-4f)
            return to;
        var direction = delta / distance;
        return TryCastAgainstRoom(from, rotation, direction, distance, out var hitDistance)
            ? from + direction * Mathf.Max(0f, hitDistance - k_Skin)
            : to;
    }

    void ConstrainScale(Vector3 position, Quaternion rotation)
    {
        if (transform.localScale == m_HeldScale)
            return;
        if (OverlapsRoom(position, rotation))
        {
            var newScale = transform.localScale;
            transform.localScale = m_HeldScale;
            if (OverlapsRoom(position, rotation))
                transform.localScale = newScale;
        }
        if (transform.localScale != m_HeldScale)
            m_ShowScaleUntil = Time.unscaledTime + k_ScaleLabelTime;
    }

    bool TryCastAgainstRoom(Vector3 from, Quaternion rotation, Vector3 direction, float distance, out float hitDistance)
    {
        hitDistance = float.MaxValue;
        var halfExtents = Size * 0.5f * 0.98f;
        var count = Physics.BoxCastNonAlloc(from, halfExtents, direction, m_Hits, rotation, distance, ~0, QueryTriggerInteraction.Ignore);
        for (var i = 0; i < count; i++)
        {
            var hit = m_Hits[i];
            if (hit.distance > 0f && IsRoom(hit.collider))
                hitDistance = Mathf.Min(hitDistance, hit.distance);
        }
        return hitDistance < float.MaxValue;
    }

    bool OverlapsRoom(Vector3 position, Quaternion rotation)
    {
        var halfExtents = Vector3.Max(Size * 0.5f - Vector3.one * k_OverlapTolerance, Vector3.one * 0.005f);
        var count = Physics.OverlapBoxNonAlloc(position, halfExtents, s_Overlaps, rotation, ~0, QueryTriggerInteraction.Ignore);
        for (var i = 0; i < count; i++)
        {
            if (IsRoom(s_Overlaps[i]))
                return true;
        }
        return false;
    }

    bool IsRoom(Collider collider) => collider != null && collider.attachedRigidbody == null && !IsOwnCollider(collider);

    bool IsOwnCollider(Collider collider) => Array.IndexOf(m_OwnColliders, collider) >= 0;

    bool TryGetTarget(out Vector3 position, out Quaternion rotation, out string where)
    {
        if (!TryGetSurfaceTarget(out position, out rotation, out where))
        {
            where = "no tiene una pared cerca";
            return false;
        }
        if (OverlapsRoom(position, rotation))
        {
            where = "se metería dentro de un objeto real";
            return false;
        }
        return true;
    }

    bool TryGetSurfaceTarget(out Vector3 position, out Quaternion rotation, out string where)
    {
        rotation = Quaternion.LookRotation(HorizontalForward(), Vector3.up);
        switch (m_Rule)
        {
            case PlacementRule.Floor:
                position = RestingOn(FloorY);
                where = "en el suelo";
                return true;

            case PlacementRule.Table:
                position = TableTarget(out where);
                return true;

            case PlacementRule.Free:
                position = transform.position;
                rotation = transform.rotation;
                where = "donde se ha soltado";
                return true;

            default:
            {
                var found = TryGetClosestWall(transform.position, k_WallSnapDistance, out position, out rotation, out var wall);
                where = found ? "en la pared " + wall.name : "";
                return found;
            }
        }
    }

    Vector3 TableTarget(out string where)
    {
        var origin = transform.position;
        var room = CurrentRoom;
        if (room != null && room.Raycast(new Ray(origin, Vector3.down), k_DownSearch,
                new LabelFilter(MRUKAnchor.SceneLabels.TABLE), out var tableHit, out var table))
        {
            where = "encima de la mesa (" + table.name + ")";
            return RestingOn(tableHit.point.y);
        }
        if (TryRaycastDown(origin, out var hit))
        {
            where = "encima de '" + hit.collider.name + "'";
            return RestingOn(hit.point.y);
        }
        where = "donde se ha soltado";
        return origin;
    }

    Vector3 RestingOn(float surfaceY)
    {
        var position = transform.position;
        return new Vector3(position.x, surfaceY + Size.y * 0.5f + k_SurfaceGap, position.z);
    }

    Vector3 HorizontalForward() =>
        RoomUtils.Flatten(transform.forward, RoomUtils.Flatten(transform.up, Vector3.forward));

    bool TryRaycastDown(Vector3 from, out RaycastHit closest)
    {
        closest = default;
        var closestDistance = float.MaxValue;
        var count = Physics.RaycastNonAlloc(from, Vector3.down, m_Hits, k_DownSearch, ~0, QueryTriggerInteraction.Ignore);
        for (var i = 0; i < count; i++)
        {
            if (IsOwnCollider(m_Hits[i].collider) || m_Hits[i].distance >= closestDistance)
                continue;
            closestDistance = m_Hits[i].distance;
            closest = m_Hits[i];
        }
        return closestDistance < float.MaxValue;
    }

    bool TryGetClosestWall(Vector3 from, float maxDistance, out Vector3 position, out Quaternion rotation, out MRUKAnchor wall)
    {
        position = from;
        rotation = transform.rotation;
        wall = FindClosestWall(from, out var distance, out var point, out var normal);
        if (wall == null || distance > maxDistance)
            return false;

        var intoRoom = Vector3.ProjectOnPlane(normal.sqrMagnitude > 1e-6f ? normal : wall.transform.forward, Vector3.up);
        if (intoRoom.sqrMagnitude < 1e-6f)
            return false;
        intoRoom.Normalize();

        var head = RoomUtils.Head;
        var viewer = head != null ? head.position : from;
        if (Vector3.Dot(intoRoom, viewer - point) < 0f)
            intoRoom = -intoRoom;

        position = point + intoRoom * (Size.z * 0.5f + k_WallGap);
        rotation = Quaternion.LookRotation(intoRoom, Vector3.up);
        return true;
    }

    static MRUKAnchor FindClosestWall(Vector3 from, out float closestDistance, out Vector3 closestPoint, out Vector3 closestNormal)
    {
        MRUKAnchor closest = null;
        closestDistance = float.MaxValue;
        closestPoint = Vector3.zero;
        closestNormal = Vector3.zero;
        var room = CurrentRoom;
        if (room == null)
            return null;

        foreach (var anchor in room.Anchors)
        {
            if (anchor == null || !anchor.HasAnyLabel(k_WallLabels))
                continue;
            var distance = anchor.GetClosestSurfacePosition(from, out var point, out var normal, MRUKAnchor.ComponentType.Plane);
            if (distance >= closestDistance)
                continue;
            closest = anchor;
            closestDistance = distance;
            closestPoint = point;
            closestNormal = normal;
        }
        return closest;
    }

    bool TryGetWallInFront(out Vector3 position, out Quaternion rotation, out MRUKAnchor wall)
    {
        position = transform.position;
        rotation = transform.rotation;
        wall = null;
        var head = RoomUtils.Head;
        var room = CurrentRoom;
        if (head == null || room == null)
            return false;

        var forward = RoomUtils.Flatten(head.forward, Vector3.forward);
        var height = Mathf.Clamp(head.position.y - 0.2f, FloorY + 0.8f, FloorY + 1.8f);
        var origin = new Vector3(head.position.x, height, head.position.z);

        var lookPoint = origin + forward;
        if (room.Raycast(new Ray(origin, forward), 20f, new LabelFilter(k_WallLabels), out var hit, out _))
            lookPoint = hit.point;
        return TryGetClosestWall(lookPoint, float.MaxValue, out position, out rotation, out wall);
    }

    void ShowPreview()
    {
        if (m_Preview == null)
            CreatePreview();
        var valid = TryGetTarget(out var position, out var rotation, out _);
        if (!valid)
        {
            position = transform.position;
            rotation = transform.rotation;
        }
        m_Preview.SetPositionAndRotation(position, rotation);
        m_Preview.localScale = Size * 1.02f;
        m_PreviewRenderer.sharedMaterial = valid ? s_ValidMaterial : s_InvalidMaterial;
        if (!m_Preview.gameObject.activeSelf)
            m_Preview.gameObject.SetActive(true);
    }

    void HidePreview()
    {
        if (m_Preview != null)
            m_Preview.gameObject.SetActive(false);
    }

    void CreatePreview()
    {
        if (s_ValidMaterial == null)
        {
            s_ValidMaterial = CreateTransparentMaterial(new Color(0.3f, 1f, 0.5f, 0.3f));
            s_InvalidMaterial = CreateTransparentMaterial(new Color(1f, 0.25f, 0.2f, 0.3f));
        }
        var preview = RoomUtils.CreateVisual(PrimitiveType.Cube, "Silueta " + m_Name, s_ValidMaterial, false);
        m_PreviewRenderer = preview.GetComponent<Renderer>();
        m_Preview = preview.transform;
        preview.SetActive(false);
    }

    void UpdateScaleLabel()
    {
        if (Time.unscaledTime >= m_ShowScaleUntil)
        {
            if (m_ScaleLabel != null && m_ScaleLabel.gameObject.activeSelf)
                m_ScaleLabel.gameObject.SetActive(false);
            return;
        }
        if (m_ScaleLabel == null)
            m_ScaleLabel = RoomUtils.CreateLabel("Tamaño " + m_Name, 0.6f, Color.white, 0.2f, Color.black);
        if (!m_ScaleLabel.gameObject.activeSelf)
            m_ScaleLabel.gameObject.SetActive(true);

        m_ScaleLabel.text = Mathf.RoundToInt(ScaleFactor * 100f) + " %";
        var position = transform.position + Vector3.up * (Size.y * 0.5f + 0.1f);
        m_ScaleLabel.transform.SetPositionAndRotation(position, RoomUtils.FacingCamera(position));
    }

    static Material CreateTransparentMaterial(Color color)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 0f);
        material.SetOverrideTag("RenderType", "Transparent");
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)RenderQueue.Transparent;
        material.SetColor("_BaseColor", color);
        return material;
    }
}
