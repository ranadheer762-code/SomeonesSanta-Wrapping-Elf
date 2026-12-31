using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SomeoneSanta.Phase07
{
    /// <summary>
    /// Builds a small runtime URP Volume profile (tone mapping, colour grading, gentle
    /// bloom and vignette) so the workshop keeps rich festive colour without blowing out.
    /// Cheap enough for integrated graphics: no depth-based effects, no SSAO, no motion blur.
    /// </summary>
    public class Phase07PostProcessing : MonoBehaviour
    {
        public Volume volume;
        public float postExposure;
        public float contrast = 10f;
        public float saturation = 10f;
        public float bloomThreshold = 1.05f;
        public float bloomIntensity = 0.28f;
        public float bloomScatter = 0.55f;
        public float vignetteIntensity = 0.22f;
        public float whiteBalanceTemperature = 4f;

        private VolumeProfile runtimeProfile;

        public VolumeProfile RuntimeProfile => runtimeProfile;

        private void Awake()
        {
            Apply();
        }

        private void OnDestroy()
        {
            if (runtimeProfile != null)
            {
                if (volume != null && volume.sharedProfile == runtimeProfile) volume.sharedProfile = null;
                Destroy(runtimeProfile);
            }
        }

        public void Apply()
        {
            if (volume == null) volume = GetComponent<Volume>();
            if (volume == null) volume = gameObject.AddComponent<Volume>();

            if (runtimeProfile == null)
            {
                runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                runtimeProfile.name = "Phase07RuntimeProfile";
                runtimeProfile.hideFlags = HideFlags.DontSave;

                var tone = runtimeProfile.Add<Tonemapping>(true);
                tone.mode.Override(TonemappingMode.ACES);

                var color = runtimeProfile.Add<ColorAdjustments>(true);
                color.postExposure.Override(postExposure);
                color.contrast.Override(contrast);
                color.saturation.Override(saturation);
                color.hueShift.Override(0f);
                color.colorFilter.Override(Color.white);

                var bloom = runtimeProfile.Add<Bloom>(true);
                bloom.threshold.Override(bloomThreshold);
                bloom.intensity.Override(bloomIntensity);
                bloom.scatter.Override(bloomScatter);
                bloom.highQualityFiltering.Override(false);

                var vignette = runtimeProfile.Add<Vignette>(true);
                vignette.intensity.Override(vignetteIntensity);
                vignette.smoothness.Override(0.5f);
                vignette.color.Override(new Color(0.05f, 0.02f, 0.07f));

                var wb = runtimeProfile.Add<WhiteBalance>(true);
                wb.temperature.Override(whiteBalanceTemperature);
                wb.tint.Override(0f);
            }

            volume.isGlobal = true;
            volume.priority = 10f;
            volume.weight = 1f;
            volume.blendDistance = 0f;
            volume.sharedProfile = runtimeProfile;
        }

        public string Describe()
        {
            if (runtimeProfile == null) return "no profile";
            return $"Tonemap=ACES contrast={contrast} saturation={saturation} exposure={postExposure} bloom={bloomIntensity:F2}/{bloomThreshold:F2} vignette={vignetteIntensity:F2} temp={whiteBalanceTemperature}";
        }
    }
}
