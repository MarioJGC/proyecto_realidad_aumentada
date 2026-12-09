using System.Collections.Generic;
using UnityEngine;

public enum FurnitureShape
{
    Sofa,
    Lamp,
    Picture,
    Shelf,
    Plant,
    Chair,
    Bed,
    Hoop,
    Ball,
    Dartboard,
    Dart,
}

public struct TintedPart
{
    public Renderer Renderer;
    public float Shade;
}

public static class FurnitureModels
{
    public const float BallDiameter = 0.2f;
    public static readonly string[] FinishNames = { "Mate", "Brillante", "Metálico" };

    const float k_RimRadius = 0.17f;
    static readonly float[] s_FinishSmoothness = { 0.15f, 0.75f, 0.55f };
    static readonly float[] s_FinishMetallic = { 0f, 0f, 0.85f };
    static readonly float[] s_Sides = { -1f, 1f };

    static readonly int s_BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int s_ColorId = Shader.PropertyToID("_Color");
    static readonly int s_SmoothnessId = Shader.PropertyToID("_Smoothness");
    static readonly int s_GlossinessId = Shader.PropertyToID("_Glossiness");
    static readonly int s_MetallicId = Shader.PropertyToID("_Metallic");

    static readonly Color s_DarkWood = new Color(0.25f, 0.16f, 0.1f);
    static readonly Color s_Metal = new Color(0.2f, 0.2f, 0.22f);
    static readonly Color s_Steel = new Color(0.8f, 0.8f, 0.82f);
    static readonly Color s_NearBlack = new Color(0.08f, 0.08f, 0.08f);

    static Material s_Material;
    static PhysicsMaterial s_BallPhysics;

    public static Material SharedMaterial
    {
        get
        {
            if (s_Material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                s_Material = new Material(shader != null ? shader : Shader.Find("Standard")) { name = "RA Room Muebles" };
            }
            return s_Material;
        }
    }

    static PhysicsMaterial BallPhysics
    {
        get
        {
            if (s_BallPhysics == null)
            {
                s_BallPhysics = new PhysicsMaterial("Pelota")
                {
                    bounciness = 0.75f,
                    bounceCombine = PhysicsMaterialCombine.Maximum,
                    dynamicFriction = 0.5f,
                    staticFriction = 0.5f,
                };
            }
            return s_BallPhysics;
        }
    }

    public static bool HasOwnColliders(FurnitureShape shape) =>
        shape == FurnitureShape.Hoop || shape == FurnitureShape.Ball || shape == FurnitureShape.Dart;

    public static List<TintedPart> Build(FurnitureShape shape, Transform parent, Vector3 size)
    {
        var model = new Model(parent, size);
        switch (shape)
        {
            case FurnitureShape.Sofa: BuildSofa(model); break;
            case FurnitureShape.Lamp: BuildLamp(model); break;
            case FurnitureShape.Picture: BuildPicture(model); break;
            case FurnitureShape.Shelf: BuildShelf(model); break;
            case FurnitureShape.Plant: BuildPlant(model); break;
            case FurnitureShape.Chair: BuildChair(model); break;
            case FurnitureShape.Bed: BuildBed(model); break;
            case FurnitureShape.Hoop: BuildHoop(model); break;
            case FurnitureShape.Ball: BuildBall(model); break;
            case FurnitureShape.Dartboard: BuildDartboard(model); break;
            case FurnitureShape.Dart: BuildDart(model); break;
        }
        return model.Tinted;
    }

    public static void ApplyLook(List<TintedPart> parts, Color color, int finish)
    {
        finish = Mathf.Clamp(finish, 0, FinishNames.Length - 1);
        var block = new MaterialPropertyBlock();
        foreach (var part in parts)
        {
            if (part.Renderer == null)
                continue;
            var shaded = part.Shade >= 0f ? Color.Lerp(color, Color.white, part.Shade) : Color.Lerp(color, Color.black, -part.Shade);
            part.Renderer.GetPropertyBlock(block);
            SetLook(part.Renderer, block, shaded, finish);
        }
    }

