using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using System.Numerics;
using XelaForma;
internal static class WeaponTests { internal static void Run(){
void Check(bool b){if(!b)throw new Exception("Failed");}
unsafe{
var body=new CharacterBase();var rig=new Skeleton();body.Skeleton=&rig;rig.Transform.Scale=new Vector3(1.2f);rig.Transform.Rotation=Quaternion.CreateFromAxisAngle(Vector3.UnitY,MathF.PI/2);
var weapon=new CharacterBase{Kind=CharacterBase.ModelType.Weapon};var axe=new Skeleton();weapon.Skeleton=&axe;axe.Owner=&weapon;
var actor=new Character();DrawObjectData* data=stackalloc DrawObjectData[2];data[0]=new(){Weapon=&weapon};data[1]=default;actor.DrawData.WeaponData=data;
var driver=new WeaponRender();var delta=new Vector3(.05f,.13f,0);var before=new Vector3(10,20,30);axe.Transform.Position=before;
{
string[] names=["root","n_hara","j_kosi","j_sebo_a","j_sebo_b","j_sebo_c","j_te_l","j_te_r","j_asi_a_l","j_asi_b_l","j_asi_c_l","j_asi_d_l","j_asi_a_r","j_asi_b_r","j_asi_c_r","j_asi_d_r"];
short[] parents=[-1,0,1,2,3,4,5,5,2,8,9,10,2,12,13,14];
var testRig=new Rig(names,parents);var grip=new WeaponGrip(names,parents);
for(int j=8;j<16;j++)testRig.Points[j]=Vector3.UnitY*(3-j%4)*(.8f/3);
rig.Transform.Scale=Vector3.One;
data[0].IsHidden=true;
foreach(float pct in new[]{0f,8.1f,10f}){
testRig.Calculate(new Lengths(.026f,0,pct,0),Vector3.Zero,Extension.Offset(Quaternion.CreateFromAxisAngle(Vector3.UnitZ,MathF.PI/2),.026f),true);
var shift=grip.Offset(testRig,true);
driver.Sync((nint)(&actor),&body,shift,grip.Offset(testRig,false));
Check(driver.Detail=="Drawn main (hidden flag)"); Console.WriteLine($"{pct}% {driver.Report} axe Y {(axe.Transform.Position.Y-before.Y)*1000:F1}");
Check(Math.Abs(axe.Transform.Position.Y-before.Y-.026f-.008f*pct)<.00001f);
}
driver.Sync((nint)(&actor),&body,default,default);
Check(axe.Transform.Position==before);data[0].IsHidden=false;rig.Transform.Scale=new Vector3(1.2f);
}
for(int i=0;i<1000;i++){
driver.Sync((nint)(&actor),&body,delta,delta);Check(driver.Count==1);
Check(Vector3.Distance(axe.Transform.Position,before+new Vector3(0,.156f,-.06f))<.00001f);
}
driver.Sync((nint)(&actor),&body,default,default);Check(axe.Transform.Position==before);
driver.Sync((nint)(&actor),&body,delta,delta);axe.Transform.Position=Vector3.One;
driver.Sync((nint)(&actor),&body,default,default);Check(axe.Transform.Position==Vector3.One);
var sword=new Skeleton();weapon.Skeleton=&sword;
driver.Sync((nint)(&actor),&body,delta,delta);Check(driver.Count==1&&sword.Transform.Position.Length()>.1f);
data[0].IsHidden=true;
driver.Sync((nint)(&actor),&body,delta,delta);Check(driver.Count==1&&sword.Transform.Position.Length()>.1f);
data[1]=new(){Weapon=&weapon};data[0].Weapon=null;
var spare=new CharacterBase{Kind=CharacterBase.ModelType.Weapon,Skeleton=&axe};
axe.Owner=&spare;data[0].Weapon=&spare;
driver.Sync((nint)(&actor),&body,delta,delta);Check(driver.Count==1&&axe.Transform.Position==Vector3.One);
driver.Sync((nint)(&actor),&body,default,default);Check(sword.Transform.Position==default);
data[1]=default;data[0].Weapon=&weapon;axe.Owner=&weapon;
weapon.Skeleton=&rig;driver.Sync((nint)(&actor),&body,delta,delta);Check(driver.Count==0&&rig.Transform.Position==default);
data[0]=default; weapon.Skeleton=&axe;axe.Transform.Position=before;
data[0].DrawData.DrawObject=&weapon;
driver.Sync((nint)(&actor),&body,delta,delta);Check(driver.Found==1&&driver.Count==1);
body.ChildObject=(FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Object*)(&weapon);
weapon.ParentObject=(FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Object*)(&body);
weapon.NextSiblingObject=body.ChildObject;data[0].IsHidden=true;
driver.Sync((nint)(&actor),&body,delta,delta);Check(driver.Found==1&&driver.Count==1);
Check(driver.Detail=="Attached");data[0]=default;
driver.Sync((nint)(&actor),&body,delta,delta);Check(driver.Found==1&&driver.Count==1&&driver.Detail=="Attached");
driver.Sync((nint)(&actor),&body,default,default);Check(axe.Transform.Position==before);
Console.WriteLine("Draw object, duplicate, circular child, attached-only and restore passed.");
Console.WriteLine("Mock weapon render: scale, yaw, 1000 repeated frames, sheathing, external rewrite, swap, hidden and shared body rig passed.");
}
}}
