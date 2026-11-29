using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class RoadMeshGeneratorStarter : MonoBehaviour
{
    public SplinePath splinePath;
    [Min(2)] public int rungs = 10;
    [Min(0f)] public float width = 3f;
    [Min(0f)] public float roadThickness;

    public List<Material> materials = new List<Material>(); // Material slot 0 is the main road. Each slot after 0 creates one more strip on both sides, using that slot's material
    [HideInInspector] public Material material; // material to use in case no material was assigned beforehand
    public List<float> bandWidths = new List<float>(); // List of widths for each band/road

    [Min(0f)] public float outerStripWidth = 5f;

    [Min(0.001f)] public float textureRepeatLength = 2f;
    public bool rebuildEveryFrame;
    public float[] bankAngles;

    // Half-width from the spline center to the outside edge of all strips
    public float TotalHalfWidth => GetBandOuterEdgeOffset(MaterialBandCount - 1);
    public int BandCount => MaterialBandCount;

    MeshFilter _meshFilter;
    MeshRenderer _meshRenderer;
    Mesh _generatedMesh;

    int MaterialBandCount => materials != null && materials.Count > 0 ? materials.Count : 1;

    // Returns the lateral distance from the spline center to a band's outer edge
    public float GetBandOuterEdgeOffset(int bandIndex)
    {
        int lastBand = Mathf.Clamp(bandIndex, 0, MaterialBandCount - 1);
        float edgeOffset = GetBandWidth(0) * 0.5f;
        for (int band = 1; band <= lastBand; band++)
            edgeOffset += GetBandWidth(band);
        return edgeOffset;
    }

    float GetBandWidth(int bandIndex)
    {
        float legacyWidth = bandIndex == 0 ? width : outerStripWidth;
        float value = bandWidths != null && bandIndex < bandWidths.Count ? bandWidths[bandIndex] : legacyWidth;
        return Mathf.Max(0f, value);
    }

    // Returns the bank angle at the same spline parameter used to build the road
    public float GetBankAngleAt(float parameter)
    {
        if (splinePath == null || bankAngles == null || bankAngles.Length == 0)
            return 0f;

        int segment = Mathf.Clamp((int)parameter, 0, splinePath.SegmentCount - 1);
        int nextSegment = Mathf.Min(segment + 1, bankAngles.Length - 1);
        segment = Mathf.Min(segment, bankAngles.Length - 1);
        float t = Mathf.Clamp01(parameter - segment);
        return Mathf.SmoothStep(bankAngles[segment], bankAngles[nextSegment], t);
    }

    // Returns a point on the top of the road at a lateral offset from its center
    public Vector3 GetRoadTopSurfacePosition(float parameter, float lateralOffset)
    {
        if (splinePath == null)
            return Vector3.zero;

        Vector3 center = splinePath.SamplePoint(parameter);
        Vector3 tangent = splinePath.SampleTangent(parameter).normalized;
        float bankAngle = GetBankAngleAt(parameter);

        Vector3 side = Vector3.Cross(Vector3.up, tangent).normalized;
        if (tangent.sqrMagnitude > 0.001f)
            side = Quaternion.AngleAxis(bankAngle, tangent) * side;
        if (side.sqrMagnitude < 0.001f)
            side = Vector3.right;

        center += Vector3.up * Mathf.Abs(Mathf.Sin(bankAngle * Mathf.Deg2Rad) * GetBandWidth(0) * 0.5f);
        center += Vector3.up * Mathf.Max(0f, roadThickness);
        return center + side * lateralOffset;
    }

    void Start()
    {
        if (splinePath == null)
            splinePath = GetComponent<SplinePath>();

        _meshFilter = GetComponent<MeshFilter>();
        if (_meshFilter == null)
            _meshFilter = gameObject.AddComponent<MeshFilter>();

        _meshRenderer = GetComponent<MeshRenderer>();
        if (_meshRenderer == null)
            _meshRenderer = gameObject.AddComponent<MeshRenderer>();

        BuildRoadMesh();
    }

    void Update()
    {
        if (rebuildEveryFrame)
            BuildRoadMesh();
    }

    void BuildRoadMesh()
    {
        if (splinePath == null)
        {
            Debug.LogError("RoadMeshGeneratorStarter needs a SplinePath reference.", this);
            return;
        }

        if (splinePath.points == null || splinePath.points.Length < 4 ||
            (splinePath.points.Length - 1) % 3 != 0)
        {
            Debug.LogError("SplinePath needs 3n + 1 control points before the road can be built.", this);
            return;
        }

        // Control points may have moved since SplinePath last built its lookup table
        splinePath.BuildDistanceTable();

        int rungCount = Mathf.Max(2, rungs);
        int bandCount = MaterialBandCount;
        float thickness = Mathf.Max(0f, roadThickness);
        float halfRoadWidth = GetBandWidth(0) * 0.5f;
        float uvRepeatLength = Mathf.Max(0.001f, textureRepeatLength);
        Array.Resize(ref bankAngles, splinePath.SegmentCount + 1);

        var vertices = new List<Vector3>(bandCount * rungCount * 4);
        var uvs = new List<Vector2>(bandCount * rungCount * 4);
        var trianglesByBand = new List<int>[bandCount];
        var segmentStarts = new int[bandCount][];
        for (int band = 0; band < bandCount; band++)
        {
            trianglesByBand[band] = new List<int>();
            segmentStarts[band] = new int[band == 0 ? 1 : 2];
        }

        // One ribbon section per material: slot 0 is the main road; each later
        // slot adds a same-width strip outside the previous strip on both sides
        for (int band = 0; band < bandCount; band++)
        {
            for (int sideIndex = 0; sideIndex < segmentStarts[band].Length; sideIndex++)
            {
                segmentStarts[band][sideIndex] = vertices.Count;

                float leftOffset;
                float rightOffset;
                if (band == 0)
                {
                    leftOffset = -halfRoadWidth;
                    rightOffset = halfRoadWidth;
                }
                else
                {
                    float innerDistance = GetBandOuterEdgeOffset(band - 1);
                    float outerDistance = innerDistance + GetBandWidth(band);
                    if (sideIndex == 0)
                    {
                        leftOffset = -outerDistance;
                        rightOffset = -innerDistance;
                    }
                    else
                    {
                        leftOffset = innerDistance;
                        rightOffset = outerDistance;
                    }
                }

                for (int rung = 0; rung < rungCount; rung++)
                {
                    float fraction = rung / (float)(rungCount - 1);
                    float distance = splinePath.TotalLength * fraction;
                    float u = splinePath.ParameterAtDistance(distance);
                    Vector3 centerPoint = splinePath.SamplePoint(u);
                    Vector3 tangent = splinePath.SampleTangent(u).normalized;

                    int splineSegment = Mathf.Min((int)u, splinePath.SegmentCount - 1);
                    float t = u - splineSegment;
                    float bankAngle = Mathf.SmoothStep(bankAngles[splineSegment], bankAngles[splineSegment + 1], t);

                    Vector3 right = Vector3.Cross(Vector3.up, tangent).normalized;
                    right = Quaternion.AngleAxis(bankAngle, tangent) * right;
                    centerPoint += Vector3.up * Mathf.Abs(Mathf.Sin(bankAngle * Mathf.Deg2Rad) * halfRoadWidth);

                    Vector3 bottomLeft = centerPoint + right * leftOffset;
                    Vector3 bottomRight = centerPoint + right * rightOffset;
                    Vector3 topLeft = bottomLeft + Vector3.up * thickness;
                    Vector3 topRight = bottomRight + Vector3.up * thickness;

                    vertices.Add(bottomLeft);
                    vertices.Add(bottomRight);
                    vertices.Add(topLeft);
                    vertices.Add(topRight);

                    float v = distance / uvRepeatLength;
                    uvs.Add(new Vector2(0f, v));
                    uvs.Add(new Vector2(1f, v));
                    uvs.Add(new Vector2(0f, v));
                    uvs.Add(new Vector2(1f, v));
                }
            }
        }

        for (int band = 0; band < bandCount; band++)
        {
            List<int> triangles = trianglesByBand[band];
            foreach (int segmentStart in segmentStarts[band])
            {
                for (int rung = 0; rung < rungCount - 1; rung++)
                {
                    int current = segmentStart + rung * 4;
                    int next = current + 4;

                    // Top surface for this material
                    AddQuad(triangles, current + 2, next + 2, current + 3, next + 3);

                    if (thickness > 0f)
                        AddQuad(triangles, current, current + 1, next, next + 1);
                }
            }
        }

        if (thickness > 0f)
        {
            int outerBand = bandCount - 1;
            List<int> outerTriangles = trianglesByBand[outerBand];
            int leftOuterStart = segmentStarts[outerBand][0];
            int rightOuterStart = bandCount == 1 ? leftOuterStart : segmentStarts[outerBand][1];

            // Close the two outer side walls. Internal strip seams stay open so the generated surfaces join cleanly
            for (int rung = 0; rung < rungCount - 1; rung++)
            {
                int leftCurrent = leftOuterStart + rung * 4;
                int leftNext = leftCurrent + 4;
                int rightCurrent = rightOuterStart + rung * 4;
                int rightNext = rightCurrent + 4;
                AddQuad(outerTriangles, leftCurrent, leftNext, leftCurrent + 2, leftNext + 2);
                AddQuad(outerTriangles, rightCurrent + 1, rightCurrent + 3, rightNext + 1, rightNext + 3);
            }

            // End caps span the full width, from the far left edge to the far right
            int firstLeft = leftOuterStart;
            int firstRight = rightOuterStart + 1;
            int lastLeft = leftOuterStart + (rungCount - 1) * 4;
            int lastRight = rightOuterStart + (rungCount - 1) * 4 + 1;
            AddQuad(outerTriangles, firstLeft, firstLeft + 2, firstRight, firstRight + 2);
            AddQuad(outerTriangles, lastLeft, lastRight, lastLeft + 2, lastRight + 2);
        }

        var mesh = new Mesh
        {
            name = "Generated Road Mesh",
            indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16,
            subMeshCount = bandCount
        };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        for (int band = 0; band < bandCount; band++)
            mesh.SetTriangles(trianglesByBand[band], band);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        if (_generatedMesh != null)
            Destroy(_generatedMesh);
        _generatedMesh = mesh;
        _meshFilter.sharedMesh = _generatedMesh;

        Material[] rendererMaterials = GetRendererMaterials(bandCount);
        _meshRenderer.sharedMaterials = rendererMaterials;
    }

    Material[] GetRendererMaterials(int count)
    {
        var result = new Material[count];
        if (materials != null && materials.Count > 0)
        {
            for (int i = 0; i < count; i++)
                result[i] = i < materials.Count ? materials[i] : null;
        }
        else
        {
            result[0] = material;
        }

        return result;
    }

    static void AddQuad(List<int> triangles, int a, int b, int c, int d)
    {
        triangles.Add(a);
        triangles.Add(b);
        triangles.Add(c);
        triangles.Add(b);
        triangles.Add(d);
        triangles.Add(c);
    }
}
