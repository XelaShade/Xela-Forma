using System;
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
    public float Amount = Extension.Default;
    public float Neck, Legs, Tail;
    public Dictionary<string, Lengths> Presets = new();

    internal Lengths Snapshot() => new Lengths(Amount, Neck, Legs, Tail).Safe();
    internal void Load(Lengths values) => (Amount, Neck, Legs, Tail) = values.Safe();
}

public sealed class Plugin : IDalamudPlugin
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
    private bool open, applied, fault;
    private string name = "";
    private string? pendingDelete;
    private string status = "Disabled";

    public Plugin()
    {
        settings = Api.GetPluginConfig() as Settings ?? new Settings();
        settings.Load(settings.Snapshot());
        settings.Presets ??= new();
        Commands.AddHandler("/xforma", new CommandInfo((_, _) => Toggle()) {
            HelpMessage = "Open Xela Forma proportions and presets"
        });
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

    private unsafe bool Update(Lengths values)
    {
        var actor = Objects.LocalPlayer;
        if (actor == null || !Client.IsLoggedIn) { status = "Waiting for login"; return false; }
        if (Client.IsGPosing)
        {
            status = "Paused in GPose to protect manual edits";
            return false;
        }
        var player = (GameObject*)actor.Address;
        if (player == null || player->DrawObject == null) { status = "Waiting for model"; return false; }
        editor.Update((CharacterBase*)player->DrawObject, values);
        status = editor.Status;
        return true;
    }

    private nint OnRender(nint a, nint b, nint c, int d)
    {
        if (!fault && (settings.Enabled || applied))
        {
            try
            {
                if (Update(settings.Enabled ? settings.Snapshot() : default))
                    applied = settings.Enabled;
            }
            catch (Exception e)
            {
                fault = true;
                settings.Enabled = false;
                status = "Paused after an error. See /xllog.";
                Log.Error(e, "Xela Forma stopped processing poses");
            }
        }
        return hook!.Original(a, b, c, d);
    }

    private void Toggle() => open = !open;

    private void Draw()
    {
        if (!open) return;
        bool visible = ImGui.Begin("Xela Forma###XelaForma", ref open, ImGuiWindowFlags.AlwaysAutoResize);
        try
        {
            if (!visible) return;
            ImGui.TextUnformatted("Proportions   /   Local character");
            ImGui.Separator();
            if (ImGui.Checkbox("Enabled", ref settings.Enabled) && settings.Enabled) Start();
            if (fault) settings.Enabled = false;
            Slider("Spine B", ref settings.Amount, Extension.Max);
            Slider("Neck", ref settings.Neck, Lengths.NeckMax);
            Slider("Legs (%)", ref settings.Legs, Lengths.LegMax);
            Slider("Tail (%)", ref settings.Tail, Lengths.TailMax);
            ImGui.TextUnformatted(fault || settings.Enabled ? status : "Disabled");
            ImGui.TextUnformatted("Offsets add to Customize+. Avoid doubling the same edit.");
            if (ImGui.Button("Save settings")) Api.SavePluginConfig(settings);
            ImGui.SameLine();
            if (ImGui.Button("Zero all")) settings.Load(default);
            ImGui.SameLine();
            if (ImGui.Button("Reset"))
            {
                settings.Enabled = false;
                settings.Load(new(Extension.Default, 0, 0, 0));
                Api.SavePluginConfig(settings);
            }
            DrawPresets();
        }
        finally { ImGui.End(); }
    }

    private static void Slider(string label, ref float value, float max)
    {
        ImGui.SetNextItemWidth(240);
        ImGui.SliderFloat(label, ref value, 0f, max, max >= 1 ? "%.1f" : "%.3f");
        value = float.IsFinite(value) ? Math.Clamp(value, 0, max) : 0;
    }

    private void DrawPresets()
    {
        ImGui.Separator();
        ImGui.TextUnformatted("Presets   /   Four sliders only");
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
        if (ImGui.Button(exists ? "Overwrite preset" : "Save new preset"))
        {
            settings.Presets[key] = settings.Snapshot();
            pendingDelete = null;
            Api.SavePluginConfig(settings);
        }
        if (!exists) return;
        ImGui.SameLine();
        if (ImGui.Button(pendingDelete == key ? "Confirm delete" : "Delete"))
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
        try { if (applied && !fault) Update(default); }
        finally { hook?.Dispose(); }
    }
}
