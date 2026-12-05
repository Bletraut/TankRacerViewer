using Microsoft.Xna.Framework;

namespace ComposableUi
{
    public interface IDrawableElement
    {
        public void Draw(GameTime gameTime, IUiRenderer renderer);
    }
}
