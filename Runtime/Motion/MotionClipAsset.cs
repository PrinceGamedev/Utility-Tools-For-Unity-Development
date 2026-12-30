using UnityEngine;

namespace UtilityTools.Motion
{
    /// <summary>A clip on its own, to play on things that are not made by <c>ui.build</c>: blocks, characters, existing screens.</summary>
    public sealed class MotionClipAsset : ScriptableObject
    {
        public MotionClip clip = new MotionClip();
        [Tooltip("Kept here so that their shaders are in the build.")]
        public Material lightMaterial, whiteMaterial;
    }
}
