using UnityEngine;
using UnityEngine.UI;
using WordsBlocks.Core;

namespace WordsBlocks.View
{
    /// <summary>Плитка-«конфета»: глянцевая фигура цвета блока и белая буква с контуром.</summary>
    public sealed class BlockView : MonoBehaviour
    {
        private Image _background;
        private Image _glow;
        private Text _letter;
        private Outline _letterOutline;

        public Block Block { get; private set; }
        public RectTransform Rect => (RectTransform)transform;

        public static BlockView Create(Transform parent, Block block, float size)
        {
            var rt = UiFactory.Rect($"Block_{block.Id}", parent);
            rt.sizeDelta = new Vector2(size, size);
            var view = rt.gameObject.AddComponent<BlockView>();
            view.Build(rt, size);
            view.Bind(block);
            return view;
        }

        /// <summary>Плитка без блока одного цвета — для целевого слова и окна значения.</summary>
        public static BlockView CreateStatic(Transform parent, char letter, Color tileColor, Color letterColor, float size)
        {
            var rt = UiFactory.Rect($"Tile_{letter}", parent);
            rt.sizeDelta = new Vector2(size, size);
            var view = rt.gameObject.AddComponent<BlockView>();
            view.Build(rt, size);
            view.Bind(new Block(-1, letter, 0));
            view._background.sprite = CandyArt.Tile(tileColor);
            view._letter.color = letterColor;
            // На светлой плитке тёмная буква — контур не нужен (делаем его цвета плитки).
            view._letterOutline.effectColor = new Color(tileColor.r, tileColor.g, tileColor.b, 0f);
            return view;
        }

        private void Build(RectTransform rt, float size)
        {
            _glow = UiFactory.Image("Glow", rt, new Color(1f, 1f, 1f, 0f), false);
            _glow.sprite = CandyArt.SoftCircle;
            _glow.rectTransform.Stretch();
            _glow.rectTransform.offsetMin = new Vector2(-size * 0.3f, -size * 0.3f);
            _glow.rectTransform.offsetMax = new Vector2(size * 0.3f, size * 0.3f);

            // Спрайт плитки с запасом под тень — чуть больше клетки, чтобы фигура заполняла её.
            _background = UiFactory.Image("Tile", rt, Color.white, false);
            _background.rectTransform.Stretch();
            _background.rectTransform.offsetMin = new Vector2(-size * 0.06f, -size * 0.08f);
            _background.rectTransform.offsetMax = new Vector2(size * 0.06f, size * 0.04f);

            _letter = UiFactory.Text("Letter", rt, "", Mathf.RoundToInt(size * 0.5f), Color.white);
            _letter.rectTransform.Stretch();
            _letter.rectTransform.offsetMin = new Vector2(0f, size * 0.04f);
            _letterOutline = _letter.gameObject.AddComponent<Outline>();
            _letterOutline.effectDistance = new Vector2(Mathf.Max(2f, size * 0.025f), -Mathf.Max(2f, size * 0.025f));
            var shadow = _letter.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.3f);
            shadow.effectDistance = new Vector2(0f, -Mathf.Max(3f, size * 0.04f));
        }

        public void Bind(Block block)
        {
            Block = block;
            name = $"Block_{block.Id}";
            _background.sprite = CandyArt.Tile(block.Color);
            _letter.text = block.Letter.ToString();
            _letterOutline.effectColor = Color.Lerp(Palette.BlockColor(block.Color), Color.black, 0.55f);
        }

        public Color TileColor => Palette.BlockColor(Block.Color);

        public void SetHighlight(bool on) =>
            _glow.color = on ? new Color(Palette.Accent.r, Palette.Accent.g, Palette.Accent.b, 0.9f) : new Color(1f, 1f, 1f, 0f);
    }
}
