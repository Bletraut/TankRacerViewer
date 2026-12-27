using System.Collections.Generic;

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ComposableUi
{
    using KeyboardEvent = IKeyboardInputProvider.KeyboardEvent;
    using KeyboardEventType = IKeyboardInputProvider.KeyboardEventType;

    public sealed class DefaultKeyboardInputProvider : IKeyboardInputProvider,
        IProviderLifecycle,
        IUpdateable
    {
        IReadOnlyList<KeyboardEvent> IKeyboardInputProvider.KeyboardEvents => _previousKeyboardEvents;

        private readonly GameWindow _gameWindow;

        private List<KeyboardEvent> _previousKeyboardEvents = [];
        private List<KeyboardEvent> _currentKeyboardEvents = [];

        private KeyboardState _previousKeyboardState;
        private KeyboardState _currentKeyboardState;

        public DefaultKeyboardInputProvider(GameWindow gameWindow) 
        {
            _gameWindow = gameWindow;
        }

        bool IKeyboardInputProvider.IsKeyDown(Keys key)
            => !_previousKeyboardState.IsKeyDown(key) && _currentKeyboardState.IsKeyDown(key);

        bool IKeyboardInputProvider.IsKeyPressed(Keys key)
            => _currentKeyboardState.IsKeyDown(key);

        bool IKeyboardInputProvider.IsKeyUp(Keys key)
            => _previousKeyboardState.IsKeyDown(key) && !_currentKeyboardState.IsKeyUp(key);

        void IUpdateable.Update(GameTime gameTime)
        {
            _previousKeyboardState = _currentKeyboardState;
            _currentKeyboardState = Keyboard.GetState();

            (_previousKeyboardEvents, _currentKeyboardEvents) = (_currentKeyboardEvents, _previousKeyboardEvents);
            _currentKeyboardEvents.Clear();
        }

        private void OnKeyDown(object sender, InputKeyEventArgs arguments)
        {
            _currentKeyboardEvents.Add(new KeyboardEvent(KeyboardEventType.KeyDown, arguments.Key));
        }

        private void OnKeyUp(object sender, InputKeyEventArgs arguments)
        {
            _currentKeyboardEvents.Add(new KeyboardEvent(KeyboardEventType.KeyUp, arguments.Key));
        }

        void IProviderLifecycle.OnAdded()
        {
            _gameWindow.KeyDown += OnKeyDown;
            _gameWindow.KeyUp += OnKeyUp;
        }

        void IProviderLifecycle.OnRemoved()
        {
            _gameWindow.KeyDown -= OnKeyDown;
            _gameWindow.KeyUp -= OnKeyUp;
        }
    }
}
