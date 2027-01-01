namespace ComposableUi
{
    public readonly record struct RichTextToken(TokenType Type,
        int StartIndex, int Length);

    public enum TokenType
    {
        LetterOrDigit,
        Symbol,
        Whitespace,
        WordBreak,
        LineBreak
    }
}
