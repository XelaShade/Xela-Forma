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
    public bool Active => active;
    public Vector3 Source => source;
    public Vector3 Offset => written - source;
    public Vector3 Original(Vector3 current) => active && current == written ? source : current;

    public Vector3 PhotoOriginal(Vector3 live) =>
        active && Vector3.DistanceSquared(live, written) < 1e-10f ? source : live;

    public bool TryRestore(Vector3 current, out Vector3 original)
    {
        bool unchanged = active && current == written;
        original = unchanged ? source : current;
        active = false;
        return unchanged;
    }

    public Vector3 Apply(Vector3 current, Vector3 delta) => ApplySource(Original(current), delta);

    public Vector3 TailScale(Vector3 current, bool hide)
    {
        var original = Original(current);
        return ApplySource(original, hide ? original * Rig.Tiny - original : default);
    }

    public Vector3 ApplySource(Vector3 baseline, Vector3 delta)
    {
        source = baseline;
        active = delta != Vector3.Zero;
        return written = source + delta;
    }
}

// Preserve the animation's twist. Undo only rotations still owned by Forma.
internal struct RotationSample
{
    private Quaternion source, written;
    public bool Active { get; private set; }

    public Quaternion Apply(Quaternion live, Quaternion turn, bool photo = false)
    {
        source = Active && (live == written || live == -written ||
            (photo && MathF.Min((live-written).LengthSquared(), (live+written).LengthSquared()) < 1e-10f)) ? source : live;
        Active = turn != Quaternion.Identity && source.LengthSquared() is > .95f and < 1.05f;
        return written = Active ? Quaternion.Normalize(turn * source) : source;
    }
}

[Serializable]
public readonly record struct Lengths(float Torso, float Neck, float Legs, float Tail,
    float TailHeight = 0, float TailDepth = 0, bool HideTail = false, float Curve = 0)
{
    public const float NeckMax = .02f, LegMax = 10, TailMax = 50;
    public const float Travel = .15f;
    internal bool UsesTail => HideTail || Tail != 0 || TailHeight != 0 || TailDepth != 0 || Curve != 0;
    private static float Signed(float x) => float.IsFinite(x) ? Math.Clamp(x, -Travel, Travel) : 0;
    private static float Limit(float x, float max) => float.IsFinite(x) ? Math.Clamp(x, 0, max) : 0;
    public Lengths Safe() => new(Extension.Clamp(Torso), Limit(Neck, NeckMax),
        Limit(Legs, LegMax), Limit(Tail, TailMax), Signed(TailHeight), Signed(TailDepth), HideTail,
        float.IsFinite(Curve) ? Math.Clamp(Curve, -100, 100) : 0);

    // Pelvis local -X is cranial and +Y is posterior on the supported rigs.
    internal Vector3 Placement(Quaternion pelvis)
    {
        if (HideTail) return default;
        if (pelvis.LengthSquared() is > .95f and < 1.05f)
            return Vector3.Transform(new Vector3(-TailHeight,TailDepth,0), Quaternion.Normalize(pelvis));
        return new Vector3(0,TailHeight,-TailDepth);
    }
}

// Resolve names once per skeleton. Each edge receives only its own extra length.
// Parent offsets then propagate once, including to accessory branches.
internal sealed class Chain
{
    private readonly int[] ids;
    public bool Available => ids.Length >= 2;
    public Chain(string[] names, short[] parents, params string[] keys)
    {
        ids = Array.ConvertAll(keys, k => Array.IndexOf(names, k));
        for (int i = 0; i < ids.Length; i++)
            if (ids[i] < 0 || (i > 0 && parents[ids[i]] != ids[i - 1]))
            {
                ids = [];
                return;
            }
    }

    // Read all directions from the same live pose. Mixing restored and live
    // endpoints can kink the chain when a pose tool rewrites just one joint.
    public bool NormalizeSegments(Vector3[] live, Vector3[] points, float[] lengths, bool capture)
    {
        Span<Vector3> edges = stackalloc Vector3[ids.Length - 1];
        for (int i = 0; i < edges.Length; i++)
        {
            var edge = live[ids[i+1]] - live[ids[i]];
            float size = edge.Length();
            if (!float.IsFinite(size) || size < .00001f) return false;
            if (capture) lengths[i] = size;
            edges[i] = edge * (lengths[i] / size);
        }
        for (int i = 0; i < edges.Length; i++)
            points[ids[i+1]] = points[ids[i]] + edges[i];
        return true;
    }

    public Vector3 SpanOf(Vector3[] p) => p[ids[^1]] - p[ids[0]];

