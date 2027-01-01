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
        private int _anchorCaretTokenIndex;

        private bool _isTextInputBoundsPressed;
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

            RefreshCaretVisibility();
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

        private bool TryFindNextNonWordBreakTokenIndex(int startTokenIndex, bool searchBackward,
            out int nextTokenIndex)
        {
            nextTokenIndex = startTokenIndex;

            var tokens = TextElement.Tokens;

            while (true)
            {
                nextTokenIndex += searchBackward ? -1 : 1;
                
                var isOutOfRange = nextTokenIndex < 0 || nextTokenIndex >= tokens.Count;
                if (isOutOfRange)
                    return false;

                if (tokens[nextTokenIndex].Type is not TokenType.WordBreak)
                    break;
            }

            return true;
        }

        private void InsertText(string text)
        {
            var oldTokenCount = TextElement.Tokens.Count;

            _stringBuilder.Insert(TokenIndexToTextOffset(_caretTokenIndex), text);
            TextElement.Text = _stringBuilder.ToString();

            _caretTokenIndex += TextElement.Tokens.Count - oldTokenCount;
            _anchorCaretTokenIndex = _caretTokenIndex;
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
            {
                _caretTokenIndex += TextElement.Tokens.Count - oldTokensCount;
                _anchorCaretTokenIndex = _caretTokenIndex;
            }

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
                _anchorCaretTokenIndex = _caretTokenIndex;

                _selectionAnchorTokenIndex = _caretTokenIndex;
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
                if (_isTextInputBoundsPressed)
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
            _isTextInputBoundsPressed = IsPointInsideTextInputBounds(pointerEvent.Position);
            if (!_isTextInputBoundsPressed)
                return;

            _isTextInputBoundsActive |= _isTextInputBoundsPressed;

            var characters = TextElement.Characters;
            if (characters.Length <= 0)
            {
                _caretTokenIndex = 0;
                _anchorCaretTokenIndex = _caretTokenIndex;

                _selectionAnchorTokenIndex = _caretTokenIndex;
                _selectionFocusTokenIndex = _selectionAnchorTokenIndex;

                RefreshTextSelection();

                RefreshCaretVisibility();
                CaretElement.ResetBlink(true);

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
            _anchorCaretTokenIndex = _caretTokenIndex;

            _selectionAnchorTokenIndex = _caretTokenIndex;
            _selectionFocusTokenIndex = _selectionAnchorTokenIndex;

            RefreshTextSelection();

            RefreshCaretPositionAndSize(character, shouldMoveToTrailingPosition);
            RefreshCaretVisibility();
            CaretElement.ResetBlink(true);
        }

        private void OnPointerUp(PointerInputHandlerElement sender,
            PointerEvent pointerEvent)
        {
            _isTextInputBoundsPressed = false;
        }

        private void OnFocusChanged(PointerInputHandlerElement sender,
            PointerFocusEvent pointerEvent)
        {
            if (!pointerEvent.IsFocused)
                _isTextInputBoundsActive = false;

            ScrollView.Background.SpriteSource = pointerEvent.IsFocused
                ? BuiltInSprite.ActiveTextField
                : BuiltInSprite.TextField;

            RefreshCaretVisibility();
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
            CaretElement.ResetBlink(true);
        }

        void IKeyboardInputHandler.OnKeyDown(Keys key)
        {
            if (!_isTextInputBoundsActive)
                return;

            var tokens = TextElement.Tokens;
            var characters = TextElement.Characters;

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

                if (!TryFindNextNonWordBreakTokenIndex(_selectionAnchorTokenIndex, !isDeleteKeyPressed,
                    out _selectionFocusTokenIndex))
                {
                    _selectionFocusTokenIndex = isDeleteKeyPressed 
                        ? tokens.Count - 1 
                        : 0;
                }

                RemoveSelectedTextAndResetSelection();

                RefreshTextSelection();

                RefreshCaretVisibility();
                CaretElement.ResetBlink(true);
            }

            int? nextCharacterIndex = null;

            var shouldMoveCaret = key is Keys.Left or Keys.Right;
            if (shouldMoveCaret)
            {
                var isRightKeyPressed = key is Keys.Right;

                int nextCaretTokenIndex;
                if (HasSelection)
                {
                    nextCaretTokenIndex = isRightKeyPressed
                        ? Math.Max(_selectionAnchorTokenIndex, _selectionFocusTokenIndex)
                        : Math.Min(_selectionAnchorTokenIndex, _selectionFocusTokenIndex);
                }
                else if (!TryFindNextNonWordBreakTokenIndex(_caretTokenIndex, !isRightKeyPressed,
                    out nextCaretTokenIndex))
                {
                    nextCaretTokenIndex = isRightKeyPressed
                        ? tokens.Count
                        : 0;
                }
                nextCharacterIndex = TextElement.FindNearestCharacterIndex(nextCaretTokenIndex);
                if (nextCharacterIndex < 0)
                    return;

                _caretTokenIndex = nextCaretTokenIndex;
                _anchorCaretTokenIndex = _caretTokenIndex;
            }

            shouldMoveCaret = key is Keys.Up or Keys.Down;
            if (shouldMoveCaret)
            {
                var isUpKeyPressed = key is Keys.Up;

                _selectionAnchorTokenIndex = _caretTokenIndex;
                _selectionFocusTokenIndex = _selectionAnchorTokenIndex;

                RefreshTextSelection();

                var anchorCharacterIndex = TextElement.FindNearestCharacterIndex(_anchorCaretTokenIndex);
                if (anchorCharacterIndex < 0)
                    return;

                var currentCharacterIndex = TextElement.FindNearestCharacterIndex(_caretTokenIndex);
                if (currentCharacterIndex < 0)
                    return;

                var lines = TextElement.Lines;

                ref readonly var anchorCharacter = ref characters[anchorCharacterIndex];
                ref readonly var currentCharacter = ref characters[currentCharacterIndex];
                var nextLineIndex = currentCharacter.LineIndex;

                int nextCaretTokenIndex;
                int? nextAnchorCaretTokenIndex = null;

                switch (isUpKeyPressed)
                {
                    // Move to start.
                    case true when nextLineIndex <= 0:
                        nextCaretTokenIndex = 0;
                        nextAnchorCaretTokenIndex = nextCaretTokenIndex;
                        break;
                    // Move to end.
                    case false when nextLineIndex >= lines.Length - 1:
                        nextCaretTokenIndex = tokens.Count;
                        nextAnchorCaretTokenIndex = nextCaretTokenIndex;
                        break;
                    // Move to next line.
                    default:
                        nextLineIndex += isUpKeyPressed ? -1 : 1;

                        var pointX = anchorCharacter.BoundingRectangle.Center.X + TextElement.BoundingRectangle.X;
                        var characterLocation = TextElement.FindNearestCharacterLocation(nextLineIndex, pointX);

                        nextCaretTokenIndex = characters[characterLocation.CharacterIndex].TokenIndex;
                        break;
                }

                nextCharacterIndex = TextElement.FindNearestCharacterIndex(nextCaretTokenIndex);
                if (nextCharacterIndex < 0)
                    return;

                _caretTokenIndex = nextCaretTokenIndex;
                if (nextAnchorCaretTokenIndex.HasValue)
                    _anchorCaretTokenIndex = nextAnchorCaretTokenIndex.Value;
            }

            if (!nextCharacterIndex.HasValue)
                return;

            _selectionAnchorTokenIndex = _caretTokenIndex;
            _selectionFocusTokenIndex = _selectionAnchorTokenIndex;

            RefreshTextSelection();

            ref readonly var character = ref characters[nextCharacterIndex.Value];
            var isTrailing = _caretTokenIndex >= tokens.Count;

            RefreshCaretPositionAndSize(character, isTrailing);
            RefreshCaretVisibility();
            CaretElement.ResetBlink(true);
        }
    }
}
