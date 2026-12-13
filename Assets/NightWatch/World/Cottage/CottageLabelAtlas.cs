using UnityEngine;

namespace NightWatch.World
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TextMesh), typeof(MeshRenderer))]
    public sealed class CottageLabelAtlas : MonoBehaviour
    {
        private static readonly int AtlasProperty = Shader.PropertyToID("_MainTex");

        private TextMesh _label;
        private MeshRenderer _renderer;
        private MaterialPropertyBlock _properties;

        private void OnEnable()
        {
            _label = GetComponent<TextMesh>();
            _renderer = GetComponent<MeshRenderer>();
            _properties ??= new MaterialPropertyBlock();

            Font.textureRebuilt += OnAtlasRebuilt;
            Font font = _label.font;
            if (font == null)
                return;

            if (font.dynamic)
                font.RequestCharactersInTexture(_label.text, _label.fontSize, _label.fontStyle);

            BindAtlas(font);
        }

        private void OnDisable()
        {
            Font.textureRebuilt -= OnAtlasRebuilt;
        }

        private void OnAtlasRebuilt(Font font)
        {
            if (font == _label.font)
                BindAtlas(font);
        }

        private void BindAtlas(Font font)
        {
            Texture atlas = font.material.mainTexture;
            if (atlas == null)
                return;

            // Unity may recreate the dynamic atlas after scene load or as glyphs are added.
            _renderer.GetPropertyBlock(_properties);
            _properties.SetTexture(AtlasProperty, atlas);
            _renderer.SetPropertyBlock(_properties);
        }
    }
}
