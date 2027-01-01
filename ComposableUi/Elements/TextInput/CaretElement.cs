using Microsoft.Xna.Framework;

namespace ComposableUi
{
    public sealed class CaretElement : Element,
        IDrawableElement
    {
        public const float DefaultBlinkInterval = 0.5f;

        public static readonly Vector2 DefaultSize = new(2, 20);
        public static readonly Color DefaultColor = Color.Black;

        public Color Color { get; set; }

        public float BlinkInterval { get; set; }

        private float _blinkTime;
        private bool _isVisible;

        public CaretElement(Vector2? size = default,
            Color? color = default,
            float blinkInterval = DefaultBlinkInterval) 
        {
            Size = size ?? DefaultSize;
            Color = color ?? DefaultColor;
            BlinkInterval = blinkInterval;

            Pivot = Alignment.TopLeft;
        }

        public void ResetBlink(bool isVisible)
        {
            _isVisible = isVisible;
            _blinkTime = 0;
        }

        void IDrawableElement.Draw(GameTime gameTime, IUiRenderer renderer)
        {
            _blinkTime += (float)gameTime.ElapsedGameTime.TotalSeconds;

            if (_blinkTime > BlinkInterval)
            {
                _isVisible = !_isVisible;
                _blinkTime = 0;
            }

            if (!_isVisible)
                return;

            renderer.DrawSprite(Sprite.WhitePixel, DrawMode.Simple,
                BoundingRectangle, ClipMask, Color);
        }
    }
}