    static void SetLook(Renderer renderer, MaterialPropertyBlock block, Color color, int finish)
    {
        block.SetColor(s_BaseColorId, color);
        block.SetColor(s_ColorId, color);
        block.SetFloat(s_SmoothnessId, s_FinishSmoothness[finish]);
        block.SetFloat(s_GlossinessId, s_FinishSmoothness[finish]);
        block.SetFloat(s_MetallicId, s_FinishMetallic[finish]);
        renderer.SetPropertyBlock(block);
    }

    static void BuildSofa(Model m)
    {
        const float legHeight = 0.1f;
        const float baseHeight = 0.25f;
        const float armWidth = 0.15f;
        const float backDepth = 0.2f;
        var size = m.Size;
        var seatY = m.Bottom + legHeight + baseHeight;

        AddLegs(m, size.x * 0.5f - 0.08f, size.z * 0.5f - 0.08f, 0.06f, legHeight);
        m.Box(Paint.Primary(), new Vector3(0f, m.Bottom + legHeight + baseHeight * 0.5f, 0f), new Vector3(size.x, baseHeight, size.z));

        var backHeight = size.y - legHeight - baseHeight;
        m.Box(Paint.Primary(), new Vector3(0f, seatY + backHeight * 0.5f, -size.z * 0.5f + backDepth * 0.5f), new Vector3(size.x, backHeight, backDepth));

        var armHeight = backHeight * 0.45f;
        foreach (var side in s_Sides)
            m.Box(Paint.Primary(), new Vector3(side * (size.x * 0.5f - armWidth * 0.5f), seatY + armHeight * 0.5f, 0f), new Vector3(armWidth, armHeight, size.z));

        var cushionWidth = (size.x - 2f * armWidth) * 0.5f - 0.01f;
        var cushionDepth = size.z - backDepth - 0.02f;
        foreach (var side in s_Sides)
            m.Box(Paint.Primary(0.25f), new Vector3(side * (cushionWidth * 0.5f + 0.005f), seatY + 0.04f, backDepth * 0.5f), new Vector3(cushionWidth, 0.08f, cushionDepth));
    }

    static void BuildLamp(Model m)
    {
        const float baseHeight = 0.02f;
        var size = m.Size;
        var shadeHeight = size.y * 0.4f;
        var poleHeight = size.y - shadeHeight - baseHeight + 0.02f;

        m.Cylinder(Paint.Solid(s_Metal), new Vector3(0f, m.Bottom + baseHeight * 0.5f, 0f), size.x * 0.8f, baseHeight);
        m.Cylinder(Paint.Solid(s_Metal), new Vector3(0f, m.Bottom + baseHeight + poleHeight * 0.5f, 0f), 0.02f, poleHeight);
        m.Cylinder(Paint.Primary(), new Vector3(0f, m.Top - shadeHeight * 0.6f, 0f), size.x, shadeHeight * 0.8f);
        m.Cylinder(Paint.Primary(), new Vector3(0f, m.Top - shadeHeight * 0.1f, 0f), size.x * 0.8f, shadeHeight * 0.2f);
    }

    static void BuildPicture(Model m)
    {
        const float frame = 0.04f;
        var size = m.Size;
        var width = size.x - 2f * frame;
        var height = size.y - 2f * frame;
        var front = size.z * 0.5f + 0.002f;

        m.Box(Paint.Primary(), Vector3.zero, size);
        m.Box(Paint.Solid(new Color(0.55f, 0.75f, 0.95f)), new Vector3(0f, height * 0.2f, front), new Vector3(width, height * 0.6f, 0.004f));
        m.Box(Paint.Solid(new Color(0.35f, 0.65f, 0.35f)), new Vector3(0f, -height * 0.3f, front), new Vector3(width, height * 0.4f, 0.004f));
        m.Sphere(Paint.Solid(new Color(1f, 0.85f, 0.3f)), new Vector3(width * 0.25f, height * 0.3f, front + 0.002f), new Vector3(height * 0.22f, height * 0.22f, 0.004f));
    }

