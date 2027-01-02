# Xela Forma

Adjust your FFXIV character’s torso, neck, legs and tail independently with `/xforma`. Changes apply only to your character. No custom body, Penumbra or Customize+ required.

## Install with Dalamud

Copy this custom repository URL

```text
https://raw.githubusercontent.com/XelaShade/Xela-Forma/main/repo.json
```

1. Open `/xlsettings` → **Experimental** → **Custom Plugin Repositories**.
2. Paste the URL into the empty row. Click **+**, make sure it’s enabled, then **Save**.
3. Open `/xlplugins`, search for **Xela Forma** under **All Plugins**, and click **Install**.
4. Open `/xforma`, enable Forma and adjust one slider at a time. Choose **Save settings** to keep your changes.

If you use Customize+, adjustments to the same bones add together. Start with the corresponding Forma sliders at zero.

## Contact

Drawn weapons follow your hands when you change Spine B or leg length. Open **Contact** to turn tracking off or check how far Forma moved a weapon.

Enable **Hands against hips** or **Front braids against torso** as needed. Adjust the hip and chest envelopes and choose **Save contact settings**. Hand contact pauses while weapons are drawn. Leave braid contact off for other hairstyles.

Open **Settings → What's new** to read the latest changes.

## Presets

Enter a name and choose **Save new preset**. Select a saved preset to preview it.

Use **Export JSON** to share your current proportions and tail settings. **Import JSON** previews a file without replacing saved presets. Choose **Undo import** to revert or **Save settings** to keep the changes.

## GPose

Enable **Settings → Carry proportions into GPose** to use your settings in photos. When Ktisis reports active posing, Forma pauses its edits. If the status does not change to **GPose | Ktisis controls pose**, turn on **Pause Forma writes for this GPose** before posing.

[Release notes](https://github.com/XelaShade/Xela-Forma/releases/latest) · [Report a bug](https://github.com/XelaShade/Xela-Forma/issues) · [Developer notes](DEVELOPMENT.md)
