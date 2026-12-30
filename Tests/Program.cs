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

// Simulate Ktisis capturing the extended pose and rewriting it with rotations
// and rounding noise. Include a moving leg offset and a live slider change.
var chainRig = new Rig(["n_sippo_a","n_sippo_b","n_sippo_c","n_sippo_d","n_sippo_e"], [-1,0,1,2,3]);
var samples = new Sample[5];
var live = new Vector3[5];
for (int k = 1; k < 5; k++) live[k] = live[k-1] + Vector3.UnitZ * (.1f + k*.02f);
for (int frame = 0; frame <= 1000; ++frame)
{
    float pct = frame < 500 ? 50 : frame < 1000 ? 46.7f : 0;
    if (frame > 0)
    {
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, .002f);
        for (int k = 1; k < 5; ++k)
            live[k] = live[0] + Vector3.Transform(live[k]-live[0], turn) + k*1e-6f*y;
    }
    for (int k = 0; k < 5; ++k)
    {
        chainRig.Delta[k] = live[k];
        chainRig.Points[k] = samples[k].Original(live[k]);
    }
    Check(chainRig.PreparePhotoTail(pct));
    var anchor = frame % 2 == 0 ? .05f*y : .03f*y;
    chainRig.Calculate(new(0,0,0,pct), anchor, default, false);
    for (int k = 0; k < 5; ++k)
    {
        live[k] = samples[k].ApplySource(chainRig.Points[k],chainRig.Delta[k]);
        if (k > 0) Check(MathF.Abs(Vector3.Distance(live[k],live[k-1]) -
            (.1f+k*.02f)*(1+pct/100)) < 1e-5f);
    }
    Check(live[0] == anchor);
}
Check(!chainRig.PreparePhotoTail(0));
Check(live[4].X > .3f);

// One wrist remains frozen while the pose editor rotates translated fingers.
// Alternate with fresh animation, then remove the effect.
foreach (var side in new[] { "l", "r" })
foreach (var digit in new[] { "oya", "hito", "naka", "kusu", "ko" })
{
    var hand = new Rig(["j_sebo_b", "j_ude_b_"+side, "j_te_"+side,
        $"j_{digit}_a_{side}", $"j_{digit}_b_{side}"], [-1,0,1,2,3]);
    var track = new Sample[5];
    var shift = .119f*y;
    Vector3[] input = [default, default, .2f*Vector3.UnitX, .26f*Vector3.UnitX, .29f*Vector3.UnitX];
    for (int i = 0; i < 5; ++i) input[i] = track[i].Apply(input[i], shift);
    for (int frame = 1; frame <= 1000; ++frame)
    {
        var axis = Vector3.Transform(Vector3.UnitX, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, frame*.003f));
        var wrist = .2f*Vector3.UnitX;
        var carried = frame % 2 == 0 ? shift : Vector3.Zero;
        input[3] = wrist + .06f*axis + carried;
        input[4] = wrist + .09f*axis + carried;
        for (int i = 0; i < 5; ++i) hand.Points[i] = track[i].Original(input[i]);
        hand.PreparePhotoHands(track);
        for (int i = 0; i < 5; ++i) input[i] = track[i].ApplySource(hand.Points[i], shift);
        Check(Vector3.Distance(input[4], wrist + .09f*axis + shift) < 1e-5f);
    }
    Check(track[4].TryRestore(input[4], out var tip) && Vector3.Distance(tip, input[4]-shift)<1e-5f);
}
var legacy = System.Text.Json.JsonSerializer.Deserialize<Lengths>("{}");
Check(!legacy.UsesTail);
var placed = new Lengths(0,0,0,25,.055f,.01f);
Check(placed.Safe() == placed);
Check((placed with {TailDepth=float.NaN,TailHeight=-1}).Safe() == (placed with {TailDepth=0,TailHeight=-Lengths.Travel}));
var hidden = placed with { HideTail=true };
Check(System.Text.Json.JsonSerializer.Deserialize<Lengths>(System.Text.Json.JsonSerializer.Serialize(hidden)) == hidden);
var cat = new Rig(["j_sebo_b","j_kosi","n_sippo_a","n_sippo_b","n_sippo_c","n_sippo_d","n_sippo_e","tip","leg"],
    [-1,0,1,2,3,4,5,6,1]);
