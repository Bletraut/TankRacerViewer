using System;
using System.Collections.Generic;

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ComposableUi
{
    public sealed class RichTextElement : Element,
        IDrawableElement
    {
        private string _text = string.Empty;
        public string Text
        {
            get => _text;
            set
            {
                if (SetAndChangeState(ref _text, value ?? string.Empty))
                    OnTextChanged();
            }
        }

        public Color TextColor { get; set; }
        public Color? SelectedTextColor { get; set; }

        public Color SelectionColor { get; set; }

        private SpriteFont _spriteFont;
        public SpriteFont SpriteFont
        {
            get => _spriteFont;
            set
            {
                if (SetAndChangeState(ref _spriteFont, value))
                    OnTextChanged();
            }
        }

        private bool _sizeToTextWidth;
        public bool SizeToTextWidth
        {
            get => _sizeToTextWidth;
            set => SetAndChangeState(ref _sizeToTextWidth, value);
        }

        private bool _sizeToTextHeight;
        public bool SizeToTextHeight
        {
            get => _sizeToTextHeight;
            set => SetAndChangeState(ref _sizeToTextHeight, value);
        }

        private TextBoundsMode _horizontalSizingMode;
        public TextBoundsMode HorizontalSizingMode
        {
            get => _horizontalSizingMode;
            set => SetAndChangeState(ref _horizontalSizingMode, value);
        }

        private TextBoundsMode _verticalSizingMode;
        public TextBoundsMode VerticalSizingMode
        {
            get => _verticalSizingMode;
            set => SetAndChangeState(ref _verticalSizingMode, value);
        }

        private bool _multiline;
        public bool Multiline
        {
            get => _multiline;
            set
            {
                if (SetAndChangeState(ref _multiline, value))
                    OnTextChanged();
            }
        }

        private bool _wordWrap;
        public bool WordWrap
        {
            get => _wordWrap;
            set => SetAndChangeState(ref _wordWrap, value);
        }

        private bool _preserveWhitespace;
        public bool PreserveWhitespace
        {
            get => _preserveWhitespace;
            set => SetAndChangeState(ref _preserveWhitespace, value);
        }

        private float _characterSpacing;
        public float CharacterSpacing
        {
            get => _characterSpacing;
            set => SetAndChangeState(ref _characterSpacing, value);
        }

        private float _wordSpacing;
        public float WordSpacing
        {
            get => _wordSpacing;
            set => SetAndChangeState(ref _wordSpacing, value);
        }

        private float _lineSpacing;
        public float LineSpacing
        {
            get => _lineSpacing;
            set => SetAndChangeState(ref _lineSpacing, value);
        }

        private HorizontalAlignmentMode _horizontalAlignmentMode;
        public HorizontalAlignmentMode HorizontalAlignmentMode
        {
            get => _horizontalAlignmentMode;
            set => SetAndChangeState(ref _horizontalAlignmentMode, value);
        }

        private VerticalAlignmentMode _verticalAlignmentMode;
        public VerticalAlignmentMode VerticalAlignmentMode
        {
            get => _verticalAlignmentMode;
            set => SetAndChangeState(ref _verticalAlignmentMode, value);
        }

        private TextBoundsMode _horizontalAlignmentBoundsMode;
        public TextBoundsMode HorizontalAlignmentBoundsMode
        {
            get => _horizontalAlignmentBoundsMode;
            set => SetAndChangeState(ref _horizontalAlignmentBoundsMode, value);
        }

        private TextBoundsMode _verticalAlignmentBoundsMode;
        public TextBoundsMode VerticalAlignmentBoundsMode
        {
            get => _verticalAlignmentBoundsMode;
            set => SetAndChangeState(ref _verticalAlignmentBoundsMode, value);
        }

        private int _selectionStart;
        public int SelectionStart
        {
            get => _selectionStart;
            set
            {
                if (SetAndChangeState(ref _selectionStart, Math.Max(0, value)))
                    MarkSpriteDrawCommandsDirty();
            }
        }

        private int _selectionLength;
        public int SelectionLength
        {
            get => _selectionLength;
            set
            {
                if (SetAndChangeState(ref _selectionLength, Math.Max(0, value)))
                    MarkSpriteDrawCommandsDirty();
            }
        }

        public ReadOnlySpan<RichTextCharacter> Characters => _textLayout.Characters;
        public ReadOnlySpan<RichTextLine> Lines => _textLayout.Lines;

        private readonly List<RichTextToken> _tokens = [];
        private readonly IReadOnlyList<RichTextToken> _readOnlyTokens;
        public IReadOnlyList<RichTextToken> Tokens
        {
            get
            {
                TokenizeIfDirty();
                return _readOnlyTokens;
            }
        }

        private readonly RichTextLayout _preferredTextLayout = new();
        private readonly RichTextLayout _textLayout = new();

        private readonly List<Line> _visibleLines = new();
        private readonly List<Character> _visibleLineCharacters = new();

        private readonly List<Sprite> _spritePool = new();
        private readonly List<SpriteDrawCommand> _spriteDrawCommands = new();
        private readonly List<SpriteDrawCommand> _selectionDrawCommands = new();

        private SpriteFont _currentSpriteFont;

        private bool _isTextDirty;

        private bool _isSpriteDrawCommandsDirty;
        private Rectangle? _lastClipMask;
        private Rectangle _lastBoundingRectangle;

        public RichTextElement(string text = default,
            Color? textColor = default,
            Color? selectedTextColor = default,
            Color? selectionColor = default,
            SpriteFont spriteFont = default,
            Vector2? size = default,
            bool sizeToTextWidth = default,
            bool sizeToTextHeight = default,
            TextBoundsMode horizontalSizingMode = TextBoundsMode.Typographic,
            TextBoundsMode verticalSizingMode = TextBoundsMode.Typographic,
            bool multiline = true,
            bool wordWrap = true,
            bool preserveWhiteSpace = default,
            float characterSpacing = default,
            float wordSpacing = default,
            float lineSpacing = default,
            HorizontalAlignmentMode horizontalAlignmentMode = HorizontalAlignmentMode.Left,
            VerticalAlignmentMode verticalAlignmentMode = VerticalAlignmentMode.Top,
            TextBoundsMode horizontalAlignmentBoundsMode = TextBoundsMode.Typographic,
            TextBoundsMode verticalAlignmentBoundsMode = TextBoundsMode.Typographic)
        {
            _readOnlyTokens = _tokens.AsReadOnly();

            Text = text ?? string.Empty;
            TextColor = textColor ?? Color.White;
            SelectedTextColor = selectedTextColor;
            SelectionColor = selectionColor ?? Color.Blue;
            SpriteFont = spriteFont;

            Size = size ?? TextElement.DefaultSize;
            SizeToTextWidth = sizeToTextWidth;
            SizeToTextHeight = sizeToTextHeight;
            HorizontalSizingMode = horizontalSizingMode;
            VerticalSizingMode = verticalSizingMode;

            Multiline = multiline;
            WordWrap = wordWrap;
            PreserveWhitespace = preserveWhiteSpace;

            CharacterSpacing = characterSpacing;
            WordSpacing = wordSpacing;
            LineSpacing = lineSpacing;

            HorizontalAlignmentMode = horizontalAlignmentMode;
            VerticalAlignmentMode = verticalAlignmentMode;
            HorizontalAlignmentBoundsMode = horizontalAlignmentBoundsMode;
            VerticalAlignmentBoundsMode = verticalAlignmentBoundsMode;
        }

        public RichTextCharacterLocation FindNearestVisibleCharacterLocation(Point point)
        {
            if (_visibleLines.Count <= 0)
                return new RichTextCharacterLocation(0, false);

            var previousLineTop = int.MinValue;
            Line currentLine = _visibleLines[0];

            for (int i = 0; i < _visibleLines.Count; i++)
            {
                var nextLine = _visibleLines[i];

                var isPointWithinLine = point.Y > previousLineTop 
                    && point.Y <= nextLine.Top;
                if (isPointWithinLine)
                    break;

                currentLine = nextLine;
                previousLineTop = currentLine.Top;
            }

            var previousCharacterCenter = int.MinValue;
            Character currentCharacter = _visibleLineCharacters[currentLine.StartIndex];

            for (var i = 0; i < currentLine.Length; i++)
            {
                currentCharacter = _visibleLineCharacters[currentLine.StartIndex + i];

                var isPointWithinCharacter = point.X > previousCharacterCenter 
                    && point.X <= currentCharacter.Center;
                if (isPointWithinCharacter)
                    return new RichTextCharacterLocation(currentCharacter.Index, false);

                previousCharacterCenter = currentCharacter.Center;
            }

            return new RichTextCharacterLocation(currentCharacter.Index, true);
        }

        public RichTextCharacterLocation FindNearestCharacterLocation(int lineIndex, int pointX)
        {
            pointX -= _lastBoundingRectangle.X;

            var line = Lines[lineIndex];
            var characters = Characters;

            var previousCharacterCenterX = int.MinValue;
            for (var i = 0; i < line.Length; i++)
            {
                var characterIndex = line.CharacterStartIndex + i;
                ref readonly var currentCharacter = ref characters[characterIndex];

                var currentCharacterCenterX = currentCharacter.BoundingRectangle.Center.X;

                var isPointWithinCharacter = pointX > previousCharacterCenterX
                    && pointX <= currentCharacterCenterX;
                if (isPointWithinCharacter)
                    return new RichTextCharacterLocation(characterIndex, false);

                previousCharacterCenterX = currentCharacterCenterX;
            }

            var lastCharacterIndex = line.CharacterStartIndex + line.Length - 1;
            return new RichTextCharacterLocation(lastCharacterIndex, true);
        }

        public int FindNearestCharacterIndex(int tokenIndex)
        {
            var characters = _textLayout.Characters;

            if (characters.Length <= 0)
                return -1;

            var start = 0;
            var end = characters.Length;

            var index = 0;
            while (start < end)
            {
                var middle = Math.Max(1, (end - start) / 2);
                index = start + middle - 1;

                ref readonly var character = ref characters[index];
                if (character.TokenIndex == tokenIndex)
                    return index;

                if (tokenIndex > character.TokenIndex)
                {
                    start += middle;
                }
                else
                {
                    end -= middle;
                }
            }

            // Return right character.
            if (tokenIndex >= Tokens.Count)
                return index;

            // Return left character.
            return index - 1;
        }

        private void TokenizeIfDirty()
        {
            if (!_isTextDirty)
                return;

            _isTextDirty = false;

            _tokens.Clear();
            RichTextTokenizer.Tokenize(Text, _tokens);
        }

        private RichTextLayoutOptions GetRichTextLayoutOptions(Vector2 size, bool wordWrap)
        {
            return new RichTextLayoutOptions(_currentSpriteFont, Tokens, Text, size,
                Multiline, wordWrap, PreserveWhitespace,
                CharacterSpacing, WordSpacing, LineSpacing,
                HorizontalAlignmentMode, VerticalAlignmentMode,
                HorizontalAlignmentBoundsMode, VerticalAlignmentBoundsMode);
        }

        private void MarkSpriteDrawCommandsDirty() => _isSpriteDrawCommandsDirty = true;

        private void RebuildSpriteDrawCommandsIfDirty()
        {
            var clipMask = ClipMask;
            var boundingRectangle = BoundingRectangle;

            if (!_isSpriteDrawCommandsDirty)
            {
                var isChanged = _lastClipMask != clipMask
                    || _lastBoundingRectangle != boundingRectangle;
                if (!isChanged)
                    return;
            }

            _isSpriteDrawCommandsDirty = false;

            _lastClipMask = clipMask;
            _lastBoundingRectangle = boundingRectangle;

            _visibleLines.Clear();
            _visibleLineCharacters.Clear();

            var spriteIndex = 0;
            _spriteDrawCommands.Clear();
            _selectionDrawCommands.Clear();

            var position = _lastBoundingRectangle.Location;

            var characterIndex = 0;
            var characters = _textLayout.Characters;

            foreach (ref readonly var line in _textLayout.Lines)
            {
                Rectangle? lineBoundsRectangle = null;
                Rectangle? selectionRectangle = null;

                var characterCount = 0;

                for (var i = 0; i < line.Length; i++, characterIndex++)
                {
                    ref readonly var character = ref characters[characterIndex];

                    var destinationRectangle = character.BoundingRectangle;
                    destinationRectangle.Location += position;

                    var index = _tokens[character.TokenIndex].StartIndex;
                    var isSelected = index >= SelectionStart
                        && index < SelectionStart + SelectionLength;

                    var characterLineBounds = destinationRectangle;
                    characterLineBounds.Location -= character.Glyph.Cropping.Location;
                    characterLineBounds.Height = (int)line.TypographicSize.Y;

                    var isSelectionClipped = _lastClipMask.HasValue
                        && !_lastClipMask.Value.Intersects(characterLineBounds);
                    if (isSelectionClipped)
                        continue;

                    lineBoundsRectangle = lineBoundsRectangle.HasValue
                        ? Rectangle.Union(lineBoundsRectangle.Value, characterLineBounds)
                        : characterLineBounds;

                    characterCount++;
                    _visibleLineCharacters.Add(new Character(destinationRectangle.Center.X, characterIndex));

                    if (isSelected)
                    {
                        selectionRectangle = selectionRectangle.HasValue
                            ? Rectangle.Union(selectionRectangle.Value, characterLineBounds)
                            : characterLineBounds;
                    }

                    var isClipped = _lastClipMask.HasValue
                        && !_lastClipMask.Value.Intersects(destinationRectangle);
                    if (isClipped)
                        continue;

                    Sprite sprite;
                    if (spriteIndex < _spritePool.Count)
                    {
                        sprite = _spritePool[spriteIndex];
                    }
                    else
                    {
                        sprite = new Sprite();
                        _spritePool.Add(sprite);
                    }

                    sprite.Texture = character.FontTexture;
                    sprite.SourceRectangle = character.Glyph.BoundsInTexture;

                    var color = isSelected && SelectedTextColor.HasValue
                        ? SelectedTextColor.Value
                        : TextColor;

                    _spriteDrawCommands.Add(new SpriteDrawCommand(sprite, DrawMode.Simple,
                        destinationRectangle, color));

                    spriteIndex++;
                }

                if (lineBoundsRectangle.HasValue)
                {
                    _visibleLines.Add(new Line(lineBoundsRectangle.Value.Top,
                        _visibleLineCharacters.Count - characterCount, characterCount));
                }

                if (selectionRectangle.HasValue)
                {
                    _selectionDrawCommands.Add(new SpriteDrawCommand(Sprite.WhitePixel, DrawMode.Simple,
                        selectionRectangle.Value, SelectionColor));
                }
            }

            for (var i = spriteIndex; i < _spritePool.Count; i++)
                _spritePool[i].Texture = null;
        }

        public override Vector2 CalculatePreferredSize(float? exactWidth, float? exactHeight)
        {
            if (SetAndChangeState(ref _currentSpriteFont, SpriteFont ?? Context?.Theme.DefaultSpriteFont))
                OnTextChanged();

            var useSelfSize = _currentSpriteFont is null
                || (!SizeToTextWidth && !SizeToTextHeight);
            if (useSelfSize)
                return base.CalculatePreferredSize(exactWidth, exactHeight);

            var size = new Vector2()
            {
                X = exactWidth ?? Size.X,
                Y = exactHeight ?? Size.Y
            };
            var shouldMeasureTextWidth = !exactWidth.HasValue
                && SizeToTextWidth;
            _preferredTextLayout.RebuildIfNeeded(GetRichTextLayoutOptions(size, !shouldMeasureTextWidth), false);

            var textSize = new Vector2()
            {
                X = HorizontalSizingMode is TextBoundsMode.Typographic
                    ? _preferredTextLayout.TypographicSize.X
                    : _preferredTextLayout.GeometricSize.X,
                Y = VerticalSizingMode is TextBoundsMode.Typographic
                    ? _preferredTextLayout.TypographicSize.Y
                    : _preferredTextLayout.GeometricSize.Y,
            };

            return new Vector2()
            {
                X = SizeToTextWidth ? textSize.X : Size.X,
                Y = SizeToTextHeight ? textSize.Y : Size.Y,
            };
        }

        public override void Rebuild(Vector2 size)
        {
            Size = size;

            if (_textLayout.RebuildIfNeeded(GetRichTextLayoutOptions(size, WordWrap), true))
                MarkSpriteDrawCommandsDirty();
        }

        void IDrawableElement.Draw(GameTime gameTime, IUiRenderer renderer)
        {
            if (_currentSpriteFont is null)
                return;

            RebuildSpriteDrawCommandsIfDirty();

            var clipMask = ClipMask;
            renderer.DrawSpriteGroup(_selectionDrawCommands, clipMask);
            renderer.DrawSpriteGroup(_spriteDrawCommands, clipMask);
        }

        private void OnTextChanged()
        {
            _isTextDirty = true;
        }

        private readonly record struct Line(int Top, int StartIndex, int Length);

        private readonly record struct Character(int Center, int Index);
    }

    public enum HorizontalAlignmentMode
    {
        Left,
        Center,
        Right,
        Justified
    }

    public enum VerticalAlignmentMode
    {
        Top,
        Middle,
        Bottom
    }

    public enum TextBoundsMode
    {
        Typographic,
        Geometric
    }
}
