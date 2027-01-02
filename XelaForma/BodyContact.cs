using System;
using System.Numerics;

namespace XelaForma;

// Model-space proxy contacts for the exported X-Body+ shape. No native calls.
internal sealed class BodyContact
{
    private readonly short[] parents;
    private readonly int pelvis, chest, neck, left, right, sl, sr;
    private readonly Side[] sides;
    private sealed class Side
    {
        public int Sign, Shoulder, Hair;
        public int Bends;
        public required int[][] Fingers;
        public float HandAngle, HairAngle;
        public required int[] Arm, Locks, Samples;
    }

    public BodyContact(string[] names, short[] hierarchy)
    {
        parents = hierarchy;
        int Id(string n) => Array.IndexOf(names, n);
        pelvis = Id("j_kosi"); chest = Id("j_sebo_c"); neck = Id("j_kubi");
        left = Id("j_asi_a_l"); right = Id("j_asi_a_r");
        sl = Id("j_ude_a_l"); sr = Id("j_ude_a_r");
        int[] Branch(int root)
        {
            var indices = new System.Collections.Generic.List<int>();
            if (root >= 0)
                for (int i = 0; i < names.Length; ++i)
                    for (int j=i, k=0; (uint)j < (uint)parents.Length && k++ < parents.Length; j=parents[j])
                        if (j == root) { indices.Add(i); break; }
            return indices.ToArray();
        }
        Side Make(string suffix, int sign, int shoulder)
        {
            int wrist=Id("j_te_"+suffix), hair=Id("j_kami_f_"+suffix);
            int[] arm=Branch(shoulder);
            var fingers = new System.Collections.Generic.List<int[]>();
            var palm = new System.Collections.Generic.List<int>();
            if(wrist>=0) palm.Add(wrist);
            foreach (string key in new[]{"hito","naka","kusu","ko","oya"})
            {
                int a=Id("j_"+key+"_a_"+suffix), b=Id("j_"+key+"_b_"+suffix), c=Id("iv_"+key+"_c_"+suffix);
                if(wrist<0 || a<0 || b<0 || parents[a]!=wrist || parents[b]!=a) continue;
                palm.Add(a);
                fingers.Add(c>=0 && parents[c]==b ? [a,b,c] : [a,b]);
            }
            int[] samples=palm.ToArray();
            if (Array.IndexOf(arm,wrist)<0) samples=[];
            return new Side { Sign=sign, Shoulder=shoulder, Hair=hair,
                Fingers=fingers.ToArray(), Arm=arm, Locks=Branch(hair), Samples=samples };
        }
        sides=[Make("l",1,sl),Make("r",-1,sr)];
    }

    private static bool Frame(Vector3 across,Vector3 vertical,out Vector3 x,out Vector3 y,out Vector3 z)
    {
        x=Vector3.Normalize(across); z=Vector3.Normalize(Vector3.Cross(x,vertical));
        y=Vector3.Cross(z,x);
        return float.IsFinite(y.LengthSquared()) && across.Length()>.04f && vertical.Length()>.025f;
    }
    private static float Edge(float a,float b,float t) =>
        MathF.Sqrt(MathF.Max(0,1-a*a-b*b))*t;