for (int i=2; i<=7; i++) cat.Points[i] = -(i-1)*.1f*Vector3.UnitZ;
var rest = (Vector3[])cat.Points.Clone();
var frozenTail = (Vector3[])rest.Clone();
var ht = new Sample[9];
for (int frame=0; frame<1000; ++frame)
{
    for (int i=0; i<9; ++i) cat.Points[i] = ht[i].Original(frozenTail[i]);
    bool folded = frame%4<2;
    cat.Calculate(folded ? hidden : placed, default, default, true, Quaternion.Identity);
    for (int i=0; i<9; ++i) frozenTail[i] = ht[i].ApplySource(cat.Points[i],cat.Delta[i]);
    Check(frozenTail[1]==default && frozenTail[8]==default && cat.Hidden == folded);
    if (folded) Check(Vector3.Distance(frozenTail[7],frozenTail[2])<.001f);
    else
    {
        Check(Vector3.Distance(frozenTail[2],rest[2]+new Vector3(-.055f,.01f,0))<1e-6f);
        Check(MathF.Abs(Vector3.Distance(frozenTail[2],frozenTail[6])-.5f)<1e-6f);
    }
}
partial.Calculate(hidden,default,default,false);
Check(!partial.Hidden && partial.Delta[1]==default);
var scaleSample = new Sample();
var customScale = new Vector3(.7f,1.25f,1.4f);
var renderScale = customScale;
for (int i=0; i<1000; ++i)
{
    renderScale = scaleSample.TailScale(renderScale, true);
    Check(Vector3.Distance(renderScale, customScale * Rig.Tiny)<1e-6f);
}
Check(scaleSample.TailScale(renderScale,false)==customScale);
renderScale = scaleSample.TailScale(customScale,true);
Check(scaleSample.TryRestore(renderScale,out var unhidden) && unhidden == customScale);
scaleSample.TailScale(customScale,true);
Check(scaleSample.TailScale(Vector3.One,false)==Vector3.One);
// Side view: horizontal base, a steep second segment and an animated tip.
cat.Points[2] = default;
cat.Points[3] = -.18f*Vector3.UnitZ;
cat.Points[4] = cat.Points[3] - .16f*y;
cat.Points[5] = cat.Points[4] - .13f*y;
cat.Points[6] = cat.Points[5] - .09f*Vector3.UnitZ;
cat.Points[7] = cat.Points[6] - .03f*Vector3.UnitZ;
var arc = placed with {Curve=60, TailHeight=.15f};
Check(arc.Safe() == arc && (arc with {Curve=float.NaN}).Safe() == (arc with {Curve=0}));
Check(System.Text.Json.JsonSerializer.Deserialize<Lengths>(System.Text.Json.JsonSerializer.Serialize(arc)) == arc);
Vector3 Pos(int i) => cat.Points[i]+cat.Delta[i];
foreach (float amount in new float[]{-100,-60,60,100})
{
    cat.Calculate(arc with {Curve=amount},default,default,true);
    Check(Pos(2)==arc.Placement(default) && cat.Delta[8]==default);
    for (int i=2;i<6;i++)
    {
        var edge = cat.Points[i+1]-cat.Points[i];
        var bent = Pos(i+1)-Pos(i);
        Check(Vector3.Distance(bent, Vector3.Transform(edge,cat.Turns[i])*1.25f)<1e-5f);
    }
    Check(Vector3.Dot(Pos(3)-Pos(2),Pos(4)-Pos(3))>0);
    Check(MathF.Abs(Vector3.Distance(Pos(7),Pos(6))-.03f)<1e-5f);
}
var spin = new RotationSample();
var twist = Quaternion.CreateFromAxisAngle(y,.45f);
var currentQ = twist;
for(int i=0;i<1000;i++)
{
    currentQ=spin.Apply(currentQ,cat.Turns[2]);
    Check(MathF.Abs(Quaternion.Dot(currentQ,cat.Turns[2]*twist)-1)<1e-5f);
}
Check(spin.Apply(currentQ,Quaternion.Identity)==twist);
spin.Apply(twist,cat.Turns[2]);
Check(spin.Apply(Quaternion.Identity,Quaternion.Identity)==Quaternion.Identity);
cat.Calculate(arc with {HideTail=true}, default, default, true);
Check(!cat.Curved && Array.TrueForAll(cat.Turns, t=>t==default));
cat.Calculate(default,default,default,true);
Check(Array.TrueForAll(cat.Delta, v=>v==default));
var shared = new Lengths(.026f,.005f,8.1f,15,.1f,-.01f,true,60);
var encoded = PresetFile.Encode(shared);
Check(PresetFile.Decode(encoded)==shared);
Check(PresetFile.Decode(PresetFile.Encode(default))==default);
foreach (var bad in new[] { "{}", "null", "{", encoded.Replace("XelaForma","Other"),
    encoded.Replace("\"Version\": 1","\"Version\": 2"), encoded.Replace("\"Curve\": 60","\"Curve\": 999"),
    encoded.Replace("\"Curve\": 60","\"Curve\": 10, \"Curve\": 60"),
    encoded.Replace("\"Settings\": {","\"Settings\": {\"Enabled\":true,"),
    encoded.Replace("\"HideTail\": true,","") })
{
    try { PresetFile.Decode(bad); Check(false); }
    catch (System.IO.InvalidDataException) { }
    catch (System.Text.Json.JsonException) { }
}
var tempFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid()+".json");
try
{
    PresetFile.Write(tempFile, shared, false);
    Check(PresetFile.Read(tempFile)==shared);
    try { PresetFile.Write(tempFile, default, false); Check(false); }
    catch(System.IO.IOException) { }
    Check(PresetFile.Read(tempFile)==shared);
    PresetFile.Write(tempFile, default, true);
    Check(PresetFile.Read(tempFile)==default);
    System.IO.File.WriteAllText(tempFile,new string(' ', 17000));
    try { PresetFile.Read(tempFile); Check(false); }
    catch(System.IO.InvalidDataException) { }
}
finally { System.IO.File.Delete(tempFile); }
// Simulate a pose editor re-emitting the extended legs with different
// orientations and rounding. Segment lengths must stay at 108.1%.
var legs28 = new Rig(["n_root","n_hara","j_sebo_b","j_asi_a_l","j_asi_b_l","j_asi_c_l","j_asi_d_l",
    "j_asi_a_r","j_asi_b_r","j_asi_c_r","j_asi_d_r"], [-1,0,1,1,3,4,5,1,7,8,9]);
