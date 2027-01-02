using System;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.Havok.Animation.Rig;

namespace XelaForma;

internal unsafe sealed class PoseEditor(bool photoMode = false)
{
    private sealed class Part
    {
        public nint Pose, Bones, Buffer, Parents;
        public required Rig Rig;
        public BodyContact? Contact;
        public nint HavokRig;
        public WeaponGrip? Grip;
        public bool Written;
        public RotationSample[] Rotations = [];
        public Sample[] History = [], Scales = [];
    }

    private readonly Part?[] parts = new Part?[32];
    private nint owner;
    public string Status { get; private set; } = "Waiting for a character";

    public Vector3 MainDelta,OffDelta;
    public bool Protecting { get; private set; }
    public string GripStatus { get; private set; } = "Waiting for pose";
    public BodyContact? LastContact { get; private set; }
    public void Clear()
    {
        MainDelta=OffDelta=default;
        Protecting=false; GripStatus="Waiting for pose";
        LastContact = null;
        owner = 0;
        Array.Clear(parts);
    }

    private Part? Resolve(hkaPose* pose, int slot)
    {
        if (pose == null || pose->Skeleton == null) return null;
        var rig = pose->Skeleton;
        int count = rig->Bones.Length;
        if (count is < 1 or > 4096 || rig->ParentIndices.Length != count ||
            pose->ModelPose.Length != count || pose->ModelPose.Data == null ||
            rig->Bones.Data == null || rig->ParentIndices.Data == null) return null;

        var part = parts[slot];
        if (part == null || part.HavokRig != (nint)rig || part.Pose != (nint)pose || part.Bones != (nint)rig->Bones.Data ||
            part.Buffer != (nint)pose->ModelPose.Data || part.Parents != (nint)rig->ParentIndices.Data ||
            part.History.Length != count)
        {
            var names = new string[count];
            for (int i = 0; i < count; ++i)
                names[i] = rig->Bones.Data[i].Name.String ?? "";
            var parents = new ReadOnlySpan<short>(rig->ParentIndices.Data, count).ToArray();
            var map = new Rig(names, parents);
            if (!Extension.Select(parents, slot == 0 ? map.Spine : 0, new bool[count])) return null;
            part = new Part { HavokRig = (nint)rig, Pose = (nint)pose, Bones = (nint)rig->Bones.Data,
                Buffer = (nint)pose->ModelPose.Data, Parents = (nint)rig->ParentIndices.Data,
                Grip = slot == 0 ? new WeaponGrip(names, parents) : null,
                Contact = slot == 0 ? new BodyContact(names, parents) : null,
                Rig = map, Rotations = new RotationSample[count], History = new Sample[count], Scales = new Sample[count] };
            parts[slot] = part;
        }
        return part;
    }

    private static Quaternion Basis(hkaPose* pose, Part body, int i)
    {
        if (i < 0) return default;
        var q = pose->ModelPose.Data[i].Rotation;
        return body.Rotations[i].Unmodified(new Quaternion(q.X,q.Y,q.Z,q.W));
    }

    public void Update(CharacterBase* model, Lengths values, Settings? settings = null, bool drawn = false)
    {
        MainDelta=OffDelta=default;
        Protecting=false; GripStatus="Waiting for pose";
        LastContact = null;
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

        Read(pose, body, values.Tail);
        var map = body.Rig;
        var q = pose->ModelPose.Data[map.Spine].Rotation;
        var delta = Extension.Offset(new Quaternion(q.X, q.Y, q.Z, q.W), values.Torso);
        Quaternion pelvis = default;
        if (map.Pelvis >= 0)
        {
            var p = pose->ModelPose.Data[map.Pelvis].Rotation;
            pelvis = new Quaternion(p.X, p.Y, p.Z, p.W);
        }
        Array.Clear(map.Turns);
        map.Calculate(values, Vector3.Zero, delta, true, pelvis);
        Protecting=drawn;
        if(drawn && settings?.MoveDrawnWeapon==true)
        {
            MainDelta=body.Grip!.Offset(map,true);
            OffDelta=body.Grip.Offset(map,false);
        }
        GripStatus=settings==null ? "Disabled" : !drawn ? "Sheathed" : "Drawn | hip contact paused";
        if (settings != null && (settings.HipContact || settings.BraidContact) && body.Contact is { } contact)
        {
            static float Safe(float x) => float.IsFinite(x) ? Math.Clamp(x,.7f,1.35f) : 1f;
            contact.Run(map, settings.HipContact && !Protecting, settings.BraidContact,
                Safe(settings.HipSize), Safe(settings.ChestSize),
                Basis(pose,body,contact.HairIndex(true)), Basis(pose,body,contact.HairIndex(false)));
            LastContact = contact;
        }
        bool hasTail = map.HasTail;
        for (int i = 1; i < skeleton->PartialSkeletonCount; ++i)
        {
            int anchor = list[i].ConnectedParentBoneIndex;
            if ((uint)anchor >= (uint)map.Delta.Length) continue;
            var child = list[i].GetHavokPose(0);
            if (child == pose) continue;
            var part = Resolve(child, i);
            if (part == null) continue;
            hasTail |= part.Rig.HasTail;
            if (map.Delta[anchor] == Vector3.Zero && !part.Written &&
                !(part.Rig.HasTail && values.UsesTail)) continue;
            Read(child, part, values.Tail);
            part.Rig.Calculate(values, map.Delta[anchor], Vector3.Zero, false, pelvis);
            Apply(child, part);
        }
        Apply(pose, body);
        Status = LastContact != null && values == default ? "Contact enabled" : values == default ? "No extension" :
            values.Torso > 0 && delta == Vector3.Zero ? "Spine rotation unavailable" :
            values.Neck > 0 && !map.HasNeck ? "Neck unavailable" :
            values.Legs > 0 && !map.HasLegs ? "Legs unavailable" :
            values.UsesTail && !hasTail ? "No supported tail on this model" : "Active";
    }

