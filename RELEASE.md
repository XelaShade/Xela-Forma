## Xela Forma 0.3.0.0

Changes since 0.2.8.0

### Drawn weapons

- Drawn weapons follow hand movement from both Spine B and leg length adjustments. Drawing a weapon keeps your selected height.
- **Move drawn weapon with hands** starts enabled. Turn it off in Contact if you prefer the original placement.
- Contact shows how many weapon models Forma found and moved, the applied distance and the current tracking status. Forma checks equipped and attached models, including drawn weapons flagged as hidden.
- Forma tracks the local player and GPose copy separately, resets tracking when the model changes and restores its weapon adjustments on sheathing.

### Contact

- **Hands against hips** adjusts arm and finger placement near the hips. It pauses while a weapon is drawn to preserve the grip.
- **Front braids against torso** adjusts compatible front braids. Leave it off for other hairstyles.
- Both options start disabled. Tune the hip and chest envelopes, check the last processed pose and choose **Save contact settings**. Fit varies by body, hairstyle and pose.
- With **Carry proportions into GPose** enabled, weapon tracking and contact adjustments also apply to the GPose copy. The manual pause and Ktisis posing pause still apply.

### Interface and updates

- The compact black-and-gold window groups controls under Proportions, Contact and Settings.
- A changelog opens once per version after login outside GPose. Reopen it from **Settings → What's new**.
- Existing proportions and saved presets carry over. Contact settings are separate from exported proportion presets.

Update through **/xlplugins** and open **/xforma**. Disable any development copy before enabling the public plugin.
