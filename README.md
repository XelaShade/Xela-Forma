# Xela Forma

Adjust your FFXIV character’s torso, neck, legs and tail independently. Save named presets and optionally carry your proportions into GPose. Forma runs on your own character and works without Customize+ or Penumbra.

## Install with Dalamud

Copy this custom repository URL

```text
https://raw.githubusercontent.com/XelaShade/Xela-Forma/main/repo.json
```

1. Open `/xlsettings` → **Experimental** → **Custom Plugin Repositories**.
2. Paste the URL into the empty row. Click **+**, make sure it’s enabled, then **Save**.
3. Open `/xlplugins`, search for **Xela Forma** under **All Plugins**, and click **Install**.
4. Type `/xforma`, click **Zero all**, then enable Forma. Raise Spine B gradually and click **Save settings**.
5. For photos, open **Settings** and enable **Carry proportions into GPose**.

If you tested a development DLL, disable that copy before installing. The public build targets Dalamud API 15. This is an independent third-party plugin. Game updates may require a new build.

[Release notes](https://github.com/XelaShade/Xela-Forma/releases/tag/v0.2.8.0) · [Report a bug](https://github.com/XelaShade/Xela-Forma/issues)

When Ktisis reports that posing is active, Forma pauses edits to the GPose actor. Look for **GPose | Ktisis controls pose**. If your Ktisis version does not report its status, select **Settings → Pause Forma writes for this GPose** before enabling posing. This checkbox resets on exit.

## Share a preset

In `/xforma` choose a saved preset or adjust the sliders, then choose **Export JSON**. Send the resulting file to another player. Only the current proportions, tail placement, curve and visibility are included. Character names, the preset library, enablement and GPose preferences stay private.

Choose **Import JSON** to preview a file. Enable Forma to see it. Use **Undo import** to go back, **Save settings** to keep the current values or enter a name and click **Save new preset** to add it to your list. Importing does not replace saved presets. Files from other plugins are unsupported.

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

## Proportions and presets in 0.2

Existing Spine B settings carry over. New sliders start at zero. Use **Zero all** for a baseline, then try one slider at a time. Type a name and click **Save new preset**. Select a saved name to preview its saved values. Use **Save settings** to keep the preview on restart. Preset changes also save current settings. Reset keeps the preset library. Names are case-sensitive and cannot contain two consecutive hash signs.

- Neck adds up to 0.020 model units along the current neck-to-head direction. Check hair and collars when turning.
- Legs adds up to 10% to both hip-to-ankle chains. The pelvis and upper body rise together to compensate for the greater vertical reach. This estimate can slide or clip during movement, sitting and mounts.
- Tail adds up to 50% along the animated n_sippo_a through n_sippo_e chain. Height and Depth shift the whole chain with the pelvis. Positive values move up and back. The three race buttons preview starting points and show the tail. Fine-tune in side and rear views, then save a named preset. Reset position clears only height and depth. Older presets default to visible with zero offsets.
- **Curve (%)** softens sharp bends and lifts (+) or lowers (-) the animated tail. **Soften bend** previews +60%. **Reset curve** restores the original curve without changing height, depth or length. Old presets start at zero. Test the fit from the side as some tails have fixed geometry at their base.
- **Hide tail** folds the tail branch inside the pelvis at a tiny nonzero scale. **Show tail** restores the current animation, length and placement. Bone names and root markers can remain in pose tools. Meshes weighted to other bones may remain visible. Show the tail before editing its bones. Enable GPose carry to use these controls in photos. Unsupported chains are skipped.

Check each slider alone, in combination, after a redraw and with Customize+ enabled. Verify a named preset survives reload and that disabling restores the original pose. These controls are experimental.

## GPose preview in 0.2.2

Enable Forma and choose **Settings → Carry proportions into GPose**. The checkbox saves immediately along with current settings. Presets leave it unchanged. Forma follows the current sliders and tail visibility on the matching local GPose copy in slot 201. A missing or renamed copy can leave it waiting. Selecting another actor does not change the target.

Open `/xforma` inside GPose to check the status. **GPose 201 | Applied** means Forma found a supported skeleton and processed the current sliders. Verify the visible result by toggling carry off and on. The effect persists across render calls. Disabling carry restores only translations that still match Forma’s last writes. Posing tools may cache these positions, so save your pose before testing and watch for double offsets. Live compatibility is still under test.

Test Brio and Ktisis separately with a saved pose. Enter GPose, freeze for 30 seconds, turn the head and bend a knee. Switch targets, toggle the preview off and on, unfreeze and exit. Check for drift, jumps, lost edits, attachment gaps and changes to other actors. Repeat with Customize+ enabled.

### GPose tail length in 0.2.3

Start from an unfrozen pose. With tail extension active, Forma remembers the four segment lengths on the current rig and follows the live direction of each segment. Repeated freeze cycles should keep the same length. Set Tail to zero before manually changing segment lengths, then re-enable it to capture the new baseline. A redraw can rebuild the rig and reset the baseline. Overworld animation keeps its previous behavior.

### GPose hand test in 0.2.4

With Spine B at 0.050 and Legs at 8.5%, toggle Ktisis posing with hands clasped. Check each finger, rotate a joint, and toggle again. Forma now checks for an existing translation on rewritten hand joints before applying the lift. This heuristic can be ambiguous for manually translated joints. Compare with carry disabled in a fresh GPose session if distortion persists.
