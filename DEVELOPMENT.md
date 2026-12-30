# Developer notes

## How it works

Forma locates `j_sebo_b` by name on the local human model. It rotates the slider offset into model space and translates that branch of the live pose. Descendants follow together. The plugin does not edit mesh files, change root scale or target other players. It pauses in GPose by default.

Customize+ coexistence is a design goal and needs live testing. The slider adds to the pose it receives. If your existing preset already extends Spine B, start Forma at zero or clear that one translation in a copy of the preset. Keep other adjustments. Forma does not edit or export your preset.

## Test checklist

- Use a separate test profile. Disable older skeleton experiments and torso bakes. Record a baseline with a fixed camera and feet visible.
- Check idle, walking, turning, gear changes, head attachments, zoning and character redraws. Look for stretching, clipping, drift and attachment gaps.
- Repeat with Customize+ loaded in both plugin orders, first with zero Spine B translation and then a small offset. Check that disabling Forma returns to the current Customize+ pose.
- Check entering and leaving GPose, disabling and unloading. If anything looks wrong disable Forma and redraw. A patch can invalidate native structures or the render signature. Do not distribute a build until tested.

## Development

Run `dotnet run --project Tests/Tests.csproj -c Release` to check the math without a game installation. Run `dotnet build XelaForma/XelaForma.csproj -c Release` with Dalamud development files installed. Native hooks require the matching game and Dalamud versions. Unit tests do not validate native memory access or hook order.

References include [Dalamud SamplePlugin](https://github.com/goatcorp/SamplePlugin), [FFXIVClientStructs](https://github.com/aers/FFXIVClientStructs), and the render entry identified in [Customize+](https://github.com/Aether-Tools/CustomizePlus/blob/44d25415b961e0bbba759d1508b6d06acef88d90/CustomizePlus/Core/Data/Constants.cs). This project contains no player exports or private scaler settings.
