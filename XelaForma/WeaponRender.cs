using System;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using Character=FFXIVClientStructs.FFXIV.Client.Game.Character.Character;
using Node=FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Object;
namespace XelaForma;
internal sealed unsafe class WeaponRender
{
    private struct Track { public nint Actor, Weapon, Skeleton; public Sample History; public bool Used; }
    private readonly Track[] slots=new Track[4];
    public int Count {get;private set;}
    public int Found {get;private set;}
    public float Peak {get;private set;}
    private string detail="Waiting";
    public string Report=>$"Found {Found}  /  Moved {Count}  /  {Peak*1000:F1} mm";
    public string Detail=>detail;
    public void Clear(){Array.Clear(slots);Count=Found=0;Peak=0;detail="Waiting";}
    private static bool IsWeapon(CharacterBase* w)=>w!=null && w->GetObjectType()==ObjectType.CharacterBase && w->GetModelType()==CharacterBase.ModelType.Weapon;
    public void Sync(nint actor,CharacterBase* body,Vector3 main,Vector3 off)
    {
        Count=Found=0;Peak=0;detail="No weapon model";
        if(actor==0 || body==null || body->GetModelType()!=CharacterBase.ModelType.Human || body->Skeleton==null){Clear();return;}
        if(main==default && off==default && !Array.Exists(slots,t=>t.History.Active)){detail="No hand offset or tracking off";return;}
        foreach(ref var t in slots.AsSpan())t.Used=false;
        var tr=body->Skeleton->Transform;
        var scale=new Vector3(tr.Scale.X,tr.Scale.Y,tr.Scale.Z);
        var rotation=new Quaternion(tr.Rotation.X,tr.Rotation.Y,tr.Rotation.Z,tr.Rotation.W);
        var weapons=((Character*)actor)->DrawData.WeaponData;
        int children=0;
        // A hidden slot can still point at a drawn model. Resolve attached
        // models first so a zero write cannot claim their skeleton.
        CharacterBase* hiddenMain=null;
        CharacterBase* hiddenOff=null;
        for(int i=0;i<2;i++)
        {
            ref var data=ref weapons[i];
            var w=(CharacterBase*)data.DrawData.DrawObject;
            if(!IsWeapon(w))w=(CharacterBase*)data.Weapon;
            if(!IsWeapon(w))continue;
            if(data.IsHidden)
            {
                if(i==0)hiddenMain=w;else hiddenOff=w;
                continue;
            }
            Move(actor,body,w,i==0?main:off,scale,rotation,"Equipment");
        }
        var first=body->ChildObject;
        for(var child=first;child!=null && children++<32;child=child->NextSiblingObject)
        {
            if(child->ParentObject!=(Node*)body)break;
            var w=(CharacterBase*)child;
            if(IsWeapon(w))
            {
                bool offhand=w==(CharacterBase*)weapons[1].DrawData.DrawObject || w==(CharacterBase*)weapons[1].Weapon;
                Move(actor,body,w,offhand?off:main,scale,rotation,"Attached");
            }
            if(child->NextSiblingObject==first)break;
        }
        // PoseEditor supplies a nonzero wrist delta only when drawn and enabled.
        // If only flagged slots remain, try one rig, preferring the main hand.
        // Revisit other slots with zero to restore any prior edits.
        if(hiddenMain!=null)
            Move(actor,body,hiddenMain,Count==0?main:default,scale,rotation,"Drawn main (hidden flag)");
        if(hiddenOff!=null)
            Move(actor,body,hiddenOff,Count==0?off:default,scale,rotation,"Drawn off (hidden flag)");
        foreach(ref var t in slots.AsSpan())if(!t.Used)t=default;
    }
    private void Move(nint actor,CharacterBase* body,CharacterBase* w,Vector3 shift,Vector3 scale,Quaternion rotation,string route)
    {
        var skeleton=w->Skeleton;
        if(skeleton==null || skeleton==body->Skeleton){if(Count==0)detail="No independent weapon rig";return;}
        int free=-1,index=-1;
        for(int i=0;i<slots.Length;i++)
        {
            ref var t=ref slots[i];
            if(t.Skeleton==(nint)skeleton && t.Used)return;
            if(t.Skeleton==(nint)skeleton && t.Actor==actor && t.Weapon==(nint)w)index=i;
            if(!t.Used && (free<0 || !t.History.Active))free=i;
        }
        if(index<0)index=free;
        if(index<0)return;
        Found++;
        if(skeleton->Owner!=null && skeleton->Owner!=w){if(Count==0)detail="Rig owner mismatch";return;}
        ref var track=ref slots[index];
        if(track.Actor!=actor || track.Skeleton!=(nint)skeleton || track.Weapon!=(nint)w)
            track=new Track{Actor=actor,Skeleton=(nint)skeleton,Weapon=(nint)w};
        track.Used=true;
        var shiftWorld=WeaponGrip.World(shift,scale,rotation);
        ref var pos=ref skeleton->Transform.Position;
        var current=new Vector3(pos.X,pos.Y,pos.Z);
        if(!float.IsFinite(current.LengthSquared())){track=default;detail="Invalid position";return;}
        if(shiftWorld==default && Count==0)detail=shift==default?"Zero hand offset":"Invalid body transform";
        var updated=track.History.Apply(current,shiftWorld);
        if(updated!=current){pos.X=updated.X;pos.Y=updated.Y;pos.Z=updated.Z;}
        if(shiftWorld!=default){Count++;Peak=Math.Max(Peak,shiftWorld.Length());detail=route;}
    }
}