    // Find a bounded rotation of the intact chain. Never translate a wrist independently.
    private static float Solve(ReadOnlySpan<Vector3> points, Vector3 pivot,Vector3 origin,
        Vector3 outward,Vector3 up,Vector3 transverse,float scale,float limit,bool hair)
    {
        if (points.IsEmpty || !float.IsFinite(scale)) return 0;
        float angle=0;
        for (int pass=0;pass<6;pass++)
        {
            float c=MathF.Cos(angle), s=MathF.Sin(angle), step=0;
            foreach (var point in points)
            {
                var d=point-pivot;
                float u=Vector3.Dot(d,outward), v=Vector3.Dot(d,up);
                float a=u*c-v*s, b=u*s+v*c;
                float depth=a+Vector3.Dot(pivot-origin,outward);
                float height=b+Vector3.Dot(pivot-origin,up);
                float side=Vector3.Dot(point-origin,transverse);
                if (!float.IsFinite(depth+height+side) || -b<.04f*scale) continue;
                float h=height/scale, t=side/scale;
                float surface;
                if (hair)
                {
                    if (depth<-.015f*scale || MathF.Abs(t)>.18f) continue;
                    float bust=Edge((h+.135f)/.176f,
                        (MathF.Abs(t)-.080f)/.109f,.220f);
                    float torso=Edge((h+.035f)/.185f,t/.157f,.117f);
                    surface=MathF.Max(bust,torso);
                }
                else
                {
                    if (depth<.075f*scale || h>.052f || h<-.32f) continue;
                    surface=Edge((h+.203f)/.248f,(t+.036f)/.182f,.261f);
                }
                if (surface<=0) continue;
                float gap=(surface+(hair ? .015f : .023f))*scale-depth;
                step=MathF.Max(step,gap/(-b));
            }
            if (step<.0001f) break;
            angle=MathF.Min(limit,angle+step);
        }
        return angle;
    }

