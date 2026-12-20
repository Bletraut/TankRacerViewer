using System;
using System.Diagnostics;
using System.Text;

using Microsoft.Xna.Framework;

namespace ComposableUi
{
    public sealed class TextInputElement : ContainerElement,
        ITextInputHandler,
        IKeyboardInputHandler
    {
        public const float DefaultTextPaddings = 4;
        public const float DefaultMaskPaddings = 2;

        public string Text
        {
            get => _stringBuilder.ToString();
            set
            {
                if (!_stringBuilder.Equals(value))
                {
                    _stringBuilder.Clear();

                    if (!string.IsNullOrEmpty(value))
                        _stringBuilder.Append(value);

                    OnStateChanged();
                }
            }
        }

        public string PlaceholderText { get; set; }

        public ScrollViewElement ScrollView { get; }

        public RichTextElement TextElement { get; }
        public RichTextElement PlaceholderTextElement { get; }

        public CaretElement CaretElement { get; }

        private readonly Element _textInputBoundsElement;
        private readonly PointerInputHandlerElement _pointerInputHandler;

        private readonly StringBuilder _stringBuilder = new();

        private int _selectionAnchorOffset;
        private int _selectionFocusOffset;

        private int _caretTokenIndex;

        private bool _isTextChanged;
        private int _lastTokenCount;

        private bool _isTextInputBoundsActive;

        public TextInputElement(string text = default,
            string placeholderText = default,
            Color? textColor = default,
            Color? placeholderTextColor = default)
        {
            Text = text;
            PlaceholderText = placeholderText;

            TextElement = new RichTextElement(
                text: Text,
                textColor: textColor ?? Color.Black,
                sizeToTextHeight: true
            );

            CaretElement = new CaretElement();

            ScrollView = new ScrollViewElement(
                expandingContentWidthMode: ScrollViewElement.ExpandingMode.FillParent,
                content: new RowLayout(
                    leftPadding: DefaultTextPaddings,
                    rightPadding: DefaultTextPaddings,
                    topPadding: DefaultTextPaddings,
                    bottomPadding: DefaultTextPaddings,
                    sizeCrossAxisToContent: true,
                    expandChildrenMainAxis: true,
                    children: [
                        TextElement,
                        new LayoutElement(
                            ignoreLayout: true,
                            innerElement: CaretElement
                        )
                    ]
                )
            );

            _textInputBoundsElement = ScrollView.Background;
            ScrollView.Background.SpriteSource = BuiltInSprite.TextField;

            ScrollView.ContentClipMask.LeftPadding = DefaultMaskPaddings;
            ScrollView.ContentClipMask.RightPadding = DefaultMaskPaddings;
            ScrollView.ContentClipMask.TopPadding = DefaultMaskPaddings;
            ScrollView.ContentClipMask.BottomPadding = DefaultMaskPaddings;

            AddChild(new ExpandedElement(
                innerElement: ScrollView
            ));

            _pointerInputHandler = new PointerInputHandlerElement(
                blockInput: false
            );
            AddChild(new ExpandedElement(
                innerElement: _pointerInputHandler
            ));

            _pointerInputHandler.PointerMove += OnPointerMove;
            _pointerInputHandler.PointerLeave += OnPointerLeave;

            _pointerInputHandler.PointerDown += OnPointerDown;
            _pointerInputHandler.PointerUp += OnPointerUp;

            _pointerInputHandler.FocusChanged += OnFocusChanged;
        }

        private bool IsPointInsideTextInputBounds(Point point)
            => _textInputBoundsElement.BoundingRectangle.Contains(point);

        private void ResolvePointerCursor(Point position, IPointer pointer)
        {
            var cursor = IsPointInsideTextInputBounds(position)
                ? PointerCursor.IBeam
                : PointerCursor.Arrow;

            pointer.SetCursor(cursor);
        }

        private void RefreshCaretPositionAndSize(in RichTextCharacter character, bool isTrailing)
        {
            var position = character.Position - character.Glyph.Cropping.Location.ToVector2();
            if (isTrailing)
                position.X += character.Width;

            CaretElement.Position = TextElement.Position - TextElement.PivotOffset + position;
            CaretElement.Size = CaretElement.Size with
            {
                Y = TextElement.Lines[character.LineIndex].TypographicSize.Y
            };
        }

        private void RefreshCaretVisibility()
        {
            var isVisible = _isTextInputBoundsActive
                && _selectionAnchorOffset == _selectionFocusOffset;

            CaretElement.IsEnabled = isVisible;
        }

        private void RefreshTextSelection()
        {
            var min = Math.Min(_selectionAnchorOffset, _selectionFocusOffset);
            var max = Math.Max(_selectionAnchorOffset, _selectionFocusOffset);

            TextElement.SelectionStart = min;
            TextElement.SelectionLength = max - min;
        }

        private int TokenIndexToTextOffset(int index)
        {
            var tokens = TextElement.Tokens;

            return index < tokens.Count
                ? tokens[index].StartIndex
                : _stringBuilder.Length;
        }

        public override void Rebuild(Vector2 size, bool excludeChildren)
        {
            base.Rebuild(size, excludeChildren);

            if (excludeChildren)
                return;

            if (!_isTextChanged)
                return;

            _isTextChanged = false;

            var tokenDelta = TextElement.Tokens.Count - _lastTokenCount;
            _caretTokenIndex += tokenDelta;

            var characterIndex = TextElement.FindNearestCharacterIndex(_caretTokenIndex);
            if (characterIndex < 0)
                return;

            var characters = TextElement.Characters;

            var isLast = characterIndex == characters.Length - 1;
            ref readonly var character = ref characters[characterIndex];

            RefreshCaretPositionAndSize(character, isLast);
        }

        void IKeyboardInputHandler.Handle(IKeyboardInputProvider keyboardInputProvider)
        {
        }

        private void OnPointerMove(PointerInputHandlerElement sender,
            PointerEvent pointerEvent)
        {
            if (pointerEvent.IsPrimaryButtonPressed)
            {
                if (_isTextInputBoundsActive)
                {
                    var characterLocation = TextElement.FindNearestVisibleCharacterLocation(pointerEvent.Position);

                    var character = TextElement.Characters[characterLocation.CharacterIndex];

                    var tokenIndex = character.TokenIndex;
                    if (characterLocation.IsTrailingAtEndOfLine)
                        tokenIndex++;

                    _selectionFocusOffset = TokenIndexToTextOffset(tokenIndex);

                    RefreshTextSelection();

                    RefreshCaretVisibility();
                }

                return;
            }

            ResolvePointerCursor(pointerEvent.Position, pointerEvent.Pointer);
        }

        private void OnPointerLeave(PointerInputHandlerElement sender,
            PointerEvent pointerEvent)
        {
            if (pointerEvent.IsPrimaryButtonPressed)
                return;

            ResolvePointerCursor(pointerEvent.Position, pointerEvent.Pointer);
        }

        private void OnPointerDown(PointerInputHandlerElement sender,
            PointerEvent pointerEvent)
        {
            if (!IsPointInsideTextInputBounds(pointerEvent.Position))
                return;

            _isTextInputBoundsActive = true;

            var characterLocation = TextElement.FindNearestVisibleCharacterLocation(pointerEvent.Position);

            ref readonly var character = ref TextElement.Characters[characterLocation.CharacterIndex];

            var tokenIndex = character.TokenIndex;
            var shouldMoveToTrailingPosition = character.TokenType is not TokenType.LineBreak
                && characterLocation.IsTrailingAtEndOfLine;
            if (shouldMoveToTrailingPosition)
                tokenIndex++;

            _caretTokenIndex = tokenIndex;

            _selectionAnchorOffset = TokenIndexToTextOffset(_caretTokenIndex);
            _selectionFocusOffset = _selectionAnchorOffset;

            RefreshTextSelection();

            RefreshCaretPositionAndSize(character, shouldMoveToTrailingPosition);
            RefreshCaretVisibility();
        }

        private void OnPointerUp(PointerInputHandlerElement sender, PointerEvent arguments)
        {
            _isTextInputBoundsActive = false;
        }

        private void OnFocusChanged(PointerInputHandlerElement sender,
            PointerFocusEvent pointerEvent)
        {
            ScrollView.Background.SpriteSource = pointerEvent.IsFocused
                ? BuiltInSprite.ActiveTextField
                : BuiltInSprite.TextField;
        }

        void IKeyboardInputHandler.OnKeyDown()
        {
        }

        void IKeyboardInputHandler.OnKeyUp()
        {
        }

        void ITextInputHandler.OnTextInput(string text)
        {
            if (!_pointerInputHandler.IsFocused)
                return;

            if (!_isTextChanged)
            {
                _isTextChanged = true;
                _lastTokenCount = TextElement.Tokens.Count;
            }

            _stringBuilder.Insert(TokenIndexToTextOffset(_caretTokenIndex), text);

            TextElement.Text = _stringBuilder.ToString();
        }
    }
}
