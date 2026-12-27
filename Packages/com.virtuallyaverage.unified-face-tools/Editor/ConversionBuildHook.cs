using System;
using UnityEngine;
using VRC.SDKBase.Editor.BuildPipeline;

namespace UnifiedFaceTools.Editor
{
    /// <summary>
    /// Puts the generated meshes on the copy of the avatar that the SDK builds. It runs before Pawlygon Face Tracking
    /// (-11500), NDMF and Modular Avatar (-11000) and VRCFury (-10000), so that they all see the new blendshapes.
    /// The avatar in the scene is not changed.
    /// </summary>
    internal sealed class ConversionBuildHook : IVRCSDKPreprocessAvatarCallback
    {
        public int callbackOrder => -12000;

        public bool OnPreprocessAvatar(GameObject avatarGameObject)
        {
            try
            {
                AvatarConversion.ApplyToCopy(avatarGameObject);
            }
            catch (Exception e)
            {
                // The avatar is still valid without the new blendshapes, so the build goes on. The error must be visible.
                Debug.LogError(AvatarConversion.LogPrefix + $"The conversion of '{avatarGameObject.name}' failed. The avatar is built without the generated blendshapes.");
                Debug.LogException(e);
            }
            return true;
        }
    }
}
