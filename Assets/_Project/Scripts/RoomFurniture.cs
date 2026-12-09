using System.Collections;
using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using Oculus.Interaction;
using UnityEngine;

public class RoomFurniture : MonoBehaviour
{
    public struct FurnitureType
    {
        public string Name;
        public FurnitureShape Shape;
        public PlacementRule Rule;
        public Vector3 Size;
        public Color Color;
        public float Mass;

        public FurnitureType(string name, FurnitureShape shape, PlacementRule rule, Vector3 size, Color color, float mass)
        {
            Name = name;
            Shape = shape;
            Rule = rule;
            Size = size;
            Color = color;
            Mass = mass;
        }
    }

    public static readonly FurnitureType[] Catalog =
    {
        new FurnitureType("Sofá", FurnitureShape.Sofa, PlacementRule.Floor, new Vector3(1.6f, 0.8f, 0.8f), new Color(0.35f, 0.45f, 0.65f), 40f),
        new FurnitureType("Lámpara", FurnitureShape.Lamp, PlacementRule.Table, new Vector3(0.22f, 0.45f, 0.22f), new Color(0.95f, 0.88f, 0.65f), 2f),
        new FurnitureType("Cuadro", FurnitureShape.Picture, PlacementRule.Wall, new Vector3(0.6f, 0.4f, 0.03f), new Color(0.3f, 0.2f, 0.12f), 1.5f),
        new FurnitureType("Balda", FurnitureShape.Shelf, PlacementRule.Wall, new Vector3(0.8f, 0.12f, 0.25f), new Color(0.65f, 0.45f, 0.28f), 3f),
        new FurnitureType("Planta", FurnitureShape.Plant, PlacementRule.Table, new Vector3(0.25f, 0.5f, 0.25f), new Color(0.75f, 0.4f, 0.25f), 1.5f),
        new FurnitureType("Silla", FurnitureShape.Chair, PlacementRule.Floor, new Vector3(0.45f, 0.9f, 0.5f), new Color(0.6f, 0.4f, 0.24f), 5f),
        new FurnitureType("Cama", FurnitureShape.Bed, PlacementRule.Floor, new Vector3(1f, 0.8f, 2f), new Color(0.35f, 0.5f, 0.7f), 60f),
        new FurnitureType("Canasta", FurnitureShape.Hoop, PlacementRule.Wall, new Vector3(0.6f, 0.55f, 0.45f), new Color(0.9f, 0.35f, 0.1f), 4f),
        new FurnitureType("Pelota", FurnitureShape.Ball, PlacementRule.Free, Vector3.one * FurnitureModels.BallDiameter, new Color(0.9f, 0.45f, 0.12f), 0.6f),
        new FurnitureType("Diana", FurnitureShape.Dartboard, PlacementRule.Wall, new Vector3(0.45f, 0.45f, 0.04f), new Color(0.12f, 0.12f, 0.12f), 3f),
        new FurnitureType("Dardo", FurnitureShape.Dart, PlacementRule.Free, new Vector3(0.04f, 0.04f, 0.16f), new Color(0.2f, 0.4f, 0.85f), 0.03f),
    };

    public static readonly (string Name, Color Color)[] Palette =
    {
        ("Azul", new Color(0.3f, 0.45f, 0.75f)),
        ("Rojo", new Color(0.75f, 0.22f, 0.22f)),
        ("Verde", new Color(0.3f, 0.6f, 0.35f)),
        ("Amarillo", new Color(0.95f, 0.8f, 0.3f)),
        ("Blanco", new Color(0.92f, 0.92f, 0.9f)),
        ("Madera", new Color(0.55f, 0.36f, 0.22f)),
    };

    const int k_MaxItems = 16;
    const float k_FallLimit = 2f;
    const int k_MaxFalls = 3;
    const float k_MinScale = 0.5f;
    const float k_MaxScale = 2f;
    const float k_RoomSettleDelay = 0.5f;
    const float k_SafetyFloorThickness = 0.5f;
    static readonly Color s_MarkerColor = new Color(0.35f, 0.85f, 1f);

    class Item
    {
        public Rigidbody Body;
        public FurnitureType Type;
        public Vector3 SpawnPoint;
        public int Falls;
        public FurniturePlacement Placement;
        public List<TintedPart> Parts;
        public Color Color;
        public int Finish;

        public void ApplyLook() => FurnitureModels.ApplyLook(Parts, Color, Finish);
    }

