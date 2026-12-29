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
var rig = new Rig(["n_root","n_hara","j_sebo_b","j_kubi","j_kao","face","arm",
    "j_asi_a_l","j_asi_b_l","j_asi_c_l","j_asi_d_l",
    "j_asi_a_r","j_asi_b_r","j_asi_c_r","j_asi_d_r",
    "n_sippo_a","n_sippo_b","n_sippo_c","n_sippo_d","n_sippo_e"],
    [-1,0,1,2,3,4,2,1,7,8,9,1,11,12,13,1,15,16,17,18]);
var y = Vector3.UnitY;
rig.Points[4] = y * .1f;
rig.Points[7] = rig.Points[11] = y;
rig.Points[8] = rig.Points[12] = y * .6f;
rig.Points[16] = Vector3.UnitZ;
rig.Points[19] = Vector3.UnitX;
var saved = new Lengths(.029f,.01f,5,25);
var restored = System.Text.Json.JsonSerializer.Deserialize<Lengths>(System.Text.Json.JsonSerializer.Serialize(saved));
Check(restored == saved);
Check(new Lengths(float.NaN, .1f, -5, 70).Safe() == new Lengths(0,.02f,0,50));
rig.Calculate(saved, default, lift, true);
var d = rig.Delta;
Check(d[0] == default && d[1] == .05f*y);
Check(Vector3.Distance(d[5], .06f*y+lift)<1e-6 && d[6] == .05f*y+lift);
Check(d[10].Length()<1e-6 && d[14].Length()<1e-6 && d[8] == d[12]);
Check(d[15] == d[1] && d[19] == d[1]+Vector3.UnitX*.25f);
rig.Calculate(default, default, default, true);
Check(Array.TrueForAll(d, x => x == default));
var partial = new Rig(["root","j_sebo_b"], [-1,0]);
Check(!partial.HasNeck && !partial.HasLegs && !partial.HasTail);
partial.Calculate(saved, lift, default, false);
Check(partial.Delta[1] == lift);
Check(PhotoPolicy.Match(201, 201, "Player", "Player"));
Check(!PhotoPolicy.Match(202, 201, "Player", "Player"));
Check(!PhotoPolicy.Match(201, 201, "Player", "Other"));
Check(!PhotoPolicy.Match(201, 201, "", ""));
var photo = new Sample();
var frozen = baseline;
for (int frame = 0; frame < 1000; ++frame)
{
    var shown = photo.Apply(frozen, lift);
    Check(shown == baseline + lift);
    Check(photo.TryRestore(shown, out frozen) && frozen == baseline && !photo.Active);
}
var edited = photo.Apply(frozen, lift) + Vector3.UnitX;
Check(!photo.TryRestore(edited, out var keep) && keep == edited);
Check(photo.Apply(keep, lift) == edited + lift);
var retained = new Sample();
var posePoint = baseline;
for (int i = 0; i < 1000; ++i)
{
    var amount = i < 500 ? lift : lift / 2;
    Check(retained.Original(posePoint) == baseline);
    posePoint = retained.Apply(posePoint, amount);
    Check(posePoint == baseline + amount);
}
Check(retained.TryRestore(posePoint, out var reset) && reset == baseline);
Check(!retained.TryRestore(reset, out _));
Console.WriteLine("Xela Forma checks passed.");