    static void BuildShelf(Model m)
    {
        const float board = 0.03f;
        var size = m.Size;
        var bracketHeight = size.y - board;

        m.Box(Paint.Primary(), new Vector3(0f, m.Top - board * 0.5f, 0f), new Vector3(size.x, board, size.z));
        foreach (var side in s_Sides)
        {
            var x = side * size.x * 0.35f;
            m.Box(Paint.Solid(s_Metal), new Vector3(x, m.Bottom + bracketHeight * 0.5f, -size.z * 0.5f + 0.01f), new Vector3(0.02f, bracketHeight, 0.02f));
            m.Box(Paint.Solid(s_Metal), new Vector3(x, m.Top - board - 0.01f, 0f), new Vector3(0.02f, 0.02f, size.z * 0.9f));
        }
    }

    static void BuildPlant(Model m)
    {
        var size = m.Size;
        var potHeight = size.y * 0.35f;
        var potDiameter = size.x * 0.7f;
        var leafY = m.Bottom + potHeight;
        var foliage = size.y - potHeight;
        var green = Paint.Solid(new Color(0.3f, 0.65f, 0.3f));
        var darkGreen = Paint.Solid(new Color(0.22f, 0.5f, 0.22f));

        m.Cylinder(Paint.Primary(), new Vector3(0f, m.Bottom + potHeight * 0.5f, 0f), potDiameter, potHeight);
        m.Cylinder(Paint.Solid(new Color(0.3f, 0.2f, 0.12f)), new Vector3(0f, leafY + 0.005f, 0f), potDiameter * 0.9f, 0.01f);
        m.Sphere(green, new Vector3(0f, leafY + foliage * 0.55f, 0f), Vector3.one * size.x * 0.75f);
        m.Sphere(darkGreen, new Vector3(-size.x * 0.22f, leafY + foliage * 0.35f, 0.02f), Vector3.one * size.x * 0.5f);
        m.Sphere(darkGreen, new Vector3(size.x * 0.22f, leafY + foliage * 0.4f, -0.02f), Vector3.one * size.x * 0.5f);
        m.Sphere(green, new Vector3(0.02f, m.Top - size.x * 0.25f, 0f), Vector3.one * size.x * 0.45f);
    }

    static void BuildChair(Model m)
    {
        const float seat = 0.05f;
        const float leg = 0.04f;
        var size = m.Size;
        var seatY = m.Bottom + 0.45f;
        var backZ = -size.z * 0.5f + leg * 0.5f;
        var postHeight = m.Top - seatY - seat;

        AddLegs(m, size.x * 0.5f - leg, size.z * 0.5f - leg, leg, seatY - m.Bottom);
        m.Box(Paint.Primary(), new Vector3(0f, seatY + seat * 0.5f, 0f), new Vector3(size.x, seat, size.z));
        foreach (var side in s_Sides)
            m.Box(Paint.Solid(s_DarkWood), new Vector3(side * (size.x * 0.5f - leg), seatY + seat + postHeight * 0.5f, backZ), new Vector3(leg, postHeight, leg));
        m.Box(Paint.Primary(), new Vector3(0f, m.Top - postHeight * 0.3f, backZ), new Vector3(size.x - 2f * leg, postHeight * 0.5f, 0.03f));
    }

