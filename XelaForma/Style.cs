using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
namespace XelaForma;
public sealed partial class Plugin
{
    private static readonly string BuildVersion=typeof(Plugin).Assembly.GetName().Version!.ToString();
    private bool notes,announced;
    private static Vector4 Color(int hex)=>new((hex>>16)/255f,((hex>>8)&255)/255f,(hex&255)/255f,1);
    private sealed class FormaStyle:IDisposable
    {
        int colors;
        void Set(ImGuiCol key,int hex){ImGui.PushStyleColor(key,Color(hex));colors++;}
        public FormaStyle()
        {
            Set(ImGuiCol.WindowBg,0x101011);Set(ImGuiCol.PopupBg,0x151514);
            Set(ImGuiCol.TitleBg,0x161514);Set(ImGuiCol.TitleBgActive,0x211D17);
            Set(ImGuiCol.Text,0xF3EEE5);Set(ImGuiCol.TextDisabled,0xABA59B);
            Set(ImGuiCol.Border,0x665334);Set(ImGuiCol.Separator,0x473B28);
            Set(ImGuiCol.FrameBg,0x272626);Set(ImGuiCol.FrameBgHovered,0x423A2D);Set(ImGuiCol.FrameBgActive,0x57462C);
            Set(ImGuiCol.CheckMark,0xFFD982);Set(ImGuiCol.SliderGrab,0xD9AE5B);Set(ImGuiCol.SliderGrabActive,0xFFE4A3);
            Set(ImGuiCol.Tab,0x262420);Set(ImGuiCol.TabHovered,0x64512E);Set(ImGuiCol.TabActive,0x514123);
            Set(ImGuiCol.TabUnfocused,0x262420);Set(ImGuiCol.TabUnfocusedActive,0x514123);
            Set(ImGuiCol.Header,0x423722);Set(ImGuiCol.HeaderHovered,0x59472B);Set(ImGuiCol.HeaderActive,0x715931);
            Set(ImGuiCol.Button,0x403724);Set(ImGuiCol.ButtonHovered,0x56482B);Set(ImGuiCol.ButtonActive,0x73572D);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding,6f);
            ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding,3f);
            ImGui.PushStyleVar(ImGuiStyleVar.GrabRounding,2f);
        }
        public void Dispose(){ImGui.PopStyleVar(3);ImGui.PopStyleColor(colors);}
    }
    private static void Heading(string text)
    {
        ImGui.PushStyleColor(ImGuiCol.Text,Color(0xE8C37C));
        try{ImGui.TextUnformatted(text);}finally{ImGui.PopStyleColor();}
    }
    private static bool GoldButton(string label)
    {
        ImGui.PushStyleColor(ImGuiCol.Text,Color(0x17130D));
        ImGui.PushStyleColor(ImGuiCol.Button,Color(0xDDB56D));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered,Color(0xF8D591));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive,Color(0xC49A52));
        try{return ImGui.Button(label);}finally{ImGui.PopStyleColor(4);}
    }
    private void DrawNotes()
    {
        bool visible=ImGui.Begin("What's new in Xela Forma###FormaNotes",ref notes,ImGuiWindowFlags.AlwaysAutoResize|ImGuiWindowFlags.NoCollapse);
        try
        {
            if(visible)
            {
                Heading("XELA  /  FORMA     "+BuildVersion);
                ImGui.Separator();
                Heading("WEAPONS");
                ImGui.TextUnformatted("Drawn weapons follow your hands as you adjust");
                ImGui.TextUnformatted("Spine B and leg length. Your height stays intact.");
                ImGui.TextUnformatted("Tracking starts on. Toggle it in Contact.");
                ImGui.TextUnformatted("Checks equipped and attached weapons.");
                ImGui.TextUnformatted("Contact shows weapons found, moved and offset.");
                ImGui.TextUnformatted("Sheathing restores weapon placement.");
                Heading("CONTACT");
                ImGui.TextUnformatted("Hands against hips adjusts arms and fingers.");
                ImGui.TextUnformatted("It pauses while your weapon is drawn.");
                ImGui.TextUnformatted("Front braids can follow the shape of your torso.");
                ImGui.TextUnformatted("Adjust both envelopes and save them in Contact.");
                ImGui.TextUnformatted("Both body contact options start off.");
                Heading("GPOSE AND MODEL CHANGES");
                ImGui.TextUnformatted("GPose carry includes weapon and contact edits.");
                ImGui.TextUnformatted("Forma resets tracking when your model changes.");
                Heading("INTERFACE");
                ImGui.TextUnformatted("Compact black-and-gold controls and tabs.");
                ImGui.TextUnformatted("Presets carry over. Contact saves separately.");
                ImGui.TextUnformatted("These notes open once per version.");
                ImGui.TextUnformatted("Reopen these notes in Settings > What's new.");
                ImGui.Separator();
                if(GoldButton("Got it")) notes=false;
            }
        }
        finally {ImGui.End();}
        if(!notes){announced=true;settings.SeenVersion=BuildVersion;Api.SavePluginConfig(settings);}
    }
}
