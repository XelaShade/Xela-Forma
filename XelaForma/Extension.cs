using System;
using System.Numerics;

namespace XelaForma;

internal static class Extension
{
    public const float Default = .029f;
    public const float Max = .05f;

    public static float Clamp(float value) =>
        float.IsFinite(value) ? Math.Clamp(value, 0, Max) : 0;

    // Require topological order. Do not assume a race-specific bone index.
    public static bool Select(ReadOnlySpan<short> parents, int spine, Span<bool> mask)
    {
        mask.Clear();
        if (parents.Length != mask.Length || (uint)spine >= (uint)mask.Length) return false;
        for (int i = 0; i < parents.Length; ++i)
        {
            int p = parents[i];
            if (p < -1 || p >= i) return false;
            mask[i] = i == spine || (p >= 0 && mask[p]);
        }
        return true;
    }

    public static Vector3 Offset(Quaternion rotation, float amount)
    {
        if (!(rotation.LengthSquared() is > .95f and < 1.05f)) return Vector3.Zero;
        return Vector3.Transform(Vector3.UnitX * Clamp(amount), Quaternion.Normalize(rotation));
    }
}

// Only undo a previous write if the same pose still contains exactly that value.
internal struct Sample
{
    private Vector3 source, written;
    private bool active;

    public Vector3 Apply(Vector3 current, Vector3 delta)
    {
        if (!active || current != written) source = current;
        active = delta != Vector3.Zero;
        return written = source + delta;
    }
}
