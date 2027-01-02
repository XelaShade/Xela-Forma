using System;
using System.IO;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Interface.ImGuiFileDialog;
using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using Dalamud.Configuration;
using Dalamud.Game.Command;
using Dalamud.Hooking;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;

namespace XelaForma;

[Serializable]
public sealed class Settings : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public bool Enabled;
    public bool MoveDrawnWeapon=true;
    public string SeenVersion="";
    public bool HipContact, BraidContact;
    public float HipSize = 1f, ChestSize = 1f;
    public bool CarryIntoGPose;
    public float Amount = Extension.Default;
    public float Neck, Legs, Tail, TailHeight, TailDepth, Curve;
    public bool HideTail;
    public Dictionary<string, Lengths> Presets = new();

    internal Lengths Snapshot() => new Lengths(Amount, Neck, Legs, Tail, TailHeight, TailDepth, HideTail, Curve).Safe();
    internal void Load(Lengths values) => (Amount, Neck, Legs, Tail, TailHeight, TailDepth, HideTail, Curve) = values.Safe();
}

public sealed partial class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface Api { get; private set; } = null!;
    [PluginService] internal static ICommandManager Commands { get; private set; } = null!;
    [PluginService] internal static IObjectTable Objects { get; private set; } = null!;
    [PluginService] internal static IClientState Client { get; private set; } = null!;
    [PluginService] internal static IGameInteropProvider Interop { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    // Render entry also used by Aether-Tools/CustomizePlus (Core/Data/Constants.cs).
    private const string Signature = "E8 ?? ?? ?? ?? 48 81 C3 ?? ?? ?? ?? BF ?? ?? ?? ?? 33 ED";
    private delegate nint Render(nint a, nint b, nint c, int d);
    private Hook<Render>? hook;
    private readonly Settings settings;
    private readonly PoseEditor editor = new();
    private readonly PoseEditor photo = new(photoMode: true);
    // Penumbra.GameData.Enums.ScreenActor.GPosePlayer
    private const int PhotoSlot = 201;
    private readonly Dalamud.Plugin.Ipc.ICallGateSubscriber<bool> posing;
    private readonly WeaponRender liveWeapons=new(),photoWeapons=new();
    private nint photoOwner, photoModel;
    private bool open, applied, fault, pausePhoto;
    private readonly Func<bool> queryPosing;
    private readonly FileDialogManager files = new();
    private string fileMessage = "";
    private string? replacePath;
    private Lengths exportValues;
    private Lengths? previous;
    private string name = "";
    private string? pendingDelete;
    private string status = "Disabled";

    public Plugin()
    {
        posing = Api.GetIpcSubscriber<bool>("Ktisis.IsPosing");
        queryPosing = () => posing.InvokeFunc();
        settings = Api.GetPluginConfig() as Settings ?? new Settings();
        settings.Load(settings.Snapshot());
        settings.Presets ??= new();
        Commands.AddHandler("/xforma", new CommandInfo((_, _) => Toggle()) {
            HelpMessage = "Open Xela Forma proportions and presets"
        });
        Api.UiBuilder.DisableGposeUiHide = true;
        Api.UiBuilder.Draw += Draw;
        Api.UiBuilder.OpenConfigUi += Toggle;
        Api.UiBuilder.OpenMainUi += Toggle;
        if (settings.Enabled) Start();
    }

    private void Start()
    {
        if (hook != null || fault) return;
        try
        {
            hook = Interop.HookFromSignature<Render>(Signature, OnRender);
            hook.Enable();
            status = "Waiting for a render frame";
        }
        catch (Exception e)
        {
            fault = true;
            settings.Enabled = false;
            status = "Hook unavailable. Check /xllog for details.";
            Log.Error(e, "Unable to start Xela Forma");
        }
    }

    private nint liveActor,liveModel;
    private void ForgetLive()
    {
        liveActor=liveModel=0;
        editor.Clear();
        liveWeapons.Clear();
    }

    private unsafe bool Update(Lengths values, bool contacts = false)
    {
        var actor = Objects.LocalPlayer;
        if (actor == null || !Client.IsLoggedIn) { ForgetLive(); status = "Waiting for login"; return false; }
        var player = (GameObject*)actor.Address;
        if (player == null || player->DrawObject == null || player->DrawObject->GetObjectType()!=FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType.CharacterBase)
        {
            status = "Waiting for model";
            return false;
        }
        if (liveActor!=actor.Address || liveModel!=(nint)player->DrawObject)
        {
            ForgetLive();
            liveActor=actor.Address;
            liveModel=(nint)player->DrawObject;
        }
        editor.Update((CharacterBase*)player->DrawObject, values, contacts ? settings : null, (actor.StatusFlags & StatusFlags.WeaponOut)!=0);
        liveWeapons.Sync(actor.Address,(CharacterBase*)player->DrawObject,editor.MainDelta,editor.OffDelta);
        status = editor.Status;
        return true;
    }

    private void ForgetPhoto()
    {
        photoOwner = photoModel = 0;
        photo.Clear();
        photoWeapons.Clear();
    }

    private unsafe void UpdatePhoto(bool enable)
    {
        if (!enable && photoOwner == 0) { status = "Paused in GPose"; return; }
        // Leave the captured pose alone, including the tail rotations and scales.
        // Retain our history so unfreezing the same buffer cannot stack changes.
        try
        {
            if (PhotoPolicy.YieldPose(pausePhoto, posing.HasFunction, queryPosing))
            {
                status = pausePhoto ? "GPose | Manually paused" : "GPose | Ktisis controls pose";
                return;
            }
        }
        catch (Exception)
        {
            status = "GPose | Ktisis unavailable, paused";
            return;
        }
        var copy = Objects[PhotoSlot];
        if (copy == null || copy.Address == 0 || copy.ObjectIndex != PhotoSlot)
        {
            status = "GPose 201 | Waiting for actor";
            return;
        }
        var model = (CharacterBase*)((GameObject*)copy.Address)->DrawObject;
        if (model == null || model->GetObjectType()!=FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType.CharacterBase || model->GetModelType()!=CharacterBase.ModelType.Human) { status = "GPose 201 | Waiting for model"; return; }
        if (photoOwner != 0 && (photoOwner != copy.Address || photoModel != (nint)model))
            ForgetPhoto();

        if (!enable)
        {
            if (photoOwner != 0) { photo.RestorePhoto(model); photoWeapons.Sync(copy.Address,model,default,default); }
            ForgetPhoto();
            status = "Paused in GPose";
            return;
        }
        var local = Objects.LocalPlayer;
        if (local == null) { status = "GPose | Waiting for local player"; return; }
        if (!PhotoPolicy.Match(copy.ObjectIndex, PhotoSlot, local.Name.TextValue, copy.Name.TextValue))
        {
            if (photoOwner != 0) { photo.RestorePhoto(model); photoWeapons.Sync(copy.Address,model,default,default); }
            ForgetPhoto();
            status = "GPose 201 | Player name mismatch";
            return;
        }

        photoOwner = copy.Address;
        photoModel = (nint)model;
        // Keep the offset through skeleton finalization. Sample tracks our last
        // write so a frozen pose is always recomputed from the original position.
        photo.Update(model, settings.Snapshot(), settings, copy is ICharacter character && (character.StatusFlags & StatusFlags.WeaponOut)!=0);
        photoWeapons.Sync(copy.Address,model,photo.MainDelta,photo.OffDelta);
        status = photo.Status == "Active" ? "GPose 201 | Applied" : photo.Status;
    }

    private void StopAfterError(Exception e)
    {
        fault = true;
        settings.Enabled = false;
        status = "Paused after an error. See /xllog.";
        Log.Error(e, "Xela Forma stopped processing poses");
    }

    private nint OnRender(nint a, nint b, nint c, int d)
    {
        if (!fault && (settings.Enabled || applied || photoOwner != 0))
        {
            try
            {
                if (Client.IsGPosing)
                    UpdatePhoto(settings.Enabled && settings.CarryIntoGPose);
                else
                {
                    pausePhoto = false;
                    if (photoOwner != 0) ForgetPhoto();
                    if (Update(settings.Enabled ? settings.Snapshot() : default, settings.Enabled))
                        applied = settings.Enabled;
                }
            }
            catch (Exception e) { StopAfterError(e); }
        }
        return hook!.Original(a, b, c, d);
    }

    private void Toggle() => open = !open;

    private void Draw()
    {
        if(Client.IsLoggedIn && !Client.IsGPosing && !announced && settings.SeenVersion!=BuildVersion) notes=true;
        if(!open && !notes)return;
        if(open)files.Draw();
        using var style=new FormaStyle();
        if(notes)DrawNotes();
        if(!open)return;
        bool visible = ImGui.Begin("Xela Forma###XelaForma", ref open, ImGuiWindowFlags.AlwaysAutoResize);
        try
        {
            if (!visible) return;
            Heading("XELA  /  FORMA     "+BuildVersion);
            ImGui.Separator();
            if (ImGui.Checkbox("Enabled", ref settings.Enabled) && settings.Enabled) Start();
            if (fault) settings.Enabled = false;
            ImGui.SameLine(); ImGui.TextUnformatted(fault || settings.Enabled ? status : "Disabled");
            if (!ImGui.BeginTabBar("FormaTabs")) return;
            try
            {
                if (ImGui.BeginTabItem("Proportions"))
                {
                    try { DrawProportions(); }
                    finally { ImGui.EndTabItem(); }
                }
                if (ImGui.BeginTabItem("Contact"))
                {
                    try
                    {
                        Heading("WEAPON");
                        var target = Client.IsGPosing ? photo : editor;
                        ImGui.Checkbox("Move drawn weapon with hands",ref settings.MoveDrawnWeapon);
                        var weapons=Client.IsGPosing ? photoWeapons : liveWeapons;
                        if(target.Protecting) { ImGui.TextUnformatted(weapons.Report); ImGui.TextUnformatted(weapons.Detail); }
                        ImGui.TextUnformatted(target.GripStatus);
                        ImGui.Separator(); Heading("BODY CONTACT");
                        ImGui.Checkbox("Hands against hips", ref settings.HipContact);
                        Slider("Hip envelope", ref settings.HipSize, 1.35f, .7f);
                        ImGui.Checkbox("Front braids against torso", ref settings.BraidContact);
                        Slider("Chest envelope", ref settings.ChestSize, 1.35f, .7f);
                        ImGui.TextUnformatted("For front braids only. Disable with other hair.");
                        var last = (Client.IsGPosing ? photo : editor).LastContact;
                        if (settings.Enabled && last != null)
                        {
                            ImGui.TextUnformatted("Last processed pose");
                            if (settings.HipContact && !target.Protecting) { ImGui.TextUnformatted("Hands  " + last.Report(false)); ImGui.TextUnformatted(last.FingerReport); }
                            if (settings.BraidContact) ImGui.TextUnformatted("Braids  " + last.Report(true));
                        }
                        if (GoldButton("Save contact settings")) Api.SavePluginConfig(settings);
                    }
                    finally { ImGui.EndTabItem(); }
                }
                if (ImGui.BeginTabItem("Settings"))
                {
                    try
                    {
                        if (GoldButton("What's new")) notes=true;
                        if (ImGui.Checkbox("Carry proportions into GPose", ref settings.CarryIntoGPose))
                            Api.SavePluginConfig(settings);
                        ImGui.TextUnformatted("Pauses pose edits while Ktisis posing is enabled.");
                        if (Client.IsGPosing)
                            ImGui.Checkbox("Pause Forma writes for this GPose", ref pausePhoto);
                        ImGui.TextUnformatted("Turn off if a posing tool already includes the offsets.");
                    }
                    finally { ImGui.EndTabItem(); }
                }
            }
            finally { ImGui.EndTabBar(); }
        }
        finally { ImGui.End(); }
    }

    private void DrawProportions()
    {
        Heading("BODY");
        Slider("Spine B", ref settings.Amount, Extension.Max);
        Slider("Neck", ref settings.Neck, Lengths.NeckMax);
        Slider("Legs (%)", ref settings.Legs, Lengths.LegMax);
        ImGui.Separator();
        Heading("TAIL");
        if (GoldButton(settings.HideTail ? "Show tail" : "Hide tail"))
            settings.HideTail = !settings.HideTail;
        ImGui.SameLine();
        if (GoldButton("Reset position")) settings.TailHeight = settings.TailDepth = 0;
        Slider("Tail (%)", ref settings.Tail, Lengths.TailMax);
        Slider("Height (+ up)", ref settings.TailHeight, Lengths.Travel, -Lengths.Travel);
        Slider("Depth (+ back)", ref settings.TailDepth, Lengths.Travel, -Lengths.Travel);
        Slider("Curve (%)", ref settings.Curve, 100, -100);
        if (GoldButton("Soften bend")) settings.Curve = 60;
        ImGui.SameLine();
        if (GoldButton("Reset curve")) settings.Curve = 0;
        ImGui.SameLine();
        ImGui.TextUnformatted("+ lift / - lower");
        ImGui.TextUnformatted("Try a starting position");
        if (GoldButton("Miqo'te")) SetTail(.055f, .010f);
        ImGui.SameLine();
        if (GoldButton("Au Ra")) SetTail(.055f, .008f);
        ImGui.SameLine();
        if (GoldButton("Hrothgar")) SetTail(.075f, .035f);
        ImGui.Separator();
        ImGui.TextUnformatted("Offsets add to Customize+. Avoid doubling the same edit.");
        if (GoldButton("Save settings")) Api.SavePluginConfig(settings);
        ImGui.SameLine();
        if (GoldButton("Zero all")) settings.Load(default);
        ImGui.SameLine();
        if (GoldButton("Reset"))
        {
            settings.Enabled = false;
            settings.Load(new(Extension.Default, 0, 0, 0));
            Api.SavePluginConfig(settings);
        }
        DrawSharing();
        DrawPresets();
    }

    private void SetTail(float height, float depth)
    {
        settings.TailHeight = height;
        settings.TailDepth = depth;
        settings.HideTail = false;
    }

    private static void Slider(string label, ref float value, float max, float min = 0)
    {
        ImGui.SetNextItemWidth(240);
        ImGui.SliderFloat(label, ref value, min, max, min == .7f ? "%.2f" : max >= 1 ? "%.1f" : "%.3f");
        value = float.IsFinite(value) ? Math.Clamp(value, min, max) : 0;
    }

    private void Export(string path, bool replace)
    {
        replacePath = null;
        try
        {
            if (!path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) path += ".json";
            if (!replace && File.Exists(path))
            {
                replacePath = path;
                fileMessage = "Replace " + Path.GetFileName(path) + "?";
                return;
            }
            PresetFile.Write(path, exportValues, replace);
            fileMessage = "Exported " + Path.GetFileName(path);
        }
        catch (Exception) { fileMessage = "Could not save. Try a different filename or folder."; }
    }

    private void DrawSharing()
    {
        ImGui.Separator();
        if (GoldButton("Export JSON"))
        {
            replacePath = null;
            fileMessage = "";
            exportValues = settings.Snapshot();
            files.SaveFileDialog("Export Xela Forma preset", ".json", "XelaForma.json", ".json",
                (ok, path) => { if (ok) Export(path, false); });
        }
        ImGui.SameLine();
        if (GoldButton("Import JSON"))
        {
            replacePath = null;
            fileMessage = "";
            files.OpenFileDialog("Import Xela Forma preset", ".json", (ok, path) =>
            {
                if (!ok) return;
                try
                {
                    var values = PresetFile.Read(path);
                    previous = settings.Snapshot();
                    settings.Load(values);
                    pendingDelete = null;
                    name = "";
                    fileMessage = "Preview loaded. Use Save settings to keep it.";
                }
                catch (Exception) { fileMessage = "Cannot read this file as a Forma v1 preset."; }
            });
        }
        if (previous is { } before)
        {
            ImGui.SameLine();
            if (GoldButton("Undo import"))
            {
                settings.Load(before);
                previous = null;
                replacePath = null;
                fileMessage = "Restored previous sliders. Save settings to keep them.";
            }
        }
        if (fileMessage.Length > 0) ImGui.TextUnformatted(fileMessage);
        if (replacePath is { } target)
        {
            if (GoldButton("Confirm replace")) Export(target, true);
            ImGui.SameLine();
            if (GoldButton("Cancel replace")) { replacePath = null; fileMessage = ""; }
        }
    }

    private void DrawPresets()
    {
        ImGui.Separator();
        ImGui.TextUnformatted("Presets   /   Proportions and tail visibility");
        ImGui.SetNextItemWidth(240);
        if (ImGui.BeginCombo("Saved", "Select to preview"))
        {
            try
            {
                foreach (var entry in settings.Presets)
                {
                    if (!ImGui.Selectable(entry.Key)) continue;
                    name = entry.Key;
                    pendingDelete = null;
                    settings.Load(entry.Value);
                }
            }
            finally { ImGui.EndCombo(); }
        }
        ImGui.SetNextItemWidth(240);
        if (ImGui.InputText("Name", ref name, 64)) pendingDelete = null;
        string key = name.Trim();
        if (key.Length == 0 || key.Contains("##")) return;
        bool exists = settings.Presets.ContainsKey(key);
        if (GoldButton(exists ? "Overwrite preset" : "Save new preset"))
        {
            settings.Presets[key] = settings.Snapshot();
            pendingDelete = null;
            Api.SavePluginConfig(settings);
        }
        if (!exists) return;
        ImGui.SameLine();
        if (GoldButton(pendingDelete == key ? "Confirm delete" : "Delete"))
        {
            if (pendingDelete != key) { pendingDelete = key; return; }
            settings.Presets.Remove(key);
            pendingDelete = null;
            name = "";
            Api.SavePluginConfig(settings);
        }
    }

    public void Dispose()
    {
        Api.UiBuilder.Draw -= Draw;
        Api.UiBuilder.OpenConfigUi -= Toggle;
        Api.UiBuilder.OpenMainUi -= Toggle;
        Commands.RemoveHandler("/xforma");
        hook?.Disable();
        try
        {
            if (Client.IsGPosing && photoOwner != 0) UpdatePhoto(false);
            if (applied && !fault && !Client.IsGPosing) Update(default);
        }
        finally { hook?.Dispose(); }
    }
}