    static void BuildBed(Model m)
    {
        const float legHeight = 0.08f;
        const float frameHeight = 0.22f;
        const float mattressHeight = 0.18f;
        const float headboard = 0.06f;
        var size = m.Size;
        var mattressY = m.Bottom + legHeight + frameHeight;
        var mattressDepth = size.z - headboard - 0.02f;
        var blanketDepth = mattressDepth * 0.6f;

        AddLegs(m, size.x * 0.5f - 0.06f, size.z * 0.5f - 0.06f, 0.06f, legHeight);
        m.Box(Paint.Primary(-0.2f), new Vector3(0f, m.Bottom + legHeight + frameHeight * 0.5f, 0f), new Vector3(size.x, frameHeight, size.z));
        m.Box(Paint.Primary(-0.2f), new Vector3(0f, 0f, -size.z * 0.5f + headboard * 0.5f), new Vector3(size.x, size.y, headboard));
        m.Box(Paint.Solid(new Color(0.95f, 0.95f, 0.92f)), new Vector3(0f, mattressY + mattressHeight * 0.5f, headboard * 0.5f + 0.01f),
            new Vector3(size.x - 0.04f, mattressHeight, mattressDepth));
        m.Box(Paint.Solid(Color.white), new Vector3(0f, mattressY + mattressHeight + 0.05f, -size.z * 0.5f + headboard + 0.22f),
            new Vector3(size.x * 0.7f, 0.1f, 0.3f));
        m.Box(Paint.Primary(0.3f), new Vector3(0f, mattressY + mattressHeight * 0.5f + 0.01f, size.z * 0.5f - blanketDepth * 0.5f),
            new Vector3(size.x - 0.02f, mattressHeight + 0.03f, blanketDepth));
    }

    static void BuildHoop(Model m)
    {
        const float board = 0.02f;
        const float line = 0.015f;
        const float bracket = 0.06f;
        var size = m.Size;
        var boardBottom = m.Bottom + 0.17f;
        var boardHeight = m.Top - boardBottom;
        var boardZ = -size.z * 0.5f + board * 0.5f;
        var boardFront = boardZ + board * 0.5f;

        m.SolidBox(Paint.Solid(new Color(0.95f, 0.95f, 0.95f)), new Vector3(0f, boardBottom + boardHeight * 0.5f, boardZ), new Vector3(size.x, boardHeight, board));

        var paintZ = boardFront + 0.002f;
        var squareWidth = size.x * 0.4f;
        var squareHeight = boardHeight * 0.45f;
        var squareY = boardBottom + 0.04f + squareHeight * 0.5f;
        m.Box(Paint.Primary(), new Vector3(0f, squareY + squareHeight * 0.5f, paintZ), new Vector3(squareWidth, line, 0.003f));
        m.Box(Paint.Primary(), new Vector3(-squareWidth * 0.5f, squareY, paintZ), new Vector3(line, squareHeight, 0.003f));
        m.Box(Paint.Primary(), new Vector3(squareWidth * 0.5f, squareY, paintZ), new Vector3(line, squareHeight, 0.003f));

        var rimY = m.Bottom + 0.2f;
        var rimCenter = new Vector3(0f, rimY, boardFront + bracket + k_RimRadius);
        m.SolidBox(Paint.Solid(s_Metal), new Vector3(0f, rimY, boardFront + bracket * 0.5f), new Vector3(0.08f, 0.02f, bracket));
        AddRim(m, rimCenter);
        AddNet(m, rimCenter, rimY - m.Bottom - 0.02f);
        AddScoreSensor(m.Parent, rimCenter);
    }

    static void AddRim(Model m, Vector3 center)
    {
        const int segments = 16;
        var segmentSize = new Vector3(0.016f, 0.016f, 2f * Mathf.PI * k_RimRadius / segments * 1.08f);
        for (var i = 0; i < segments; i++)
        {
            var angle = 360f * i / segments;
            m.SolidBox(Paint.Primary(), center + PointOnCircle(angle) * k_RimRadius, segmentSize, Quaternion.Euler(0f, angle + 90f, 0f));
        }
    }

    static void AddNet(Model m, Vector3 rimCenter, float netHeight)
    {
        const int cords = 12;
        for (var i = 0; i < cords; i++)
        {
            var direction = PointOnCircle(360f * i / cords);
            var top = rimCenter + direction * k_RimRadius;
            var bottom = rimCenter + direction * (k_RimRadius * 0.65f) + Vector3.down * netHeight;
            var cord = m.Box(Paint.Solid(Color.white), (top + bottom) * 0.5f, new Vector3(0.005f, 0.005f, (top - bottom).magnitude));
            cord.localRotation = Quaternion.LookRotation(top - bottom);
        }
        AddNetRing(m, rimCenter + Vector3.down * netHeight * 0.5f, k_RimRadius * 0.83f);
        AddNetRing(m, rimCenter + Vector3.down * netHeight, k_RimRadius * 0.65f);
    }

