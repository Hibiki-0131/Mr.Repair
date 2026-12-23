using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 3Dプレビューを、エディタのウィンドウの中に描く。
/// カメラや描画用のテクスチャは使わず、面を奥から順に塗り重ねる（画家のアルゴリズム）。
/// 面は GL でまとめて描くので、数千枚でも1回の描画で済む。
/// </summary>
public static class RoomPreviewDrawer
{
    private static readonly Color Background = new Color(0.16f, 0.16f, 0.16f);
    private static readonly Color RoomWire = new Color(1f, 1f, 1f, 0.45f);
    private static readonly Color LayerGrid = new Color(0.89f, 0.29f, 0.29f, 0.35f);

    private struct ScreenFace
    {
        public Vector3 A, B, C, D;
        public float Depth;
        public Color Color;
    }

    private static readonly List<ScreenFace> sorted = new List<ScreenFace>();
    private static Material material;
    // GL で色付きの面と線を描くためのマテリアル。半透明に重ねられて、裏面も描くようにする
    private static void ApplyMaterial()
    {
        if (material == null)
        {
            material = new Material(Shader.Find("Hidden/Internal-Colored"))
            {
                hideFlags = HideFlags.HideAndDontSave,
            };
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.SetInt("_Cull", (int)CullMode.Off);
            material.SetInt("_ZWrite", 0);
            material.SetInt("_ZTest", (int)CompareFunction.Always);
        }

        material.SetPass(0);
    }

    public static void Draw(Rect rect, RoomEditData data, RoomPreviewFaces faces, RoomPreviewCamera camera, int layer)
    {
        if (Event.current.type != EventType.Repaint) return;

        GUI.BeginClip(rect);

        var local = new Rect(0, 0, rect.width, rect.height);
        EditorGUI.DrawRect(local, Background);

        // 部屋がちょうど収まる大きさ（どの向きから見ても、はみ出さない）
        float diagonal = new Vector3(data.SizeX, data.SizeY, data.SizeZ).magnitude;
        float scale = Mathf.Min(rect.width, rect.height) * 0.9f / diagonal;
        var center = new Vector3(data.SizeX, data.SizeY, data.SizeZ) * 0.5f;
        var screenCenter = new Vector2(rect.width * 0.5f, rect.height * 0.5f);

        System.Func<Vector3, Vector3> P = p => camera.Project(p, center, screenCenter, scale);

        DrawFaces(faces, camera, P);
        DrawRoomOutline(data, P);
        DrawEditingLayer(data, layer, P);

        GUI.EndClip();
    }

    private static void DrawFaces(RoomPreviewFaces faces, RoomPreviewCamera camera, System.Func<Vector3, Vector3> project)
    {
        sorted.Clear();

        foreach (RoomPreviewFaces.Face f in faces.Faces)
        {
            // 不透明な面は、向こうを向いていたら見えないので描かない
            if (f.Color.a >= 1f && camera.RotateDirection(f.Normal).z >= 0f) continue;

            Vector3 a = project(f.A), b = project(f.B), c = project(f.C), d = project(f.D);
            sorted.Add(new ScreenFace
            {
                A = a, B = b, C = c, D = d,
                Depth = (a.z + b.z + c.z + d.z) * 0.25f,
                Color = f.Color,
            });
        }

        // 奥の面から順に塗る
        sorted.Sort((p, q) => q.Depth.CompareTo(p.Depth));

        ApplyMaterial();
        GL.Begin(GL.TRIANGLES);
        foreach (ScreenFace f in sorted)
        {
            GL.Color(f.Color);
            Vertex(f.A); Vertex(f.B); Vertex(f.C);
            Vertex(f.A); Vertex(f.C); Vertex(f.D);
        }
        GL.End();
    }

    // 部屋全体の外枠
    private static void DrawRoomOutline(RoomEditData data, System.Func<Vector3, Vector3> project)
    {
        float w = data.SizeX, h = data.SizeY, d = data.SizeZ;
        Vector3[] c =
        {
            new Vector3(0, 0, 0), new Vector3(w, 0, 0), new Vector3(w, 0, d), new Vector3(0, 0, d),
            new Vector3(0, h, 0), new Vector3(w, h, 0), new Vector3(w, h, d), new Vector3(0, h, d),
        };
        int[,] edges = { { 0, 1 }, { 1, 2 }, { 2, 3 }, { 3, 0 }, { 4, 5 }, { 5, 6 }, { 6, 7 }, { 7, 4 }, { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 } };

        ApplyMaterial();
        GL.Begin(GL.LINES);
        GL.Color(RoomWire);
        for (int i = 0; i < edges.GetLength(0); i++)
        {
            Vertex(project(c[edges[i, 0]]));
            Vertex(project(c[edges[i, 1]]));
        }
        GL.End();
    }

    // 編集中の層：上の面にマス目、まわりに赤い枠
    private static void DrawEditingLayer(RoomEditData data, int layer, System.Func<Vector3, Vector3> project)
    {
        float w = data.SizeX, d = data.SizeZ;
        float bottom = layer, top = layer + 1;

        ApplyMaterial();
        GL.Begin(GL.LINES);
        GL.Color(LayerGrid);
        for (int x = 0; x <= data.SizeX; x++)
        {
            Vertex(project(new Vector3(x, top, 0)));
            Vertex(project(new Vector3(x, top, d)));
        }
        for (int z = 0; z <= data.SizeZ; z++)
        {
            Vertex(project(new Vector3(0, top, z)));
            Vertex(project(new Vector3(w, top, z)));
        }
        GL.End();

        // 赤い枠は太くしたいので Handles で描く。奥行き（z）は使わないので 0 にする
        System.Func<Vector3, Vector3> flat = p => { Vector3 s = project(p); return new Vector3(s.x, s.y, 0f); };

        Handles.color = RoomPaintColors.EditingLayer;
        foreach (float y in new[] { bottom, top })
        {
            Handles.DrawAAPolyLine(3f,
                flat(new Vector3(0, y, 0)), flat(new Vector3(w, y, 0)),
                flat(new Vector3(w, y, d)), flat(new Vector3(0, y, d)),
                flat(new Vector3(0, y, 0)));
        }
        foreach (Vector2 corner in new[] { new Vector2(0, 0), new Vector2(w, 0), new Vector2(w, d), new Vector2(0, d) })
        {
            Handles.DrawAAPolyLine(3f,
                flat(new Vector3(corner.x, bottom, corner.y)),
                flat(new Vector3(corner.x, top, corner.y)));
        }
        Handles.color = Color.white;
    }

    private static void Vertex(Vector3 screen)
    {
        GL.Vertex3(screen.x, screen.y, 0f);
    }
}
