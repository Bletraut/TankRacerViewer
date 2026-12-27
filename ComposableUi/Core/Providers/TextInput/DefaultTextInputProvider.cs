using System.Text;

using Microsoft.Xna.Framework;

namespace ComposableUi
{
    public sealed class DefaultTextInputProvider : ITextInputProvider,
        IProviderLifecycle,
        IUpdateable
    {
        public bool HasText => _previousBuffer.Length > 0;
        public string Text => _previousBuffer.ToString();

        private readonly GameWindow _gameWindow;

        private StringBuilder _previousBuffer = new();
        private StringBuilder _currentBuffer = new();

        public DefaultTextInputProvider(GameWindow gameWindow) 
        {
            _gameWindow = gameWindow;
        }

        void IUpdateable.Update(GameTime gameTime)
        {
            (_previousBuffer, _currentBuffer) = (_currentBuffer, _previousBuffer);
            _currentBuffer.Clear();
        }

        private void OnTextInput(object sender, TextInputEventArgs arguments)
        {
            _currentBuffer.Append(arguments.Character);
        }

        void IProviderLifecycle.OnAdded()
        {
            _gameWindow.TextInput += OnTextInput;
        }

        void IProviderLifecycle.OnRemoved()
        {
            _gameWindow.TextInput -= OnTextInput;
        }
    }
}
