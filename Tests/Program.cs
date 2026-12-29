using System;
using System.Numerics;
using XelaForma;

static void Check(bool ok)
{
    if (!ok) throw new Exception("Torso extension regression");
}

bool[] mask = new bool[7];
Check(Extension.Select([-1,0,1,2,3,2,1], 2, mask));
Check(mask.AsSpan().SequenceEqual(new bool[] {false,false,true,true,true,true,false}));
Check(!Extension.Select([-1,0,2,2,3,2,1], 2, mask));
Check(!Extension.Select([-1,0,1,2,3,2,1], -1, mask));
var lift = Extension.Offset(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2), .029f);
Check(Vector3.Distance(lift, new Vector3(0,.029f,0)) < 1e-6);
Check(Extension.Offset(default, .029f) == Vector3.Zero);
Check(Extension.Clamp(float.NaN) == 0 && Extension.Clamp(.2f) == .05f);
var history = new Sample();
var baseline = new Vector3(.01f, 1.135f, -.02f);
var position = baseline;
for (int i = 0; i < 1000; i++) position = history.Apply(position, lift);
Check(position == baseline + lift);
Check(history.Apply(position, lift / 2) == baseline + lift / 2);
Check(history.Apply(baseline + lift / 2, Vector3.Zero) == baseline);
Check(history.Apply(baseline, lift) == baseline + lift);
Check(history.Apply(Vector3.One, lift) == Vector3.One + lift);
Console.WriteLine("Xela Forma checks passed.");