    public void RestorePhoto(CharacterBase* model)
    {
        var skeleton = model->Skeleton;
        if (skeleton == null || (nint)skeleton != owner || skeleton->PartialSkeletons == null ||
            skeleton->PartialSkeletonCount is < 1 or > 32) return;
        for (int i = 0; i < skeleton->PartialSkeletonCount; ++i)
        {
            var part = parts[i];
            if (part == null || !part.Written) continue;
            var pose = skeleton->PartialSkeletons[i].GetHavokPose(0);
            if (pose == null || (nint)pose != part.Pose || pose->Skeleton == null || (nint)pose->Skeleton != part.HavokRig ||
                (nint)pose->Skeleton->Bones.Data != part.Bones ||
                (nint)pose->Skeleton->ParentIndices.Data != part.Parents ||
                (nint)pose->ModelPose.Data != part.Buffer || pose->ModelPose.Length != part.History.Length)
                continue;
            for (int j = 0; j < part.History.Length; j++)
            {
                if (part.Rotations[j].Active) Rotate(pose, part, j, Quaternion.Identity);
                if (part.Scales[j].Active)
                {
                    ref var s = ref pose->ModelPose.Data[j].Scale;
                    if (part.Scales[j].TryRestore(new Vector3(s.X,s.Y,s.Z), out var scale))
                    {
                        s.X = scale.X;
                        s.Y = scale.Y;
                        s.Z = scale.Z;
                    }
                }
                if (!part.History[j].Active) continue;
                ref var t = ref pose->ModelPose.Data[j].Translation;
                if (!part.History[j].TryRestore(new Vector3(t.X, t.Y, t.Z), out var source)) continue;
                t.X = source.X;
                t.Y = source.Y;
                t.Z = source.Z;
            }
            part.Written = false;
        }
    }

    private void Read(hkaPose* pose, Part part, float tailPercent)
    {
        pose->SyncModelSpace();
        for (int j = 0; j < part.History.Length; ++j)
        {
            ref var t = ref pose->ModelPose.Data[j].Translation;
            var live = new Vector3(t.X, t.Y, t.Z);
            part.Rig.Points[j] = part.History[j].Original(live);
            if (photoMode && part.Rig.HasTail) part.Rig.Delta[j] = (part.Rig.Hidden || part.Rig.Curved) && part.Rig.TailBranch[j]
                ? part.Rig.Points[j] : live;
        }
        if (photoMode) part.Rig.PreparePhotoHands(part.History);
        if (photoMode) part.Rig.PreparePhotoTail(tailPercent);
    }

    private static void Rotate(hkaPose* pose, Part part, int j, Quaternion turn)
    {
        ref var q = ref pose->ModelPose.Data[j].Rotation;
        var result = part.Rotations[j].Apply(new Quaternion(q.X,q.Y,q.Z,q.W), turn);
        q.X = result.X;
        q.Y = result.Y;
        q.Z = result.Z;
        q.W = result.W;
    }

    private static void Apply(hkaPose* pose, Part part)
    {
        part.Written = false;
        for (int j = 0; j < part.History.Length; ++j)
        {
            var turn = part.Rig.Turns[j];
            if (turn != default || part.Rotations[j].Active)
            {
                Rotate(pose, part, j, turn == default ? Quaternion.Identity : turn);
                part.Written |= part.Rotations[j].Active;
            }
            bool hide = part.Rig.Hidden && part.Rig.TailBranch[j];
            if (hide || part.Scales[j].Active)
            {
                ref var s = ref pose->ModelPose.Data[j].Scale;
                var scale = part.Scales[j].TailScale(new Vector3(s.X,s.Y,s.Z), hide);
                s.X = scale.X;
                s.Y = scale.Y;
                s.Z = scale.Z;
                part.Written |= hide;
            }
            var delta = part.Rig.Delta[j];
            if (!float.IsFinite(delta.LengthSquared())) delta = Vector3.Zero;
            if (delta == Vector3.Zero && !part.History[j].Active) continue;
            part.Written |= delta != Vector3.Zero;
            ref var t = ref pose->ModelPose.Data[j].Translation;
            var v = part.History[j].ApplySource(part.Rig.Points[j], delta);
            t.X = v.X;
            t.Y = v.Y;
            t.Z = v.Z;
        }
    }
}

