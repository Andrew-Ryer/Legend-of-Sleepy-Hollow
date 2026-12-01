using System;
using System.Collections.Generic;
using UnityEngine;

/*
 * SplinePath joins cubic Bezier segments end to end. 3n + 1 points make n
 * segments: each segment's last point is the next segment's first point.
 * u = segment index + local t, so u runs from 0 to SegmentCount.
 *
 * The distance table approximates arc length with short chords at equal steps in u.
 * It is built in Awake and rebuilt by anything that needs fresh distances.
 * SamplePoint keeps reading the Transforms, so moving a point updates the curve
 * before the table is rebuilt.
 */

public class SplinePath : MonoBehaviour
{
    public Transform[] points;

    [Min(1)]
    public int samplesPerSegment = 64;

    [Serializable]
    struct DistanceRow
    {
        public float u;
        public float distance;
    }

    [SerializeField] List<DistanceRow> _distanceTable = new();

    public int SegmentCount => points != null && points.Length >= 4 ? (points.Length - 1) / 3 : 0;

    // Total path length is the distance on the table's last row
    public float TotalLength => _distanceTable.Count > 0 ? _distanceTable[_distanceTable.Count - 1].distance : 0f;

    void Awake() => BuildDistanceTable();

    public Vector3 SamplePoint(float u)
    {
        int segment = Math.Min((int)u, SegmentCount - 1);
        float t = u - segment;
        int pointIndex = segment * 3;
        Vector3 p0 = points[pointIndex].position;
        Vector3 p1 = points[pointIndex + 1].position;
        Vector3 p2 = points[pointIndex + 2].position;
        Vector3 p3 = points[pointIndex + 3].position;

        return CubicBezierMath.SamplePoint(p0, p1, p2, p3, t);
    }

    public Vector3 SampleTangent(float u)
    {
        int segment = Math.Min((int)u, SegmentCount - 1);
        float t = u - segment;
        int pointIndex = segment * 3;
        Vector3 p0 = points[pointIndex].position;
        Vector3 p1 = points[pointIndex + 1].position;
        Vector3 p2 = points[pointIndex + 2].position;
        Vector3 p3 = points[pointIndex + 3].position;

        return CubicBezierMath.SampleTangent(p0, p1, p2, p3, t);
    }

    // Walk the path once at equal steps in u and add up the chords
    public void BuildDistanceTable()
    {
        _distanceTable.Clear();

        if (points == null || points.Length < 4 || (points.Length - 1) % 3 != 0)
            return;

        int segmentCount = SegmentCount;
        int samples = Mathf.Max(1, samplesPerSegment);
        int totalSteps = samples * segmentCount;

        Vector3 lastPoint = points[0].position;
        float cumulativeDistance = 0f;
        float du = 1f / samples;

        _distanceTable.Add(new DistanceRow { u = 0f, distance = 0f });

        for (int i = 1; i <= totalSteps; i++)
        {
            // Multiply instead of accumulating so rounding error can't build up
            float u = i * du;
            Vector3 newPoint = SamplePoint(u);

            cumulativeDistance += (newPoint - lastPoint).magnitude;
            lastPoint = newPoint;

            _distanceTable.Add(new DistanceRow { u = u, distance = cumulativeDistance });
        }
    }

    // Binary search for the two rows around the distance, then interpolate u between them
    public float ParameterAtDistance(float distance)
    {
        int lastIndex = _distanceTable.Count - 1;
        if (lastIndex < 0) return 0f;
        if (distance >= _distanceTable[lastIndex].distance) return _distanceTable[lastIndex].u;
        if (distance <= 0f) return _distanceTable[0].u;

        // Find the first row whose distance is >= the requested distance
        int low = 1;
        int high = lastIndex;
        while (low < high)
        {
            int mid = (low + high) >> 1;
            if (_distanceTable[mid].distance >= distance)
                high = mid;
            else
                low = mid + 1;
        }

        DistanceRow previous = _distanceTable[low - 1];
        DistanceRow next = _distanceTable[low];

        float denominator = next.distance - previous.distance;
        if (denominator <= Mathf.Epsilon)
            return next.u;

        float fraction = (distance - previous.distance) / denominator;
        return Mathf.Lerp(previous.u, next.u, fraction);
    }

    void OnDrawGizmos()
    {
        if (points == null || points.Length < 4 || (points.Length - 1) % 3 != 0) return;

        int totalSamples = samplesPerSegment * SegmentCount;
        CurveGizmos.Draw(totalSamples, t => SamplePoint(t * SegmentCount), points);
    }
}