    static void AddNetRing(Model m, Vector3 center, float radius)
    {
        const int segments = 12;
        var segmentSize = new Vector3(0.005f, 0.005f, 2f * Mathf.PI * radius / segments * 1.05f);
        for (var i = 0; i < segments; i++)
        {
            var angle = 360f * i / segments;
            m.Box(Paint.Solid(Color.white), center + PointOnCircle(angle) * radius, segmentSize).localRotation = Quaternion.Euler(0f, angle + 90f, 0f);
        }
    }

    static void AddScoreSensor(Transform parent, Vector3 rimCenter)
    {
        var sensor = new GameObject("Detector de canasta");
        sensor.transform.SetParent(parent, false);
        sensor.transform.localPosition = rimCenter + Vector3.down * 0.07f;
        var trigger = sensor.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(k_RimRadius, 0.04f, k_RimRadius);
        sensor.AddComponent<HoopScore>();
    }

    static void BuildBall(Model m)
    {
        var diameter = m.Size.x;
        var seam = diameter * 1.01f;
        m.Sphere(Paint.Primary(), Vector3.zero, Vector3.one * diameter);
        m.Sphere(Paint.Solid(s_NearBlack), Vector3.zero, new Vector3(seam, seam, 0.006f));
        m.Sphere(Paint.Solid(s_NearBlack), Vector3.zero, new Vector3(0.006f, seam, seam));
        m.Sphere(Paint.Solid(s_NearBlack), Vector3.zero, new Vector3(seam, 0.006f, seam));

        var collider = new GameObject("Collider pelota");
        collider.transform.SetParent(m.Parent, false);
        var sphere = collider.AddComponent<SphereCollider>();
        sphere.radius = diameter * 0.5f;
        sphere.sharedMaterial = BallPhysics;
    }

    static void BuildDartboard(Model m)
    {
        var size = m.Size;
        var front = size.z * 0.5f;
        var facingFront = Quaternion.Euler(90f, 0f, 0f);
        var red = new Color(0.8f, 0.15f, 0.12f);
        var green = new Color(0.1f, 0.55f, 0.25f);
        var cream = new Color(0.93f, 0.88f, 0.75f);
        (float Radius, Color Color)[] rings =
        {
            (DartBoard.DoubleOuter, red), (DartBoard.DoubleInner, s_NearBlack), (DartBoard.TripleOuter, green),
            (DartBoard.TripleInner, cream), (DartBoard.OuterBull, green), (DartBoard.Bullseye, red),
        };

        m.Cylinder(Paint.Primary(), Vector3.zero, size.x, size.z).localRotation = facingFront;
        for (var i = 0; i < rings.Length; i++)
            m.Cylinder(Paint.Solid(rings[i].Color), new Vector3(0f, 0f, front + 0.001f * (i + 1)), rings[i].Radius * 2f, 0.001f).localRotation = facingFront;

        var wire = Paint.Solid(new Color(0.75f, 0.75f, 0.78f));
        for (var i = 0; i < 10; i++)
        {
            m.Box(wire, new Vector3(0f, 0f, front + 0.0075f), new Vector3(0.002f, DartBoard.DoubleOuter * 2f, 0.002f))
                .localRotation = Quaternion.Euler(0f, 0f, 9f + 18f * i);
        }
        m.Parent.gameObject.AddComponent<DartBoard>();
    }

