using System;
using System.Collections.Generic;
using Oculus.Interaction;
using Oculus.Interaction.Input;
using Oculus.Interaction.Surfaces;
using TMPro;
using UnityEngine;

public class HandMenu : MonoBehaviour
{
    const float k_ShowDot = 0.55f;
    const float k_HideDot = 0.35f;
    const float k_HideDelayTurned = 0.1f;
    const float k_HideDelayLost = 0.5f;
    const float k_HandSearchInterval = 2f;
    const float k_AbovePalm = 0.05f;
    const float k_ColumnWidth = 0.14f;
    const float k_ButtonHeight = 0.036f;
    const float k_ButtonDepth = 0.01f;
    const float k_Gap = 0.006f;
    const float k_TitleHeight = 0.03f;
    const float k_StatusHeight = 0.025f;
    const float k_LeftColumnX = -(k_ColumnWidth + k_Gap) * 0.5f;
    const float k_RightColumnX = (k_ColumnWidth + k_Gap) * 0.5f;
    const int k_Rows = 7;
    const int k_SwatchesPerRow = 3;
    const float k_PressCooldown = 0.4f;
    const float k_FreezeDepth = 0.06f;
    const float k_FreezeMargin = 0.02f;
    const float k_MaxFreezeDrift = 0.12f;
    const float k_FollowSpeed = 25f;
    const float k_HintDistance = 1.2f;

    const string k_WaitingText = "Esperando a la habitación...";
    const string k_NoSelectionText = "Coge un objeto primero";

    static readonly Color s_PanelColor = new Color(0.08f, 0.1f, 0.14f, 1f);
    static readonly Color s_ButtonColor = new Color(0.2f, 0.45f, 0.7f, 1f);
    static readonly Color s_ActionColor = new Color(0.25f, 0.35f, 0.5f, 1f);
    static readonly Color s_DangerColor = new Color(0.6f, 0.22f, 0.22f, 1f);
    static readonly Color s_DisabledColor = new Color(0.22f, 0.24f, 0.27f, 1f);
    static readonly Color s_ButtonHoverColor = new Color(0.3f, 0.6f, 0.9f, 1f);
    static readonly Color s_ButtonPressedColor = new Color(0.35f, 0.85f, 1f, 1f);
    static readonly Color s_ObjectTitleColor = new Color(0.55f, 0.9f, 1f);
    static readonly Color s_StatusColor = new Color(0.75f, 0.85f, 0.95f);

    class Button
    {
        public Renderer Face;
        public TextMeshPro Label;
        public PokeInteractable Poke;
        public Material Normal;
        public bool KeepColorOnHover;
        public bool NeedsSelection;
        public Action OnPress;
    }

    readonly List<Button> m_Buttons = new List<Button>();
    Transform m_Panel;
    float m_PanelHeight;
    float m_PanelWidth;
    TextMeshPro m_Status;
    TextMeshPro m_ObjectTitle;
    Button m_FinishButton;
    Button m_OcclusionButton;
    Material m_HoverMaterial;
    Material m_PressedMaterial;
    Material m_DisabledMaterial;
    AudioSource m_Click;
    TextMeshPro m_Hint;
    bool m_HintDone;

    Hand[] m_Hands = new Hand[0];
    float m_NextHandSearch;
    bool m_Open;
    bool m_JustOpened;
    float m_LastPalmUp;
    float m_LastPress = -10f;