    // Smooth neighboring directions before applying a tapered pitch. Rotate
    // the skin frames with the segments so the tail does not shear at the bend.
    public void Bend(Vector3[] p, Vector3[] delta, Quaternion[] turns,
        float strength, float stretch, Quaternion pelvis)
    {
        Span<Vector3> dir = stackalloc Vector3[4];
        Span<float> len = stackalloc float[4];
        for (int i=0; i<4; i++)
        {
            Vector3 edge = p[ids[i+1]] - p[ids[i]];
            len[i] = edge.Length();
            if (!(len[i] is > .00001f and < 5f)) return;
            dir[i] = edge / len[i];
        }
        Vector3 axis = pelvis.LengthSquared() is > .95f and < 1.05f
            ? Vector3.Transform(Vector3.UnitZ, Quaternion.Normalize(pelvis)) : Vector3.UnitX;
        ReadOnlySpan<float> pitch = [28f, 23f, 12f, 3f];
        for (int i=0; i<4; i++)
        {
            Vector3 adjacent = (dir[Math.Max(0,i-1)] + dir[Math.Min(3,i+1)]) * .5f;
            var smooth = Vector3.Normalize(Vector3.Lerp(dir[i], adjacent, .46f*MathF.Abs(strength)));
            var bend = Quaternion.CreateFromAxisAngle(axis, strength*pitch[i]*(MathF.PI/180));
            var target = Vector3.Transform(smooth, bend);
            var turn = Quaternion.Normalize(new Quaternion(Vector3.Cross(dir[i], target),
                1 + Vector3.Dot(dir[i], target)));
            turns[ids[i]] = turn;
            delta[ids[i+1]] += (target - dir[i]) * (len[i] * stretch);
        }
        turns[ids[4]] = turns[ids[3]];
    }

    public void Stretch(Vector3[] p, Vector3[] offsets, float fraction)
    {
        for (int i = 1; i < ids.Length; i++)
            offsets[ids[i]] += (p[ids[i]] - p[ids[i-1]]) * fraction;
    }
}

internal sealed class Rig
{
    private readonly short[] parent;
    private readonly int hipsRoot;
    private readonly int[] handJoints;
    private readonly Chain neck, left, right, tail;
    private readonly float[] tailLengths = new float[4];
    private bool tailLocked, legsLocked;
    private readonly float[] leftRest = new float[3], rightRest = new float[3];
    public readonly int Spine, Pelvis, TailRoot;
    public readonly bool[] TailBranch;
    public bool Hidden, Curved;
    public readonly Quaternion[] Turns;
    public const float Tiny = .001f;
    public readonly Vector3[] Points, Delta;
    public bool HasLegs => hipsRoot >= 0 && left.Available && right.Available;
    public bool HasTail => tail.Available;
    public bool HasNeck => neck.Available;

    public Rig(string[] names, short[] parents)
    {
        parent = parents;
        // Only the wrist and finger chains. Exclude weapon and prop attachments.
        var joints = new System.Collections.Generic.List<int>();
        for (int i = 0; i < names.Length; ++i)
        {
            string name = names[i];
            if (parents[i] < 0 || parents[i] >= i) continue;
            if (name is "j_te_l" or "j_te_r" ||
                (joints.Contains(parents[i]) && IsFinger(name))) joints.Add(i);
        }
        handJoints = joints.ToArray();
        Spine = Array.IndexOf(names, "j_sebo_b");
        hipsRoot = Array.IndexOf(names, "n_hara");
        neck = new(names, parent, "j_kubi", "j_kao");
        left = new(names, parent, "j_asi_a_l", "j_asi_b_l", "j_asi_c_l", "j_asi_d_l");
        right = new(names, parent, "j_asi_a_r", "j_asi_b_r", "j_asi_c_r", "j_asi_d_r");
        tail = new(names, parent, "n_sippo_a", "n_sippo_b", "n_sippo_c", "n_sippo_d", "n_sippo_e");
        Pelvis = Array.IndexOf(names, "j_kosi");
        TailRoot = Array.IndexOf(names, "n_sippo_a");
        TailBranch = new bool[names.Length];
        if (HasTail) Extension.Select(parent, TailRoot, TailBranch);
        Turns = new Quaternion[names.Length];
        Points = new Vector3[names.Length];
        Delta = new Vector3[names.Length];
    }

    private static bool IsFinger(string name)
    {
        if (name.StartsWith("iv_", StringComparison.Ordinal)) name = name[3..];
        else if (name.StartsWith("j_", StringComparison.Ordinal)) name = name[2..];
        else return false;
        return name.Split('_')[0] is "oya" or "hito" or "naka" or "kusu" or "ko";
    }

