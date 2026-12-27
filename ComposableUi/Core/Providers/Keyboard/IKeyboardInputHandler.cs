using Microsoft.Xna.Framework.Input;

namespace ComposableUi
{
    public interface IKeyboardInputHandler
    {
        public void Handle(IKeyboardInputProvider keyboardInputProvider) { }

        public void OnKeyDown(Keys key) { }

        public void OnKeyUp(Keys key) { }
    }
}
