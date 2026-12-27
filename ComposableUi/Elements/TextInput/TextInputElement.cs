using System;
using System.Diagnostics;
using System.Text;

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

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

        private bool HasSelection => _selectionAnchorTokenIndex != _selectionFocusTokenIndex;

        private readonly Element _textInputBoundsElement;
        private readonly PointerInputHandlerElement _pointerInputHandler;

        private readonly StringBuilder _stringBuilder = new();

        private int _selectionAnchorTokenIndex;
        private int _selectionFocusTokenIndex;

        private int _caretTokenIndex;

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
                && !HasSelection;

            CaretElement.IsEnabled = isVisible;
        }

        private void RefreshTextSelection()
        {
            var selectionAnchorOffset = TokenIndexToTextOffset(_selectionAnchorTokenIndex);
            var selectionFocusOffset = TokenIndexToTextOffset(_selectionFocusTokenIndex);

            var min = Math.Min(selectionAnchorOffset, selectionFocusOffset);
            var max = Math.Max(selectionAnchorOffset, selectionFocusOffset);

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

        private void InsertText(string text)
        {
            var oldTokenCount = TextElement.Tokens.Count;

            _stringBuilder.Insert(TokenIndexToTextOffset(_caretTokenIndex), text);
            TextElement.Text = _stringBuilder.ToString();

            _caretTokenIndex += TextElement.Tokens.Count - oldTokenCount;
        }

        private bool RemoveSelectedTextAndResetSelection()
        {
            if (!HasSelection)
                return false;

            var tokens = TextElement.Tokens;
            var oldTokensCount = tokens.Count;

            var isAnchorBeforeFocus = _selectionAnchorTokenIndex < _selectionFocusTokenIndex;

            var (startTokenIndex, endTokenIndex) = isAnchorBeforeFocus
                ? (_selectionAnchorTokenIndex, _selectionFocusTokenIndex)
                : (_selectionFocusTokenIndex, _selectionAnchorTokenIndex);

            var startIndex = tokens[startTokenIndex].StartIndex;
            var endIndex = endTokenIndex < tokens.Count
                ? tokens[endTokenIndex].StartIndex + Math.Max(0, tokens[endTokenIndex].Length - 1)
                : _stringBuilder.Length;

            _stringBuilder.Remove(startIndex, endIndex - startIndex);
            TextElement.Text = _stringBuilder.ToString();

            if (!isAnchorBeforeFocus)
                _caretTokenIndex += TextElement.Tokens.Count - oldTokensCount;

            _selectionAnchorTokenIndex = _caretTokenIndex;
            _selectionFocusTokenIndex = _selectionAnchorTokenIndex;

            return true;
        }

        public override void Rebuild(Vector2 size, bool excludeChildren)
        {
            base.Rebuild(size, excludeChildren);

            if (excludeChildren)
                return;

            var characterIndex = TextElement.FindNearestCharacterIndex(_caretTokenIndex);
            if (characterIndex < 0)
            {
                var spriteFont = TextElement.SpriteFont ?? Context?.Theme.DefaultSpriteFont;
                if (spriteFont is null)
                    return;

                CaretElement.Position = TextElement.Position - TextElement.PivotOffset;
                CaretElement.Size = CaretElement.Size with
                {
                    Y = spriteFont.LineSpacing
                };

                return;
            }

            ref readonly var character = ref TextElement.Characters[characterIndex];
            var isTrailing = _caretTokenIndex > character.TokenIndex;

            RefreshCaretPositionAndSize(character, isTrailing);
        }

        void IKeyboardInputHandler.Handle(IKeyboardInputProvider keyboardInputProvider)
        {
            var selectAll = _stringBuilder.Length > 0
                && (keyboardInputProvider.IsKeyPressed(Keys.LeftControl) || keyboardInputProvider.IsKeyPressed(Keys.RightControl))
                && keyboardInputProvider.IsKeyDown(Keys.A);
            if (selectAll)
            {
                _caretTokenIndex = 0;

                _selectionAnchorTokenIndex = 0;
                _selectionFocusTokenIndex = TextElement.Tokens.Count;

                RefreshTextSelection();
                RefreshCaretVisibility();
            }
        }

        private void OnPointerMove(PointerInputHandlerElement sender,
            PointerEvent pointerEvent)
        {
            if (pointerEvent.IsPrimaryButtonPressed)
            {
                if (_isTextInputBoundsActive)
                {
                    var characters = TextElement.Characters;
                    if (characters.Length <= 0)
                        return;

                    var characterLocation = TextElement.FindNearestVisibleCharacterLocation(pointerEvent.Position);
                    ref readonly var character = ref characters[characterLocation.CharacterIndex];

                    var tokenIndex = character.TokenIndex;
                    if (characterLocation.IsTrailingAtEndOfLine)
                        tokenIndex++;

                    _selectionFocusTokenIndex = tokenIndex;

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
            _isTextInputBoundsActive = IsPointInsideTextInputBounds(pointerEvent.Position);
            if (!_isTextInputBoundsActive)
                return;

            var characters = TextElement.Characters;
            if (characters.Length <= 0)
            {
                _caretTokenIndex = 0;
                _selectionAnchorTokenIndex = 0;
                _selectionFocusTokenIndex = 0;

                RefreshTextSelection();
                RefreshCaretVisibility();

                return;
            }

            var characterLocation = TextElement.FindNearestVisibleCharacterLocation(pointerEvent.Position);

            ref readonly var character = ref characters[characterLocation.CharacterIndex];

            var tokenIndex = character.TokenIndex;
            var shouldMoveToTrailingPosition = character.TokenType is not TokenType.LineBreak
                && characterLocation.IsTrailingAtEndOfLine;
            if (shouldMoveToTrailingPosition)
                tokenIndex++;

            _caretTokenIndex = tokenIndex;

            _selectionAnchorTokenIndex = _caretTokenIndex;
            _selectionFocusTokenIndex = _selectionAnchorTokenIndex;

            RefreshTextSelection();

            RefreshCaretPositionAndSize(character, shouldMoveToTrailingPosition);
            RefreshCaretVisibility();
        }

        private void OnFocusChanged(PointerInputHandlerElement sender,
            PointerFocusEvent pointerEvent)
        {
            ScrollView.Background.SpriteSource = pointerEvent.IsFocused
                ? BuiltInSprite.ActiveTextField
                : BuiltInSprite.TextField;
        }

        void ITextInputHandler.OnTextInput(string text)
        {
            if (!_isTextInputBoundsActive)
                return;

            var isCaretReturn = text.Length == 1
                && text[0] == '\r';
            if (isCaretReturn)
                text = "\n";

            RemoveSelectedTextAndResetSelection();
            InsertText(text);

            RefreshTextSelection();
            RefreshCaretVisibility();
        }

        void IKeyboardInputHandler.OnKeyDown(Keys key)
        {
            if (!_isTextInputBoundsActive)
                return;

            var tokens = TextElement.Tokens;

            var shouldRemoveCharacter = key is Keys.Back or Keys.Delete;
            if (shouldRemoveCharacter)
            {
                if (RemoveSelectedTextAndResetSelection())
                    return;

                _selectionAnchorTokenIndex = _caretTokenIndex;
                _selectionFocusTokenIndex = _selectionAnchorTokenIndex;

                var isDeleteKeyPressed = key is Keys.Delete;

                var canRemoveCharacter = isDeleteKeyPressed
                    ? _caretTokenIndex < tokens.Count
                    : _caretTokenIndex > 0;
                if (!canRemoveCharacter)
                    return;

                do
                {
                    _selectionFocusTokenIndex += isDeleteKeyPressed ? 1 : -1;
                }
                while (_selectionFocusTokenIndex > 0
                    && _selectionFocusTokenIndex < tokens.Count
                    && tokens[_selectionFocusTokenIndex].Length <= 0);

                RemoveSelectedTextAndResetSelection();

                RefreshTextSelection();
                RefreshCaretVisibility();
            }

            var shouldMoveCaret = key is Keys.Left or Keys.Right;
            if (shouldMoveCaret)
            {
                var isLeftKeyPressed = key is Keys.Left;

                int nextCaretTokenIndex;
                if (HasSelection)
                {
                    nextCaretTokenIndex = isLeftKeyPressed
                        ? Math.Min(_selectionAnchorTokenIndex, _selectionFocusTokenIndex)
                        : Math.Max(_selectionAnchorTokenIndex, _selectionFocusTokenIndex);
                }
                else
                {
                    nextCaretTokenIndex = _caretTokenIndex + (isLeftKeyPressed ? -1 : 1);
                }
                var nextCharacterIndex = TextElement.FindNearestCharacterIndex(nextCaretTokenIndex);
                if (nextCharacterIndex < 0)
                    return;

                var characters = TextElement.Characters;

                _caretTokenIndex = nextCaretTokenIndex;

                _selectionAnchorTokenIndex = _caretTokenIndex;
                _selectionFocusTokenIndex = _selectionAnchorTokenIndex;

                RefreshTextSelection();

                ref readonly var character = ref characters[nextCharacterIndex];
                var isTrailing = _caretTokenIndex >= tokens.Count;

                RefreshCaretPositionAndSize(character, isTrailing);
                RefreshCaretVisibility();
            }
        }
    }
}
