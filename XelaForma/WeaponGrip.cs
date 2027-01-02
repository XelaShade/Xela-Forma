using System;
using System.Numerics;
namespace XelaForma;
internal sealed class WeaponGrip
{
    private readonly int left,right;
    internal WeaponGrip(string[] names,short[] parents)
    {
        left=Array.IndexOf(names,"j_te_l");
        right=Array.IndexOf(names,"j_te_r");
    }
    internal Vector3 Offset(Rig rig,bool main)
    {
        int i=main?right:left;
        return i<0?default:rig.Delta[i];
    }
    internal static Vector3 World(Vector3 delta,Vector3 scale,Quaternion rotation)
    {
        if(!(rotation.LengthSquared() is >.95f and <1.05f) || !(scale.X>0 && scale.Y>0 && scale.Z>0))return default;
        var result=Vector3.Transform(delta*scale,Quaternion.Normalize(rotation));
        return result.LengthSquared()<=.25f ? result : default;
    }
}
