using System.Numerics;
namespace FFXIVClientStructs.FFXIV.Client.Graphics.Scene
{
 public struct Transform{public Vector3 Position,Scale;public Quaternion Rotation;}
 public unsafe struct Skeleton{public Transform Transform;public CharacterBase* Owner;}
 public enum ObjectType{CharacterBase}
 public unsafe struct Object{public Object* ParentObject,NextSiblingObject;}
 public unsafe struct CharacterBase{public Object* ParentObject,NextSiblingObject,ChildObject;public ObjectType GetObjectType()=>ObjectType.CharacterBase;public enum ModelType{Human,Weapon}public ModelType Kind;public Skeleton* Skeleton;public ModelType GetModelType()=>Kind;}
 public unsafe struct DrawData{public CharacterBase* DrawObject;}
 public unsafe struct DrawObjectData{public DrawData DrawData;public CharacterBase* Weapon;public bool IsHidden;}
}
namespace FFXIVClientStructs.FFXIV.Client.Game.Character
{
 using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
 public unsafe struct Draw{public DrawObjectData* WeaponData;}
 public unsafe struct Character{public Draw DrawData;}
}