    static void BuildDart(Model m)
    {
        var size = m.Size;
        var alongZ = Quaternion.Euler(90f, 0f, 0f);
        var z = size.z * 0.5f;

        void AddSegment(Paint paint, float diameter, float length)
        {
            m.Cylinder(paint, new Vector3(0f, 0f, z - length * 0.5f), diameter, length).localRotation = alongZ;
            z -= length;
        }

        AddSegment(Paint.Solid(s_Steel), 0.003f, size.z * 0.2f);
        AddSegment(Paint.Primary(), 0.012f, size.z * 0.3f);
        AddSegment(Paint.Solid(s_Metal), 0.005f, size.z * 0.25f);

        var flightLength = size.z * 0.25f;
        var flightZ = z - flightLength * 0.5f + 0.01f;
        m.Box(Paint.Primary(0.3f), new Vector3(0f, 0f, flightZ), new Vector3(size.x, 0.002f, flightLength));
        m.Box(Paint.Primary(0.3f), new Vector3(0f, 0f, flightZ), new Vector3(0.002f, size.y, flightLength));
        m.Collider(Vector3.zero, new Vector3(0.012f, 0.012f, size.z), Quaternion.identity);
    }

    static void AddLegs(Model m, float halfSpanX, float halfSpanZ, float thickness, float height)
    {
        foreach (var sideX in s_Sides)
        {
            foreach (var sideZ in s_Sides)
            {
                m.Box(Paint.Solid(s_DarkWood), new Vector3(sideX * halfSpanX, m.Bottom + height * 0.5f, sideZ * halfSpanZ),
                    new Vector3(thickness, height, thickness));
            }
        }
    }

    static Vector3 PointOnCircle(float angleDegrees)
    {
        var radians = angleDegrees * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians));
    }

    readonly struct Paint
    {
        public readonly bool IsPrimary;
        public readonly float Shade;
        public readonly Color Color;

        Paint(bool isPrimary, float shade, Color color)
        {
            IsPrimary = isPrimary;
            Shade = shade;
            Color = color;
        }

        public static Paint Solid(Color color) => new Paint(false, 0f, color);
        public static Paint Primary(float shade = 0f) => new Paint(true, shade, default);
    }

    sealed class Model
    {
        public readonly Transform Parent;
        public readonly Vector3 Size;
        public readonly List<TintedPart> Tinted = new List<TintedPart>();

        public Model(Transform parent, Vector3 size)
        {
            Parent = parent;
            Size = size;
        }

        public float Bottom => -Size.y * 0.5f;
        public float Top => Size.y * 0.5f;

        public Transform Box(Paint paint, Vector3 position, Vector3 size) =>
            Part(PrimitiveType.Cube, paint, position, size);

        public Transform Cylinder(Paint paint, Vector3 position, float diameter, float height) =>
            Part(PrimitiveType.Cylinder, paint, position, new Vector3(diameter, height * 0.5f, diameter));

        public Transform Sphere(Paint paint, Vector3 position, Vector3 size) =>
            Part(PrimitiveType.Sphere, paint, position, size);

        public void SolidBox(Paint paint, Vector3 position, Vector3 size) =>
            SolidBox(paint, position, size, Quaternion.identity);

        public void SolidBox(Paint paint, Vector3 position, Vector3 size, Quaternion rotation)
        {
            Box(paint, position, size).localRotation = rotation;
            Collider(position, size, rotation);
        }

        public void Collider(Vector3 position, Vector3 size, Quaternion rotation)
        {
            var go = new GameObject("Collider");
            go.transform.SetParent(Parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.AddComponent<BoxCollider>().size = size;
        }

        Transform Part(PrimitiveType type, Paint paint, Vector3 position, Vector3 scale)
        {
            var go = RoomUtils.CreateVisual(type, type.ToString(), SharedMaterial, true);
            go.transform.SetParent(Parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;

            var renderer = go.GetComponent<Renderer>();
            if (paint.IsPrimary)
                Tinted.Add(new TintedPart { Renderer = renderer, Shade = paint.Shade });
            else
                SetLook(renderer, new MaterialPropertyBlock(), paint.Color, 0);
            return go.transform;
        }
    }
}
