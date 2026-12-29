using System;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.Havok.Animation.Rig;

namespace XelaForma;

internal unsafe sealed class PoseEditor
{
    private sealed class Part
    {
        public nint Pose, Bones, Buffer, Parents;
        public int Spine;
        public bool[] Selected = [];
        public Sample[] History = [];
    }

    private readonly Part?[] parts = new Part?[32];
    private nint owner;
    public string Status { get; private set; } = "Waiting for a character";

    private Part? Resolve(hkaPose* pose, int slot)
    {
        if (pose == null || pose->Skeleton == null) return null;
        var rig = pose->Skeleton;
        int count = rig->Bones.Length;
        if (count is < 1 or > 4096 || rig->ParentIndices.Length != count ||
            pose->ModelPose.Length != count || pose->ModelPose.Data == null ||
            rig->Bones.Data == null || rig->ParentIndices.Data == null) return null;

        var part = parts[slot];
        if (part == null || part.Pose != (nint)pose || part.Bones != (nint)rig->Bones.Data ||
            part.Buffer != (nint)pose->ModelPose.Data || part.Parents != (nint)rig->ParentIndices.Data ||
            part.History.Length != count)
        {
            part = new Part { Pose = (nint)pose, Bones = (nint)rig->Bones.Data,
                Buffer = (nint)pose->ModelPose.Data, Parents = (nint)rig->ParentIndices.Data,
                Spine = -1, Selected = new bool[count], History = new Sample[count] };
            if (slot == 0)
            {
                for (int i = 0; i < count; ++i)
                    if (rig->Bones.Data[i].Name.String == "j_sebo_b") { part.Spine = i; break; }
                if (!Extension.Select(new ReadOnlySpan<short>(rig->ParentIndices.Data, count),
                    part.Spine, part.Selected)) return null;
            }
            parts[slot] = part;
        }
        return part;
    }

    public void Update(CharacterBase* model, float amount)
    {
        if (model == null || model->GetModelType() != CharacterBase.ModelType.Human ||
            model->Skeleton == null || model->Skeleton->PartialSkeletons == null ||
            model->Skeleton->PartialSkeletonCount is < 1 or > 32)
        {
            Status = "Waiting for a human model";
            return;
        }
        var skeleton = model->Skeleton;
        if (owner != (nint)skeleton)
        {
            Array.Clear(parts);
            owner = (nint)skeleton;
        }

        var list = skeleton->PartialSkeletons;
        var pose = list[0].GetHavokPose(0);
        var body = Resolve(pose, 0);
        if (body == null) { Status = "No supported Spine B hierarchy"; return; }
        pose->SyncModelSpace();
        var q = pose->ModelPose.Data[body.Spine].Rotation;
        var delta = Extension.Offset(new Quaternion(q.X, q.Y, q.Z, q.W), amount);
        // Synchronize attachments before changing their anchor.
        for (int i = 1; i < skeleton->PartialSkeletonCount; ++i)
        {
            int anchor = list[i].ConnectedParentBoneIndex;
            if ((uint)anchor >= (uint)body.Selected.Length || !body.Selected[anchor]) continue;
            var child = list[i].GetHavokPose(0);
            var part = Resolve(child, i);
            if (part == null || child == pose) continue;
            child->SyncModelSpace();
            Apply(child, part, delta, true);
        }
        Apply(pose, body, delta, false);
        Status = amount == 0 ? "Disabled" : delta == Vector3.Zero ? "Invalid rotation" : "Spine B active";
    }

    private static void Apply(hkaPose* pose, Part part, Vector3 delta, bool entire)
    {
        for (int j = 0; j < part.Selected.Length; ++j)
        {
            if (!entire && !part.Selected[j]) continue;
            ref var t = ref pose->ModelPose.Data[j].Translation;
            var v = part.History[j].Apply(new Vector3(t.X, t.Y, t.Z), delta);
            t.X = v.X;
            t.Y = v.Y;
            t.Z = v.Z;
        }
    }
}
