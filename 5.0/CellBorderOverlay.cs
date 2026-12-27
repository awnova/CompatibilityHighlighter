using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CompatibilityHighlighter
{
    internal sealed class CellBorderOverlay : MonoBehaviour
    {
        private const float SurplusPixel = 1f;

        private static CellBorderOverlay _instance;

        private static readonly Il2CppStructArray<Vector3> WorldCorners = new Il2CppStructArray<Vector3>(4);

        private readonly Dictionary<RectTransform, List<RectTransform>> _groups =
            new Dictionary<RectTransform, List<RectTransform>>();
        private readonly List<CellBorderMesh> _active = new List<CellBorderMesh>();
        private readonly List<CellBorderMesh> _pool = new List<CellBorderMesh>();
        private readonly List<Rect> _scratch = new List<Rect>();
        private RectTransform _poolRoot;

        internal static bool HasInstance => _instance != null;

        private void Awake()
        {
            _instance = this;
        }

        internal static void Clear()
        {
            try
            {
                _instance?.ClearInternal();
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[Border] Clear failed: {e}");
            }
        }

        internal static void Rebuild(List<RectTransform> cells, Color color)
        {
            try
            {
                if (_instance == null)
                {
                    Plugin.LOG?.LogDebug($"[Border] Rebuild skipped: overlay instance is null (cells={cells?.Count ?? 0})");
                    return;
                }

                _instance.RebuildInternal(cells, color);
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogError($"Failed to rebuild border overlay: {e}");
            }
        }

        private void RebuildInternal(List<RectTransform> cells, Color color)
        {
            try
            {
                ClearInternal();

                if (cells == null || cells.Count == 0)
                {
                    Plugin.LOG?.LogDebug("[Border] Rebuild skipped: no cells");
                    return;
                }

                color.a = 1f;

                _groups.Clear();
                foreach (var cell in cells)
                {
                    try
                    {
                        if (cell == null)
                        {
                            continue;
                        }

                        if (cell.parent is RectTransform container)
                        {
                            if (!_groups.TryGetValue(container, out var group))
                            {
                                group = new List<RectTransform>();
                                _groups[container] = group;
                            }

                            group.Add(cell);
                        }
                    }
                    catch (Exception e)
                    {
                        Plugin.LOG?.LogDebug($"[Border] Skipping invalid cell: {e}");
                    }
                }

                foreach (var pair in _groups)
                {
                    try
                    {
                        if (pair.Key == null)
                        {
                            continue;
                        }

                        var mesh = Rent(pair.Key);
                        if (mesh == null || mesh.rectTransform == null)
                        {
                            continue;
                        }

                        _scratch.Clear();
                        foreach (var cell in pair.Value)
                        {
                            try
                            {
                                if (cell == null)
                                {
                                    continue;
                                }

                                var rect = ToLocalRect(cell, mesh.rectTransform);
                                if (rect.width > 0f && rect.height > 0f)
                                {
                                    _scratch.Add(rect);
                                }
                            }
                            catch (Exception e)
                            {
                                Plugin.LOG?.LogDebug($"[Border] Skipping cell rect: {e}");
                            }
                        }

                        if (_scratch.Count == 0)
                        {
                            ReleaseMesh(mesh);
                            continue;
                        }

                        mesh.SetCells(_scratch, color);
                        _active.Add(mesh);
                    }
                    catch (Exception e)
                    {
                        Plugin.LOG?.LogDebug($"[Border] Group rebuild failed: {e}");
                    }
                }

                Plugin.LOG?.LogDebug($"[Border] Rebuild: cells={cells.Count}, groups={_groups.Count}, activeMeshes={_active.Count}, pool={_pool.Count}");
            }
            finally
            {
                _groups.Clear();
            }
        }

        private static Rect ToLocalRect(RectTransform cell, RectTransform space)
        {
            try
            {
                if (cell == null || space == null)
                {
                    return default;
                }

                cell.GetWorldCorners(WorldCorners);
                var min = space.InverseTransformPoint(WorldCorners[0]);
                var max = space.InverseTransformPoint(WorldCorners[2]);

                return Rect.MinMaxRect(min.x, min.y + SurplusPixel, max.x - SurplusPixel, max.y);
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[Border] ToLocalRect failed: {e}");
                return default;
            }
        }

        private void ClearInternal()
        {
            foreach (var mesh in _active)
            {
                ReleaseMesh(mesh);
            }

            _active.Clear();
        }

        private void ReleaseMesh(CellBorderMesh mesh)
        {
            try
            {
                if (mesh == null)
                {
                    return;
                }

                var go = mesh.gameObject;
                if (go != null)
                {
                    go.SetActive(false);
                }

                var rect = mesh.rectTransform;
                if (rect != null && _poolRoot != null)
                {
                    rect.SetParent(_poolRoot, false);
                }

                _pool.Add(mesh);
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[Border] Releasing mesh failed: {e}");
            }
        }

        private CellBorderMesh Rent(RectTransform container)
        {
            if (container == null)
            {
                return null;
            }

            CellBorderMesh mesh = null;
            while (_pool.Count > 0)
            {
                int last = _pool.Count - 1;
                mesh = _pool[last];
                _pool.RemoveAt(last);
                if (mesh != null && mesh.rectTransform != null)
                {
                    break;
                }

                if (mesh != null)
                {
                    try
                    {
                        Object.Destroy(mesh.gameObject);
                    }
                    catch (Exception e)
                    {
                        Plugin.LOG?.LogDebug($"[Border] Destroying stale pooled mesh failed: {e}");
                    }
                }

                mesh = null;
            }

            if (mesh == null)
            {
                mesh = CreateMesh();
            }

            if (mesh == null || mesh.rectTransform == null)
            {
                return null;
            }

            try
            {
                var rect = mesh.rectTransform;
                rect.SetParent(container, false);
                rect.SetAsLastSibling();
                rect.localPosition = Vector3.zero;
                rect.localRotation = Quaternion.identity;
                rect.localScale = Vector3.one;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;

                var containerGo = container.gameObject;
                if (containerGo != null)
                {
                    mesh.gameObject.layer = containerGo.layer;
                }

                mesh.gameObject.SetActive(true);
                return mesh;
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[Border] Renting mesh failed: {e}");
                ReleaseMesh(mesh);
                return null;
            }
        }

        private CellBorderMesh CreateMesh()
        {
            try
            {
                EnsurePoolRoot();
                if (_poolRoot == null)
                {
                    return null;
                }

                var go = new GameObject("CompatibilityHighlighterBorder",
                    new Il2CppSystem.Type[] { Il2CppType.Of<RectTransform>() });
                go.transform.SetParent(_poolRoot, false);
                go.SetActive(false);

                var mesh = go.AddComponent<CellBorderMesh>();
                if (mesh == null)
                {
                    Object.Destroy(go);
                    return null;
                }

                return mesh;
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[Border] Creating mesh failed: {e}");
                return null;
            }
        }

        private void EnsurePoolRoot()
        {
            if (_poolRoot != null)
            {
                return;
            }

            try
            {
                var root = new GameObject("CompatibilityHighlighterBorderPool",
                    new Il2CppSystem.Type[] { Il2CppType.Of<RectTransform>() });
                root.transform.SetParent(transform, false);
                root.SetActive(false);
                _poolRoot = root.GetComponent<RectTransform>();
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[Border] Creating pool root failed: {e}");
            }
        }

        private void OnDestroy()
        {
            try
            {
                ClearInternal();

                foreach (var mesh in _pool)
                {
                    try
                    {
                        if (mesh != null)
                        {
                            Object.Destroy(mesh.gameObject);
                        }
                    }
                    catch (Exception e)
                    {
                        Plugin.LOG?.LogDebug($"[Border] Destroying pooled mesh failed: {e}");
                    }
                }

                _pool.Clear();

                if (_poolRoot != null)
                {
                    Object.Destroy(_poolRoot.gameObject);
                    _poolRoot = null;
                }
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[Border] OnDestroy failed: {e}");
            }
            finally
            {
                if (_instance == this)
                {
                    _instance = null;
                }
            }
        }
    }

    internal sealed class CellBorderMesh : MaskableGraphic
    {
        private const float Thickness = 1f;

        private const float Epsilon = 0.5f;

        private readonly List<Rect> _cells = new List<Rect>();
        private readonly List<Vector2> _covered = new List<Vector2>();
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Color32> _colors = new List<Color32>();
        private readonly List<int> _indices = new List<int>();
        private Mesh _mesh;
        private Color32 _vertexColor;
        private bool _loggedGeometryError;

        public override void Awake()
        {
            try
            {
                base.Awake();
                raycastTarget = false;
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[Border] Mesh Awake failed: {e}");
            }
        }

        internal void SetCells(List<Rect> cells, Color stroke)
        {
            try
            {
                _cells.Clear();
                if (cells != null)
                {
                    _cells.AddRange(cells);
                }

                color = stroke;
                SetVerticesDirty();
                Plugin.LOG?.LogDebug($"[Border] Mesh '{name}' set: cells={_cells.Count}, color={stroke}, active={gameObject.activeInHierarchy}");
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[Border] SetCells failed: {e}");
            }
        }

        public override void UpdateGeometry()
        {
            try
            {
                if (canvasRenderer == null)
                {
                    return;
                }

                var mesh = EnsureMesh();
                if (mesh == null)
                {
                    return;
                }

                var rectTransform = this.rectTransform;
                if (rectTransform == null || rectTransform.rect.width < 0f || rectTransform.rect.height < 0f)
                {
                    mesh.Clear();
                    canvasRenderer.SetMesh(mesh);
                    return;
                }

                _vertices.Clear();
                _colors.Clear();
                _indices.Clear();
                _vertexColor = color;

                for (int i = 0; i < _cells.Count; i++)
                {
                    var cell = _cells[i];

                    EmitEdge(i, cell, Edge.Top);
                    EmitEdge(i, cell, Edge.Bottom);
                    EmitEdge(i, cell, Edge.Left);
                    EmitEdge(i, cell, Edge.Right);
                }

                if (_vertices.Count == 0 || _indices.Count == 0)
                {
                    mesh.Clear();
                    canvasRenderer.SetMesh(mesh);
                    return;
                }

                var vertices = new Il2CppStructArray<Vector3>(_vertices.Count);
                var colors = new Il2CppStructArray<Color32>(_colors.Count);
                var indices = new Il2CppStructArray<int>(_indices.Count);

                for (int i = 0; i < _vertices.Count; i++)
                {
                    vertices[i] = _vertices[i];
                    colors[i] = _colors[i];
                }

                for (int i = 0; i < _indices.Count; i++)
                {
                    indices[i] = _indices[i];
                }

                mesh.Clear();
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetTriangles(indices, 0, true);
                canvasRenderer.SetMesh(mesh);
            }
            catch (Exception e)
            {
                if (!_loggedGeometryError)
                {
                    _loggedGeometryError = true;
                    Plugin.LOG?.LogDebug($"[Border] Mesh geometry failed: {e}");
                }

                try
                {
                    canvasRenderer?.Clear();
                }
                catch (Exception ignored)
                {
                    _ = ignored;
                }
            }
        }

        private Mesh EnsureMesh()
        {
            if (_mesh == null)
            {
                _mesh = new Mesh();
                try
                {
                    _mesh.name = "CompatibilityHighlighterBorderMesh";
                }
                catch (Exception e)
                {
                    Plugin.LOG?.LogDebug($"[Border] Naming mesh failed: {e}");
                }
            }

            return _mesh;
        }

        public override void OnDestroy()
        {
            try
            {
                base.OnDestroy();
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[Border] Base OnDestroy failed: {e}");
            }

            try
            {
                if (_mesh != null)
                {
                    Destroy(_mesh);
                    _mesh = null;
                }
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[Border] Destroying mesh failed: {e}");
            }
        }

        private enum Edge { Top, Bottom, Left, Right }

        private void EmitEdge(int index, Rect cell, Edge edge)
        {
            bool horizontal = edge == Edge.Top || edge == Edge.Bottom;
            float from = horizontal ? cell.xMin : cell.yMin;
            float to = horizontal ? cell.xMax : cell.yMax;

            if (edge == Edge.Top || edge == Edge.Left)
            {
                EmitSegment(cell, edge, from, to);
                return;
            }

            _covered.Clear();
            for (int j = 0; j < _cells.Count; j++)
            {
                if (j == index)
                {
                    continue;
                }

                var other = _cells[j];
                if (!Touches(cell, other, edge))
                {
                    continue;
                }

                float overlapFrom = Mathf.Max(from, horizontal ? other.xMin : other.yMin);
                float overlapTo = Mathf.Min(to, horizontal ? other.xMax : other.yMax);
                if (overlapTo - overlapFrom > Epsilon)
                {
                    _covered.Add(new Vector2(overlapFrom, overlapTo));
                }
            }

            _covered.Sort((a, b) => a.x.CompareTo(b.x));

            float cursor = from;
            for (int c = 0; c < _covered.Count; c++)
            {
                var span = _covered[c];
                if (span.x - cursor > Epsilon)
                {
                    EmitSegment(cell, edge, cursor, span.x);
                }

                cursor = Mathf.Max(cursor, span.y);
            }

            if (to - cursor > Epsilon)
            {
                EmitSegment(cell, edge, cursor, to);
            }
        }

        private static bool Touches(Rect cell, Rect other, Edge edge)
        {
            switch (edge)
            {
                case Edge.Top:
                    return Mathf.Abs(other.yMin - cell.yMax) < Epsilon && Overlaps(
                        cell.xMin, cell.xMax, other.xMin, other.xMax);
                case Edge.Bottom:
                    return Mathf.Abs(other.yMax - cell.yMin) < Epsilon && Overlaps(
                        cell.xMin, cell.xMax, other.xMin, other.xMax);
                case Edge.Left:
                    return Mathf.Abs(other.xMax - cell.xMin) < Epsilon && Overlaps(
                        cell.yMin, cell.yMax, other.yMin, other.yMax);
                default:
                    return Mathf.Abs(other.xMin - cell.xMax) < Epsilon && Overlaps(
                        cell.yMin, cell.yMax, other.yMin, other.yMax);
            }
        }

        private static bool Overlaps(float aMin, float aMax, float bMin, float bMax) =>
            Mathf.Min(aMax, bMax) - Mathf.Max(aMin, bMin) > Epsilon;

        private void EmitSegment(Rect cell, Edge edge, float from, float to)
        {
            switch (edge)
            {
                case Edge.Top:
                    AddQuad(from, cell.yMax - Thickness, to, cell.yMax);
                    break;
                case Edge.Bottom:
                    AddQuad(from, cell.yMin, to, cell.yMin + Thickness);
                    break;
                case Edge.Left:
                    AddQuad(cell.xMin, from, cell.xMin + Thickness, to);
                    break;
                default:
                    AddQuad(cell.xMax - Thickness, from, cell.xMax, to);
                    break;
            }
        }

        private void AddQuad(float xMin, float yMin, float xMax, float yMax)
        {
            int start = _vertices.Count;

            _vertices.Add(new Vector3(xMin, yMin));
            _vertices.Add(new Vector3(xMin, yMax));
            _vertices.Add(new Vector3(xMax, yMax));
            _vertices.Add(new Vector3(xMax, yMin));
            _colors.Add(_vertexColor);
            _colors.Add(_vertexColor);
            _colors.Add(_vertexColor);
            _colors.Add(_vertexColor);

            _indices.Add(start);
            _indices.Add(start + 1);
            _indices.Add(start + 2);
            _indices.Add(start + 2);
            _indices.Add(start + 3);
            _indices.Add(start);
        }
    }
}