    // A pose editor can rewrite just some already-translated joints. For each
    // changed joint, compare both possible coordinate spaces against the last
    // unextended segment length. Preserve manual rotations and fresh animation.
    public void PreparePhotoHands(Sample[] history)
    {
        foreach (int i in handJoints)
        {
            int p = parent[i];
            if (!history[i].Active || !history[p].Active || Points[i] == history[i].Source) continue;
            float length = Vector3.Distance(history[i].Source, history[p].Source);
            var candidate = Points[i] - history[i].Offset;
            float rawError = MathF.Abs(Vector3.Distance(Points[i], Points[p]) - length);
            float correctedError = MathF.Abs(Vector3.Distance(candidate, Points[p]) - length);
            if (correctedError < .002f && correctedError + .000001f < rawError)
                Points[i] = candidate;
        }
    }

    // Delta is scratch space for the untouched model positions until Calculate.
    // Normalize once more when returning the slider to zero, then release it.
    // Reconstruct from live directions and pre-extension lengths. A pose
    // round-trip can rotate or round every joint while retaining our scale.
    public bool PreparePhotoLegs(float percent)
    {
        if (!HasLegs || (!legsLocked && percent == 0)) return false;
        if (!left.NormalizeSegments(Delta, Points, leftRest, !legsLocked) ||
            !right.NormalizeSegments(Delta, Points, rightRest, !legsLocked)) return false;
        legsLocked = percent > 0;
        return true;
    }

    public bool PreparePhotoTail(float percent)
    {
        if (!HasTail || (!tailLocked && percent == 0)) return false;
        if (!tail.NormalizeSegments(Delta, Points, tailLengths, !tailLocked)) return false;
        tailLocked = percent > 0;
        return true;
    }

    public void Calculate(Lengths values, Vector3 inherited, Vector3 torso, bool body, Quaternion pelvis = default)
    {
        Array.Clear(Delta);
        if (body)
        {
            Delta[Spine] = torso;
            if (HasNeck && values.Neck > 0 && neck.SpanOf(Points).Length() is > .0001f and < 1f)
                neck.Stretch(Points, Delta, values.Neck / neck.SpanOf(Points).Length());
            if (HasLegs && values.Legs > 0)
            {
                float scale = values.Legs / 100;
                float drop = MathF.Max(-left.SpanOf(Points).Y, -right.SpanOf(Points).Y);
                if (float.IsFinite(drop) && drop < 3)
                {
                    Delta[hipsRoot] += Vector3.UnitY * (scale * MathF.Max(0, drop));
                    left.Stretch(Points, Delta, scale);
                    right.Stretch(Points, Delta, scale);
                }
            }
        }
        if (Curved) Array.Clear(Turns);
        Hidden = HasTail && values.HideTail;
        Curved = HasTail && !Hidden && values.Curve != 0;
        if (HasTail && !Hidden)
        {
            Delta[TailRoot] += values.Placement(pelvis);
            if (values.Tail > 0) tail.Stretch(Points, Delta, values.Tail / 100);
            if (Curved) tail.Bend(Points, Delta, Turns, values.Curve / 100, 1 + values.Tail / 100, pelvis);
        }
        for (int i = 0; i < parent.Length; i++)
        {
            int p = parent[i];
            Delta[i] += p < 0 ? inherited : Delta[p];
            if (!Curved || !TailBranch[i] || Turns[i] != default || p < 0 || Turns[p] == default) continue;
            Turns[i] = Turns[p];
            var edge = Points[i] - Points[p];
            Delta[i] += Vector3.Transform(edge, Turns[i]) - edge;
        }
        if (!Hidden) return;
        // Model-space scales alone leave joints spread along the tail.
        // Fold the branch into the pelvis without changing the parent or deleting bones.
        Vector3 anchor = Points[TailRoot] + Delta[TailRoot];
        if (Pelvis >= 0 && parent[TailRoot] == Pelvis)
            anchor = Vector3.Lerp(anchor, Points[Pelvis] + Delta[Pelvis], .55f);
        for (int i = TailRoot; i < parent.Length; ++i)
            if (TailBranch[i])
                Delta[i] = anchor - Points[i] + (Points[i] - Points[TailRoot]) * Tiny;
    }
}

internal static class PhotoPolicy
{
    public static bool Match(int slot, int expected, string local, string copy) =>
        slot == expected && !string.IsNullOrWhiteSpace(local) &&
        string.Equals(local, copy, StringComparison.Ordinal);
}
