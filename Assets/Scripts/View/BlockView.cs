using UnityEngine;
using UnityEngine.UI;
using WordsBlocks.Core;

namespace WordsBlocks.View
{
    public sealed class BlockView : MonoBehaviour
    {
        private Image _background;
        private Image _glow;
        private Text _letter;

        public Block Block { get; private set; }
        public RectTransform Rect => (RectTransform)transform;

        public static BlockView Create(Transform parent, Block block, float size)
        {
            var rt = UiFactory.Rect($"Block_{block.Id}", parent);
            rt.sizeDelta = new Vector2(size, size);
            var view = rt.gameObject.AddComponent<BlockView>();

            view._glow = UiFactory.Image("Glow", rt, new Color(1f, 1f, 1f, 0f));
            view._glow.rectTransform.Stretch();
            view._glow.rectTransform.offsetMin = new Vector2(-8, -8);
            view._glow.rectTransform.offsetMax = new Vector2(8, 8);

            view._background = UiFactory.Image("Background", rt, Color.white);
            view._background.rectTransform.Stretch();

            view._letter = UiFactory.Text("Letter", rt, "", Mathf.RoundToInt(size * 0.55f), Color.white,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            view._letter.rectTransform.Stretch();
            var shadow = view._letter.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
            shadow.effectDistance = new Vector2(0f, -3f);

            view.Bind(block);
            return view;
        }

        public void Bind(Block block)
        {
            Block = block;
            name = $"Block_{block.Id}";
            _background.color = Palette.BlockColor(block.Color);
            _letter.text = block.Letter.ToString();
        }

        public void SetHighlight(bool on) => _glow.color = on ? Palette.Accent : new Color(1f, 1f, 1f, 0f);
    }
}
