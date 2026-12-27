using System.Collections.Generic;

using Microsoft.Xna.Framework.Input;

namespace ComposableUi
{
    public interface IKeyboardInputProvider
    {
        public IReadOnlyList<KeyboardEvent> KeyboardEvents { get; }

        public bool IsKeyDown(Keys key);

        public bool IsKeyPressed(Keys key);

        public bool IsKeyUp(Keys key);

        public readonly record struct KeyboardEvent(KeyboardEventType Type, Keys Key);

        public enum KeyboardEventType
        {
            KeyDown,
            KeyUp
        }
    }
}