    static RoomFurniture Furniture => RoomFurniture.Instance;
    static bool HasSelection => Furniture != null && Furniture.SelectedName != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (FindAnyObjectByType<HandMenu>() == null)
            new GameObject("RA Room Hand Menu").AddComponent<HandMenu>();
    }

    void Start()
    {
        BuildPanel();
        m_Panel.gameObject.SetActive(false);
        BuildHint();

        var pokers = FindObjectsByType<PokeInteractor>(FindObjectsInactive.Include);
        if (pokers.Length == 0)
            Debug.LogWarning("[RA Room] Menú: no hay ningún PokeInteractor en la escena; los botones no se podrán pulsar. "
                + "Comprueba que está el rig de manos de Meta (Building Block 'Interactions Rig').");
        else
            Debug.Log("[RA Room] Menú: " + pokers.Length + " dedos pueden pulsar los botones.");
    }

    void Update()
    {
        RefreshHands();
        var left = FindHand(Handedness.Left);
        var right = FindHand(Handedness.Right);
        var head = RoomUtils.Head;

        var palmUp = false;
        var tracked = false;
        var palmCenter = Vector3.zero;
        if (left != null && head != null && TryGetPalm(left, out var palmNormal, out palmCenter))
        {
            tracked = true;
            palmUp = Vector3.Dot(palmNormal, Vector3.up) > (m_Open ? k_HideDot : k_ShowDot);
        }
        if (palmUp)
            m_LastPalmUp = Time.unscaledTime;

        var hideDelay = tracked ? k_HideDelayTurned : k_HideDelayLost;
        var open = palmUp || (m_Open && Time.unscaledTime - m_LastPalmUp < hideDelay);
        UpdateHint(head);
        if (open != m_Open)
            SetOpen(open);
        if (!m_Open)
            return;

        RefreshObjectColumn();
        if (palmUp)
            FollowPalm(head, right, palmCenter);
        m_JustOpened = false;
    }

    void SetOpen(bool open)
    {
        m_Open = open;
        m_JustOpened = open;
        m_Panel.gameObject.SetActive(open);
        if (!open)
            return;
        m_HintDone = true;
        SetStatus(Furniture != null && Furniture.Ready ? "Pulsa con el índice" : k_WaitingText);
    }

    void FollowPalm(Transform head, Hand right, Vector3 palmCenter)
    {
        var target = palmCenter + Vector3.up * (k_AbovePalm + m_PanelHeight * 0.5f);
        var aboutToPress = !m_JustOpened && FingerAboutToPress(right)
            && Vector3.Distance(target, m_Panel.position) < k_MaxFreezeDrift;
        if (aboutToPress)
            return;

        var follow = m_JustOpened ? 1f : 1f - Mathf.Exp(-k_FollowSpeed * Time.unscaledDeltaTime);
        var position = Vector3.Lerp(m_Panel.position, target, follow);
        var toPanel = position - head.position;
        if (toPanel.sqrMagnitude > 1e-4f)
            m_Panel.SetPositionAndRotation(position, Quaternion.LookRotation(toPanel.normalized, Vector3.up));
    }

    bool FingerAboutToPress(Hand right)
    {
        if (right == null || !right.GetJointPose(HandJointId.HandIndexTip, out var tip))
            return false;
        var local = m_Panel.InverseTransformPoint(tip.position);
        return Mathf.Abs(local.x) < m_PanelWidth * 0.5f + k_FreezeMargin
            && Mathf.Abs(local.y) < m_PanelHeight * 0.5f + k_FreezeMargin
            && local.z > -k_FreezeDepth && local.z < k_FreezeMargin;
    }

    void BuildHint()
    {
        m_Hint = RoomUtils.CreateLabel("Instrucciones", 0.35f, Color.white, 0.15f, new Color(0f, 0f, 0f, 0.8f));
        m_Hint.transform.SetParent(transform, false);
        m_Hint.text = "<b>RA Room</b>\n"
            + "Gira la <b>palma izquierda hacia arriba</b> para abrir el menú\n"
            + "y pulsa los botones con el <b>índice derecho</b>.\n"
            + "<size=70%>Coge los objetos con la mano · con las dos manos, cambia su tamaño</size>";
        m_Hint.rectTransform.sizeDelta = new Vector2(1.2f, 0.4f);
        m_Hint.gameObject.SetActive(false);
    }

    void UpdateHint(Transform head)
    {
        if (m_Hint == null)
            return;
        var show = !m_HintDone && head != null;
        if (m_Hint.gameObject.activeSelf != show)
            m_Hint.gameObject.SetActive(show);
        if (!show)
            return;

        var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (forward.sqrMagnitude < 1e-4f)
            return;
        var target = head.position + forward.normalized * k_HintDistance + Vector3.down * 0.15f;
        var hint = m_Hint.transform;
        var isFirstFrame = hint.position == Vector3.zero;
        hint.position = isFirstFrame ? target : Vector3.Lerp(hint.position, target, 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
        hint.rotation = Quaternion.LookRotation(hint.position - head.position, Vector3.up);
    }

    void RefreshObjectColumn()
    {
        var selected = Furniture != null ? Furniture.SelectedName : null;
        SetText(m_ObjectTitle, selected ?? "Coge un objeto");
        SetText(m_FinishButton.Label, selected != null ? "Acabado: " + Furniture.SelectedFinishName : "Acabado");

        foreach (var button in m_Buttons)
        {
            if (!button.NeedsSelection || button.Poke.State != InteractableState.Normal)
                continue;
            var material = selected != null ? button.Normal : m_DisabledMaterial;
            if (button.Face.sharedMaterial != material)
                button.Face.sharedMaterial = material;
        }
    }

    static void SetText(TextMeshPro label, string text)
    {
        if (label.text != text)
            label.text = text;
    }

    void OnButtonState(Button button, InteractableStateChangeArgs args)
    {
        button.Face.sharedMaterial = ButtonMaterial(button, args.NewState);
        if (args.NewState != InteractableState.Select || Time.unscaledTime - m_LastPress < k_PressCooldown)
            return;

        m_LastPress = Time.unscaledTime;
        if (m_Click != null)
            m_Click.Play();
        button.OnPress?.Invoke();
    }

    Material ButtonMaterial(Button button, InteractableState state)
    {
        if (state == InteractableState.Select)
            return m_PressedMaterial;
        if (state == InteractableState.Hover && !button.KeepColorOnHover)
            return m_HoverMaterial;
        var enabled = !button.NeedsSelection || HasSelection;
        return enabled ? button.Normal : m_DisabledMaterial;
    }

    void SpawnFromCatalog(int typeIndex)
    {
        var head = RoomUtils.Head;
        if (Furniture == null || !Furniture.Ready || head == null)
        {
            SetStatus(k_WaitingText);
            return;
        }

        var type = RoomFurniture.Catalog[typeIndex];
        var forward = RoomUtils.Flatten(head.forward, Vector3.forward);
        var distance = 0.6f + Mathf.Max(type.Size.x, type.Size.z) * 0.5f;
        var spawnPoint = head.position + forward * distance + Vector3.down * 0.5f;
        var body = Furniture.Spawn(typeIndex, spawnPoint, -forward);
        SetStatus(body != null ? "Añadido: " + type.Name : "No se ha podido crear " + type.Name);
    }

    void SetColor(int paletteIndex)
    {
        var entry = RoomFurniture.Palette[paletteIndex];
        SetStatus(Furniture != null && Furniture.SetSelectedColor(entry.Color) ? "Color: " + entry.Name : k_NoSelectionText);
    }

    void CycleFinish()
    {
        var finish = Furniture != null ? Furniture.CycleSelectedFinish() : null;
        SetStatus(finish != null ? "Acabado: " + finish : k_NoSelectionText);
    }

    void Duplicate()
    {
        var name = Furniture != null ? Furniture.SelectedName : null;
        SetStatus(Furniture != null && Furniture.DuplicateSelected() ? "Duplicado: " + name : k_NoSelectionText);
    }

    void Delete()
    {
        var name = Furniture != null ? Furniture.SelectedName : null;
        SetStatus(Furniture != null && Furniture.DeleteSelected() ? "Borrado: " + name : k_NoSelectionText);
    }

    void ResetAll()
    {
        if (Furniture == null)
            return;
        var hadItems = Furniture.Count > 0;
        Furniture.ResetAll();
        SetStatus(hadItems ? "Decoración reiniciada" : "No hay nada que quitar");
    }

    void ToggleOcclusion()
    {
        var occlusion = OcclusionController.Instance;
        if (occlusion == null)
        {
            SetStatus("Oclusión no disponible");
            return;
        }
        var enabled = occlusion.Toggle();
        m_OcclusionButton.Label.text = OcclusionText();
        if (!enabled)
            SetStatus("Oclusión desactivada");
        else
            SetStatus(occlusion.Ready ? "Oclusión activada" : "Oclusión activada (aún sin malla)");
    }

    static string OcclusionText()
    {
        var occlusion = OcclusionController.Instance;
        return "Oclusión: " + (occlusion == null || occlusion.Enabled ? "Sí" : "No");
    }

    void SetStatus(string text)
    {
        if (m_Status != null)
            m_Status.text = text;
    }

    void RefreshHands()
    {
        if (Time.unscaledTime < m_NextHandSearch)
            return;
        m_Hands = FindObjectsByType<Hand>(FindObjectsInactive.Exclude);
        m_NextHandSearch = Time.unscaledTime + k_HandSearchInterval;
    }

    Hand FindHand(Handedness handedness)
    {
        Hand fallback = null;
        foreach (var hand in m_Hands)
        {
            if (hand == null || hand.Handedness != handedness || !hand.IsTrackedDataValid)
                continue;
            if (hand.IsHighConfidence)
                return hand;
            if (fallback == null)
                fallback = hand;
        }
        return fallback;
    }

    static bool TryGetPalm(Hand hand, out Vector3 normal, out Vector3 center)
    {
        normal = Vector3.zero;
        center = Vector3.zero;
        if (!hand.GetJointPose(HandJointId.HandWristRoot, out var wrist)
            || !hand.GetJointPose(HandJointId.HandIndex1, out var index)
            || !hand.GetJointPose(HandJointId.HandPinky1, out var pinky))
            return false;

        var cross = Vector3.Cross(index.position - wrist.position, pinky.position - wrist.position);
        if (cross.sqrMagnitude < 1e-8f)
            return false;
        normal = (hand.Handedness == Handedness.Right ? -cross : cross).normalized;
        center = (wrist.position + index.position + pinky.position) / 3f;
        return true;
    }

    float RowY(int row)
    {
        var top = m_PanelHeight * 0.5f;
        return top - k_TitleHeight - k_Gap * 0.5f - (k_ButtonHeight + k_Gap) * row - k_ButtonHeight * 0.5f;
    }

    float TitleY => m_PanelHeight * 0.5f - k_TitleHeight * 0.5f;

    void BuildPanel()
    {
        m_HoverMaterial = CreateMaterial(s_ButtonHoverColor);
        m_PressedMaterial = CreateMaterial(s_ButtonPressedColor);
        m_DisabledMaterial = CreateMaterial(s_DisabledColor);

        m_Panel = new GameObject("Menú de la palma").transform;
        m_Panel.SetParent(transform, false);
        m_Click = RoomUtils.AddSound(m_Panel.gameObject, CreateClickClip(), 0.5f);

        m_PanelHeight = k_TitleHeight + k_Rows * (k_ButtonHeight + k_Gap) + k_StatusHeight + k_Gap;
        m_PanelWidth = 2f * k_ColumnWidth + 3f * k_Gap;

        var background = CreateBox("Fondo", m_Panel, CreateMaterial(s_PanelColor));
        background.localScale = new Vector3(m_PanelWidth, m_PanelHeight, 0.004f);
        background.localPosition = new Vector3(0f, 0f, 0.008f);

        var actionMaterial = CreateMaterial(s_ActionColor);
        BuildCatalogColumn(actionMaterial);
        BuildObjectColumn(actionMaterial);

        m_Status = CreateLabel("Estado", "", new Vector3(0f, -m_PanelHeight * 0.5f + k_StatusHeight * 0.5f, -0.001f), 0.1f, s_StatusColor, m_PanelWidth);
    }

    void BuildCatalogColumn(Material actionMaterial)
    {
        CreateLabel("Título catálogo", "Catálogo", new Vector3(k_LeftColumnX, TitleY, -0.001f), 0.16f, Color.white, k_ColumnWidth);

        var material = CreateMaterial(s_ButtonColor);
        var width = (k_ColumnWidth - k_Gap) * 0.5f;
        var maxItems = (k_Rows - 1) * 2;
        for (var i = 0; i < RoomFurniture.Catalog.Length && i < maxItems; i++)
        {
            var typeIndex = i;
            var x = k_LeftColumnX - k_ColumnWidth * 0.5f + width * 0.5f + (i % 2) * (width + k_Gap);
            AddButton(RoomFurniture.Catalog[i].Name, new Vector3(x, RowY(i / 2), 0f), width, material, () => SpawnFromCatalog(typeIndex), 0.12f);
        }

        m_OcclusionButton = AddButton(OcclusionText(), new Vector3(k_LeftColumnX, RowY(k_Rows - 1), 0f), k_ColumnWidth, actionMaterial, ToggleOcclusion);
    }

    void BuildObjectColumn(Material actionMaterial)
    {
        m_ObjectTitle = CreateLabel("Título objeto", "", new Vector3(k_RightColumnX, TitleY, -0.001f), 0.16f, s_ObjectTitleColor, k_ColumnWidth);

        var swatchWidth = (k_ColumnWidth - (k_SwatchesPerRow - 1) * k_Gap) / k_SwatchesPerRow;
        for (var i = 0; i < RoomFurniture.Palette.Length; i++)
        {
            var paletteIndex = i;
            var column = i % k_SwatchesPerRow;
            var x = k_RightColumnX - k_ColumnWidth * 0.5f + swatchWidth * 0.5f + column * (swatchWidth + k_Gap);
            var swatch = AddButton("", new Vector3(x, RowY(i / k_SwatchesPerRow), 0f), swatchWidth,
                CreateMaterial(RoomFurniture.Palette[i].Color), () => SetColor(paletteIndex));
            swatch.KeepColorOnHover = true;
            swatch.NeedsSelection = true;
        }

        var dangerMaterial = CreateMaterial(s_DangerColor);
        m_FinishButton = AddObjectButton("Acabado", 2, actionMaterial, CycleFinish, true);
        AddObjectButton("Duplicar", 3, actionMaterial, Duplicate, true);
        AddObjectButton("Borrar", 4, dangerMaterial, Delete, true);
        AddObjectButton("Reiniciar todo", 5, dangerMaterial, ResetAll, false);
    }

    Button AddObjectButton(string text, int row, Material material, Action onPress, bool needsSelection)
    {
        var button = AddButton(text, new Vector3(k_RightColumnX, RowY(row), 0f), k_ColumnWidth, material, onPress);
        button.NeedsSelection = needsSelection;
        return button;
    }

    Button AddButton(string text, Vector3 localPosition, float width, Material material, Action onPress, float fontSize = 0.14f)
    {
        var root = CreateBox("Botón " + text, m_Panel, material);
        root.localScale = new Vector3(width, k_ButtonHeight, k_ButtonDepth);
        root.localPosition = localPosition;
        var labelPosition = localPosition + new Vector3(0f, 0f, -k_ButtonDepth * 0.5f - 0.001f);

        var button = new Button
        {
            Face = root.GetComponent<Renderer>(),
            Label = CreateLabel("Texto " + text, text, labelPosition, fontSize, Color.white, width),
            Normal = material,
            OnPress = onPress,
            Poke = CreatePokeSurface(root),
        };
        button.Poke.WhenStateChanged += args => OnButtonState(button, args);
        m_Buttons.Add(button);
        return button;
    }

    static PokeInteractable CreatePokeSurface(Transform buttonRoot)
    {
        var go = new GameObject("Poke");
        go.SetActive(false);
        go.transform.SetParent(buttonRoot, false);
        go.transform.localPosition = new Vector3(0f, 0f, -0.5f);

        var plane = go.AddComponent<PlaneSurface>();
        plane.InjectAllPlaneSurface(PlaneSurface.NormalFacing.Backward, false);
        var clipper = go.AddComponent<BoundsClipper>();
        clipper.Size = Vector3.one;
        var surface = go.AddComponent<ClippedPlaneSurface>();
        surface.InjectAllClippedPlaneSurface(plane, new IBoundsClipper[] { clipper });
        var poke = go.AddComponent<PokeInteractable>();
        poke.InjectAllPokeInteractable(surface);

        go.SetActive(true);
        return poke;
    }

    static Transform CreateBox(string name, Transform parent, Material material)
    {
        var box = RoomUtils.CreateVisual(PrimitiveType.Cube, name, material, false).transform;
        box.SetParent(parent, false);
        return box;
    }

    TextMeshPro CreateLabel(string name, string text, Vector3 localPosition, float fontSize, Color color, float width)
    {
        var go = new GameObject(name);
        go.transform.SetParent(m_Panel, false);
        go.transform.localPosition = localPosition;
        var label = go.AddComponent<TextMeshPro>();
        label.text = text;
        label.fontSize = fontSize;
        label.color = color;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.rectTransform.sizeDelta = new Vector2(width, k_ButtonHeight);
        return label;
    }

    static Material CreateMaterial(Color color) => RoomUtils.CreateUnlitMaterial(color);

    static AudioClip CreateClickClip() =>
        RoomUtils.CreateClip("Clic", RoomUtils.SampleRate * 40 / 1000,
            t => Mathf.Sin(2f * Mathf.PI * 1400f * t) * Mathf.Exp(-t * 120f) * 0.6f);
}
