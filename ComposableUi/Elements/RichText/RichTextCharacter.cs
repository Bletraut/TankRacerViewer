using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ComposableUi
{
    public readonly record struct RichTextCharacter(int TokenIndex, TokenType TokenType,
        int LineIndex, Vector2 Position, float Width, Texture2D FontTexture, SpriteFont.Glyph Glyph);
}
