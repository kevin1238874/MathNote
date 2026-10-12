namespace MathNote.Math;

public readonly record struct Vector3D(double X, double Y, double Z)
{
    public static Vector3D operator +(Vector3D left, Vector3D right) =>
        new(left.X + right.X, left.Y + right.Y, left.Z + right.Z);
    public static Vector3D operator -(Vector3D left, Vector3D right) =>
        new(left.X - right.X, left.Y - right.Y, left.Z - right.Z);
    public static Vector3D operator *(Vector3D value, double scale) =>
        new(value.X * scale, value.Y * scale, value.Z * scale);
    public double Length => System.Math.Sqrt(X * X + Y * Y + Z * Z);
    public Vector3D Normalized => Length <= 1e-15 ? default : this * (1 / Length);
    public static double Dot(Vector3D left, Vector3D right) =>
        left.X * right.X + left.Y * right.Y + left.Z * right.Z;
    public static Vector3D Cross(Vector3D left, Vector3D right) => new(
        left.Y * right.Z - left.Z * right.Y,
        left.Z * right.X - left.X * right.Z,
        left.X * right.Y - left.Y * right.X);
}

public readonly record struct ProjectedPoint(double X, double Y, double Depth);

public static class ThreeDMath
{
    public static ProjectedPoint Project(Vector3D point, double yawDegrees, double pitchDegrees,
        double zoom, double centerX, double centerY, double panX = 0, double panY = 0)
    {
        double yaw = yawDegrees * System.Math.PI / 180;
        double pitch = pitchDegrees * System.Math.PI / 180;
        double cosYaw = System.Math.Cos(yaw), sinYaw = System.Math.Sin(yaw);
        double x1 = point.X * cosYaw - point.Z * sinYaw;
        double z1 = point.X * sinYaw + point.Z * cosYaw;
        double cosPitch = System.Math.Cos(pitch), sinPitch = System.Math.Sin(pitch);
        double y2 = point.Y * cosPitch - z1 * sinPitch;
        double depth = point.Y * sinPitch + z1 * cosPitch;
        return new ProjectedPoint(centerX + panX + x1 * zoom, centerY + panY - y2 * zoom, depth);
    }

    public static Vector3D? IntersectLinePlane(Vector3D linePoint, Vector3D lineDirection,
        Vector3D planePoint, Vector3D planeNormal)
    {
        double denominator = Vector3D.Dot(lineDirection, planeNormal);
        if (System.Math.Abs(denominator) <= 1e-12) return null;
        double parameter = Vector3D.Dot(planePoint - linePoint, planeNormal) / denominator;
        return linePoint + lineDirection * parameter;
    }

    public static double DistancePointPlane(Vector3D point, Vector3D planePoint, Vector3D planeNormal)
    {
        double length = planeNormal.Length;
        if (length <= 1e-15) return double.NaN;
        return System.Math.Abs(Vector3D.Dot(point - planePoint, planeNormal)) / length;
    }
}