    public void Run(Rig rig, bool hands, bool hair, float hipSize, float chestSize,
        Quaternion braidL, Quaternion braidR)
    {
        Vector3 At(int i)=>rig.Points[i]+rig.Delta[i];
        void Turn(int root,int[] branch,Vector3 axis,float angle)
        {
            if (!(angle>0) || !float.IsFinite(angle)) return;
            var pivot=At(root);
            var turn=Quaternion.CreateFromAxisAngle(axis,angle);
            foreach (int i in branch)
            {
                var d=At(i)-pivot;
                rig.Delta[i]+=Vector3.Transform(d,turn)-d;
                rig.Turns[i]=rig.Turns[i]==default ? turn : Quaternion.Normalize(turn*rig.Turns[i]);
            }
        }
        Span<Vector3> probes=stackalloc Vector3[32];
        foreach(var side in sides)
        {
            side.Bends=0; side.HandAngle = side.HairAngle = -1;
            if (hands && pelvis>=0 && left>=0 && right>=0 && side.Samples.Length is >0 and <=32 &&
                Frame(At(left)-At(right), At(pelvis)-(At(left)+At(right))*.5f,out var x,out var y,out var z))
            {
                float scale=Math.Clamp(Vector3.Distance(At(left),At(right))/.16046f,.75f,1.35f)*hipSize;
                int count=0;
                foreach(int i in side.Samples) probes[count++]=At(i);
                Vector3 dir=x*side.Sign;
                float angle=Solve(probes[..count],At(side.Shoulder),At(pelvis),dir,y,z,scale,.24f,false);
                side.HandAngle=angle;
                Turn(side.Shoulder,side.Arm,Vector3.Cross(dir,y),angle);
                // Match segment depth to the local hip surface, preserving segment lengths.
                float Gap(Vector3 point)
                {
                    var d=(point-At(pelvis))/scale;
                    float h=Vector3.Dot(d,y), t=Vector3.Dot(d,z), depth=Vector3.Dot(d,dir);
                    float surface=Edge((h+.203f)/.248f,(t+.036f)/.182f,.261f);
                    if (surface<=0 || depth<.065f || h<-.37f || h>.052f) return float.NaN;
                    return (depth-surface-.009f)*scale;
                }
                foreach(var chain in side.Fingers)
                {
                    bool changed=false;
                    float rootGap=Gap(At(chain[0]));
                    if(!float.IsFinite(rootGap) || rootGap<-.052f*scale || rootGap>.085f*scale) continue;
                    float total=0;
                    for(int k=0;k<chain.Length;k++)
                    {
                        var pivot=At(chain[k]);
                        var segment=k+1<chain.Length ? At(chain[k+1])-pivot :
                            (pivot-At(chain[k-1]))*(chain.Length==3?.95f:.80f);
                        float len=segment.Length();
                        if(!(len>.004f && len<.085f)) continue;
                        var tangent=segment/len;
                        var axis=Vector3.Cross(tangent,dir);
                        if(!(axis.LengthSquared()>.12f)) continue;
                        axis=Vector3.Normalize(axis);
                        float before=Gap(pivot), after=Gap(pivot+segment);
                        if(!float.IsFinite(before+after)) continue;
                        float clearance=MathF.Min(before,after);
                        if(clearance>.028f*scale) continue;
                        float follow=Math.Clamp((.028f-clearance/scale)/.018f,0,1);
                        float target=MathF.Max(0,MathF.Min(before*.32f,.006f*scale));
                        float limit=MathF.Min(.39f,.84f-total);
                        if(limit<.001f) break;
                        float theta=0;
                        for(int pass=0;pass<4;pass++)
                        {
                            var end=Vector3.Transform(segment,Quaternion.CreateFromAxisAngle(axis,theta));
                            float gap=Gap(pivot+end);
                            float mid=Gap(pivot+end*.5f);
                            if(!float.IsFinite(gap+mid))break;
                            float error=MathF.Max(target-gap, -2*mid-.001f*scale);
                            theta=Math.Clamp(theta+error/len,-limit,limit);
                        }
                        theta*=follow;
                        if(MathF.Abs(theta)<.002f)continue;
                        var q=Quaternion.CreateFromAxisAngle(axis,theta);
                        for(int l=k;l<chain.Length;l++)
                        {
                            int j=chain[l];
                            var edge=At(j)-pivot;
                            rig.Delta[j]+=Vector3.Transform(edge,q)-edge;
                            rig.Turns[j]=rig.Turns[j]==default?q:Quaternion.Normalize(q*rig.Turns[j]);
                        }
                        total+=MathF.Abs(theta);
                        changed=true;
                    }
                    if(changed) side.Bends++;
                }
            }
            if (hair && side.Hair>=0 && chest>=0 && neck>=0 && sl>=0 && sr>=0 &&
                Frame(At(sl)-At(sr),At(neck)-At(chest),out var lateral,out var vertical,out var forward))
            {
                var q=side.Sign==1?braidL:braidR;
                if (!(q.LengthSquared() is >.95f and <1.05f)) continue;
                var root=At(side.Hair);
                float scale=Math.Clamp(Vector3.Distance(At(sl),At(sr))/.2354f,.75f,1.35f);
                Vector3 Probe(float a,float b,float c)=>root+Vector3.Transform(new Vector3(a,b,c*side.Sign)*scale,q);
                probes[0]=Probe(.153f,-.014f,.015f);
                probes[1]=Probe(.210f,-.033f,.020f);
                probes[2]=Probe(.261f,-.033f,.026f);
                var angle=Solve(probes[..3],root,At(chest),forward,vertical,lateral,scale*chestSize,.42f,true);
                side.HairAngle=angle;
                Turn(side.Hair,side.Locks,Vector3.Cross(forward,vertical),angle);
            }
        }
    }
    public string FingerReport => $"Fingers adjusted   L {sides[0].Bends}/{sides[0].Fingers.Length}   R {sides[1].Bends}/{sides[1].Fingers.Length}";
    public string Report(bool hair)
    {
        string Value(Side s)
        {
            var a=hair?s.HairAngle:s.HandAngle;
            return a<0 ? "unavailable" : a==0 ? "clear" :
                $"{a*180/MathF.PI:F1} deg" + (a >= (hair ? .42f : .24f) ? " MAX" : "");
        }
        return $"L {Value(sides[0])}    R {Value(sides[1])}";
    }
    public int HairIndex(bool leftSide)=>sides[leftSide?0:1].Hair;
}
