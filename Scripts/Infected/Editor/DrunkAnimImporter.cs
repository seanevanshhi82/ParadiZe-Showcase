using UnityEditor;
using UnityEngine;

// First-time import settings for the Mixamo "Drunk" clips in Assets/-Infected/Animation/Drunk:
// Humanoid rig (avatar from the file) and looping clips, so they retarget onto the Stage 1 infected.
// Only runs when the file has no import settings yet, so later manual tweaks in the Inspector are kept.
public class DrunkAnimImporter : AssetPostprocessor
{
    const string Folder = "Assets/-Infected/Animation/Drunk/";

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Folder) || !assetImporter.importSettingsMissing) return;
        var mi = (ModelImporter)assetImporter;
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = true;
        mi.materialImportMode = ModelImporterMaterialImportMode.None;
    }

    void OnPreprocessAnimation()
    {
        if (!assetPath.StartsWith(Folder) || !assetImporter.importSettingsMissing) return;
        var mi = (ModelImporter)assetImporter;
        var clips = mi.defaultClipAnimations;
        foreach (var c in clips)
        {
            c.loopTime = true;
            c.lockRootRotation = true;            // bake rotation: keeps them facing straight ahead
            c.keepOriginalOrientation = true;
            c.lockRootHeightY = true;             // bake Y: no floating/sinking
            c.keepOriginalPositionY = true;
            c.keepOriginalPositionXZ = false;     // forward travel stays as root motion
        }
        mi.clipAnimations = clips;
    }
}
