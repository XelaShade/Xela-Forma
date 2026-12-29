using System;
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
    private string status = "Disabled";

    public Plugin()
    {
        settings = Api.GetPluginConfig() as Settings ?? new Settings();
        settings.Amount = Extension.Clamp(settings.Amount);
        Commands.AddHandler("/xforma", new CommandInfo((_, _) => Toggle()) {
            HelpMessage = "Open Xela Forma torso controls"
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

    private unsafe void Update(float amount)
    {
        var actor = Objects.LocalPlayer;
        if (actor == null || !Client.IsLoggedIn) { status = "Waiting for login"; return; }
        if (Client.IsGPosing)
        {
            status = "Paused in GPose to protect manual edits";
            return;
        }
        var player = (GameObject*)actor.Address;
        if (player == null || player->DrawObject == null) { status = "Waiting for model"; return; }
        editor.Update((CharacterBase*)player->DrawObject, amount);
        status = editor.Status;
    }

    private nint OnRender(nint a, nint b, nint c, int d)
    {
        if (!fault && (settings.Enabled || applied))
        {
            try
            {
                Update(settings.Enabled ? settings.Amount : 0);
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
            ImGui.TextUnformatted("Torso extension   /   Local character");
            ImGui.Separator();
            if (ImGui.Checkbox("Enabled", ref settings.Enabled) && settings.Enabled) Start();
            if (fault) settings.Enabled = false;
            ImGui.SetNextItemWidth(240);
            ImGui.SliderFloat("Spine B", ref settings.Amount, 0f, Extension.Max, "%.3f");
            settings.Amount = Extension.Clamp(settings.Amount);
            ImGui.TextUnformatted(status);
            ImGui.TextUnformatted("Adds to Customize+. Set its Spine B offset to zero");
            ImGui.TextUnformatted("if you want only Forma's extension.");
            if (ImGui.Button("Save")) Api.SavePluginConfig(settings);
            ImGui.SameLine();
            if (ImGui.Button("Reset"))
            {
                settings.Enabled = false;
                settings.Amount = Extension.Default;
                Api.SavePluginConfig(settings);
            }
        }
        finally { ImGui.End(); }
    }

    public void Dispose()
    {
        Api.UiBuilder.Draw -= Draw;
        Api.UiBuilder.OpenConfigUi -= Toggle;
        Api.UiBuilder.OpenMainUi -= Toggle;
        Commands.RemoveHandler("/xforma");
        hook?.Disable();
        try { if (applied && !fault) Update(0); }
        finally { hook?.Dispose(); }
    }
}