float[] rest28 = [.42f,.38f,.10f];
var sample28 = new Sample();
var rot28 = new RotationSample();
var turn28 = Quaternion.CreateFromAxisAngle(Vector3.UnitX,.31f);
var input28 = Quaternion.Identity;
for (int frame=0; frame<=1000; ++frame)
{
    float pct = frame==1000 ? 0 : 8.1f;
    float previousScale = frame==0 ? 1 : 1.081f;
    Array.Clear(legs28.Points);
    Array.Clear(legs28.Delta);
    foreach (int first in new[]{3,7})
    {
        var axis = Vector3.Transform(-y,Quaternion.CreateFromAxisAngle(Vector3.UnitZ,(first==3?1:-1)*frame*.002f));
        for (int i=0;i<3;i++)
            legs28.Delta[first+i+1]=legs28.Delta[first+i]+axis*rest28[i]*previousScale+1e-7f*y;
    }
    Check(legs28.PreparePhotoLegs(pct));
    legs28.Calculate(new(0,0,pct,0),default,default,true);
    Vector3 Joint28(int j) => legs28.Points[j]+legs28.Delta[j];
    foreach (int first in new[]{3,7})
        for (int i=0;i<3;i++)
            Check(MathF.Abs(Vector3.Distance(Joint28(first+i),Joint28(first+i+1))-rest28[i]*(1+pct/100))<1e-5f);
    var written28 = sample28.ApplySource(y,.075f*y);
    Check(sample28.PhotoOriginal(written28+1e-6f*y)==y);
    input28 = rot28.Apply(input28,turn28,true);
    Check((input28-turn28).LengthSquared()<1e-10f);
    input28.X += 1e-6f;
}
Console.WriteLine("Xela Forma checks passed.");
