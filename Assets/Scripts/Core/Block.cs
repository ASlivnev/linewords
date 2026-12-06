namespace WordsBlocks.Core
{
    /// <summary>Кубик на поле: буква + индекс цвета.</summary>
    public sealed class Block
    {
        public int Id { get; }
        public char Letter { get; }
        public int Color { get; }

        public Block(int id, char letter, int color)
        {
            Id = id;
            Letter = letter;
            Color = color;
        }

        public override string ToString() => $"{Letter}{Color}";
    }
}