    public static RoomFurniture Instance { get; private set; }

    public bool Ready { get; private set; }
    public float FloorY { get; private set; }
    public int Count => m_Items.Count;
    public string SelectedName => m_Selected?.Type.Name;
    public string SelectedFinishName => m_Selected != null ? FurnitureModels.FinishNames[m_Selected.Finish] : null;

    readonly List<Item> m_Items = new List<Item>();
    GameObject m_Template;
    Vector3 m_TemplateSize;
    Item m_Selected;
    Transform m_Marker;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (FindAnyObjectByType<RoomFurniture>() == null)
            new GameObject("RA Room Furniture").AddComponent<RoomFurniture>();
    }

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    IEnumerator Start()
    {
        if (!TryTakeTemplate())
            yield break;
        CreateMarker();
        yield return WaitForRoom();

        var room = MRUK.Instance.GetCurrentRoom();
        FloorY = GetFloorHeight(room);
        CreateSafetyFloor();
        Ready = true;
        Debug.Log("[RA Room] Muebles: listos para invocar (suelo a " + FloorY.ToString("F2") + " m, habitación "
            + (room != null ? room.name : "sin cargar") + ").");
    }

    bool TryTakeTemplate()
    {
        var template = FindAnyObjectByType<Grabbable>();
        if (template == null)
        {
            Debug.LogWarning("[RA Room] Muebles: no hay ningún objeto que se pueda coger en la escena. "
                + "Añade el Building Block 'Grab Interaction' (Meta XR SDK > Building Blocks > Interaction).");
            return false;
        }
        m_Template = template.gameObject;
        m_TemplateSize = MeasureRenderers(m_Template);
        m_Template.SetActive(false);
        return true;
    }

    static IEnumerator WaitForRoom()
    {
        while (MRUK.Instance == null)
            yield return null;
        var loaded = false;
        MRUK.Instance.RegisterSceneLoadedCallback(() => loaded = true);
        while (!loaded)
            yield return null;
        yield return new WaitForSeconds(k_RoomSettleDelay);
    }

    static float GetFloorHeight(MRUKRoom room)
    {
#pragma warning disable CS0618
        return room != null && room.FloorAnchor != null ? room.FloorAnchor.transform.position.y : 0f;
#pragma warning restore CS0618
    }

    public Rigidbody Spawn(int typeIndex, Vector3 position, Vector3 facing)
    {
        if (!Ready)
            return null;
        var type = Catalog[Mathf.Clamp(typeIndex, 0, Catalog.Length - 1)];
        var item = CreateItem(type, position);
        if (item == null)
            return null;
        PlaceAtSpawnPoint(item, facing);
        item.Placement.AfterSpawn();
        m_Selected = item;
        Debug.Log("[RA Room] Muebles: invocado '" + type.Name + "' (" + m_Items.Count + " en la habitación).");
        return item.Body;
    }

    Item CreateItem(FurnitureType type, Vector3 spawnPoint)
    {
        var body = CreateBody(type, out var parts);
        if (body == null)
            return null;

        if (m_Items.Count >= k_MaxItems)
            Remove(m_Items[0]);

        var item = new Item { Body = body, Type = type, SpawnPoint = spawnPoint, Parts = parts, Color = type.Color };
        item.ApplyLook();
        item.Placement = body.gameObject.AddComponent<FurniturePlacement>();
        item.Placement.Init(type.Name, type.Rule, type.Size);
        if (type.Shape == FurnitureShape.Dart)
            body.gameObject.AddComponent<DartStick>().Init(type.Size.z);
        m_Items.Add(item);
        return item;
    }

    public void Select(FurniturePlacement placement)
    {
        var item = m_Items.Find(i => i.Placement == placement);
        if (item != null)
            m_Selected = item;
    }

    public bool SetSelectedColor(Color color)
    {
        if (m_Selected == null)
            return false;
        m_Selected.Color = color;
        m_Selected.ApplyLook();
        return true;
    }

    public string CycleSelectedFinish()
    {
        if (m_Selected == null)
            return null;
        m_Selected.Finish = (m_Selected.Finish + 1) % FurnitureModels.FinishNames.Length;
        m_Selected.ApplyLook();
        return FurnitureModels.FinishNames[m_Selected.Finish];
    }

    public bool DuplicateSelected()
    {
        var source = m_Selected;
        if (source == null || source.Body == null)
            return false;
        var copy = CreateItem(source.Type, source.SpawnPoint);
        if (copy == null)
            return false;

        copy.Color = source.Color;
        copy.Finish = source.Finish;
        copy.ApplyLook();
        copy.Body.transform.localScale = source.Body.transform.localScale;

        var sourceTransform = source.Body.transform;
        var besideSource = sourceTransform.position + sourceTransform.right * (source.Placement.Size.x + 0.05f);
        copy.Placement.PlaceAt(besideSource, sourceTransform.rotation);
        m_Selected = copy;
        Debug.Log("[RA Room] Muebles: duplicado '" + source.Type.Name + "' (" + m_Items.Count + " en la habitación).");
        return true;
    }

    public bool DeleteSelected()
    {
        if (m_Selected == null)
            return false;
        Debug.Log("[RA Room] Muebles: borrado '" + m_Selected.Type.Name + "'.");
        Remove(m_Selected);
        return true;
    }

    public void ResetAll()
    {
        while (m_Items.Count > 0)
            Remove(m_Items[m_Items.Count - 1]);
        Debug.Log("[RA Room] Muebles: decoración reiniciada.");
    }

    void Remove(Item item)
    {
        if (item.Body != null)
            Destroy(item.Body.gameObject);
        m_Items.Remove(item);
        if (m_Selected == item)
            m_Selected = null;
    }

    void Update()
    {
        RespawnFallenItems();
        UpdateMarker();
    }

    void RespawnFallenItems()
    {
        for (var i = m_Items.Count - 1; i >= 0; i--)
        {
            var item = m_Items[i];
            if (item.Body == null)
            {
                Remove(item);
                continue;
            }
            if (item.Body.position.y > FloorY - k_FallLimit)
                continue;

            item.Falls++;
            if (item.Falls > k_MaxFalls)
            {
                Debug.LogWarning("[RA Room] Muebles: '" + item.Type.Name + "' sigue cayendo por debajo del suelo; se quita.");
                Remove(item);
                continue;
            }
            Debug.Log("[RA Room] Muebles: '" + item.Type.Name + "' ha atravesado el suelo; vuelve a aparecer.");
            PlaceAtSpawnPoint(item, Vector3.ProjectOnPlane(item.Body.transform.forward, Vector3.up));
            item.Placement.AfterSpawn();
        }
    }

    void CreateMarker()
    {
        var marker = RoomUtils.CreateVisual(PrimitiveType.Cube, "Marcador de selección", RoomUtils.CreateUnlitMaterial(s_MarkerColor), false);
        m_Marker = marker.transform;
        m_Marker.SetParent(transform, false);
        m_Marker.localScale = Vector3.one * 0.04f;
        marker.SetActive(false);
    }

    void UpdateMarker()
    {
        if (m_Marker == null)
            return;
        var visible = m_Selected != null && m_Selected.Body != null;
        if (m_Marker.gameObject.activeSelf != visible)
            m_Marker.gameObject.SetActive(visible);
        if (!visible)
            return;

        var center = m_Selected.Body.transform.position;
        var top = center.y + m_Selected.Placement.Size.y * 0.5f;
        var bob = Mathf.Sin(Time.time * 3f) * 0.015f;
        m_Marker.position = new Vector3(center.x, top + 0.1f + bob, center.z);
        m_Marker.rotation = Quaternion.Euler(45f, Time.time * 90f, 45f);
    }

    void CreateSafetyFloor()
    {
        var floor = new GameObject("Suelo de seguridad");
        floor.transform.SetParent(transform, false);
        floor.transform.position = new Vector3(0f, FloorY - k_SafetyFloorThickness * 0.5f, 0f);
        floor.AddComponent<BoxCollider>().size = new Vector3(200f, k_SafetyFloorThickness, 200f);
    }

    Rigidbody CreateBody(FurnitureType type, out List<TintedPart> parts)
    {
        var go = Instantiate(m_Template, m_Template.transform.parent);
        go.name = type.Name;
        ScaleToSize(go.transform, type.Size);
        var templateColliders = go.GetComponentsInChildren<Collider>(true);
        parts = BuildModel(go.transform, type);

        var body = go.GetComponent<Rigidbody>();
        if (body == null)
        {
            Debug.LogWarning("[RA Room] Muebles: la plantilla no tiene Rigidbody; '" + type.Name + "' no tendrá física.");
            Destroy(go);
            return null;
        }

        var usesOwnColliders = FurnitureModels.HasOwnColliders(type.Shape);
        foreach (var collider in templateColliders)
            collider.isTrigger = usesOwnColliders;

        ConfigurePhysics(body, type);
        ConfigureGrab(go);
        go.SetActive(true);
        return body;
    }

    void ScaleToSize(Transform target, Vector3 size)
    {
        var scale = m_Template.transform.localScale;
        target.localScale = new Vector3(
            scale.x * size.x / Mathf.Max(m_TemplateSize.x, 1e-3f),
            scale.y * size.y / Mathf.Max(m_TemplateSize.y, 1e-3f),
            scale.z * size.z / Mathf.Max(m_TemplateSize.z, 1e-3f));
    }

    static List<TintedPart> BuildModel(Transform root, FurnitureType type)
    {
        foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            renderer.enabled = false;

        var model = new GameObject("Modelo").transform;
        model.SetParent(root, false);
        var rootScale = root.localScale;
        model.localScale = new Vector3(1f / rootScale.x, 1f / rootScale.y, 1f / rootScale.z);
        return FurnitureModels.Build(type.Shape, model, type.Size);
    }

    static void ConfigurePhysics(Rigidbody body, FurnitureType type)
    {
        var isThrowable = type.Rule == PlacementRule.Free;
        body.isKinematic = false;
        body.useGravity = true;
        body.mass = type.Mass;
        body.linearDamping = isThrowable ? 0.05f : 0.5f;
        body.angularDamping = isThrowable ? 0.3f : 2f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
    }

    static void ConfigureGrab(GameObject go)
    {
        var grabbable = go.GetComponent<Grabbable>();
        if (grabbable == null)
            return;

        grabbable.InjectOptionalKinematicWhileSelected(true);
        grabbable.InjectOptionalThrowWhenUnselected(true);

        var transformer = go.AddComponent<GrabFreeTransformer>();
        transformer.InjectOptionalRotationConstraints(new TransformerUtils.RotationConstraints
        {
            XAxis = Locked(0f, 0f),
            YAxis = new TransformerUtils.ConstrainedAxis(),
            ZAxis = Locked(0f, 0f),
        });
        transformer.InjectOptionalScaleConstraints(new TransformerUtils.ScaleConstraints
        {
            ConstraintsAreRelative = true,
            XAxis = Locked(k_MinScale, k_MaxScale),
            YAxis = Locked(k_MinScale, k_MaxScale),
            ZAxis = Locked(k_MinScale, k_MaxScale),
        });
        grabbable.InjectOptionalOneGrabTransformer(transformer);
        grabbable.InjectOptionalTwoGrabTransformer(transformer);
    }

    static TransformerUtils.ConstrainedAxis Locked(float min, float max) => new TransformerUtils.ConstrainedAxis
    {
        ConstrainAxis = true,
        AxisRange = new TransformerUtils.FloatRange { Min = min, Max = max },
    };

    void PlaceAtSpawnPoint(Item item, Vector3 facing)
    {
        if (facing.sqrMagnitude < 1e-4f)
            facing = Vector3.forward;

        var surfaceY = FloorY;
        item.Body.detectCollisions = false;
        if (Physics.Raycast(item.SpawnPoint + Vector3.up * 0.05f, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore))
            surfaceY = hit.point.y;
        item.Body.detectCollisions = true;

        var baseY = Mathf.Max(item.SpawnPoint.y, surfaceY);
        var position = new Vector3(item.SpawnPoint.x, baseY + item.Placement.Size.y * 0.5f + 0.02f, item.SpawnPoint.z);
        RoomUtils.Stop(item.Body);
        RoomUtils.SetPose(item.Body, position, Quaternion.LookRotation(facing.normalized, Vector3.up));
    }

    static Vector3 MeasureRenderers(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return Vector3.one;

        var root = go.transform;
        var min = Vector3.positiveInfinity;
        var max = Vector3.negativeInfinity;
        foreach (var renderer in renderers)
        {
            var bounds = renderer.localBounds;
            for (var corner = 0; corner < 8; corner++)
            {
                var sign = new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
                var local = bounds.center + Vector3.Scale(bounds.extents, sign);
                var point = root.InverseTransformPoint(renderer.transform.TransformPoint(local));
                min = Vector3.Min(min, point);
                max = Vector3.Max(max, point);
            }
        }
        return Vector3.Scale(max - min, root.localScale);
    }
}
