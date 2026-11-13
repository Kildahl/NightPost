using System;
using System.Text;

namespace NightPost.UI;

/// <summary>
/// Provides a flicker-free 24-bit TrueColor terminal screen buffer that batches ANSI updates into a single write.
/// Supports wide (2-cell) Unicode characters and emojis with proper terminal cursor alignment.
/// </summary>
public sealed class AnsiScreenBuffer
{
    private ScreenCell[,] _cells;
    private int _width;
    private int _height;

    /// <summary>
    /// Initializes a new instance of the <see cref="AnsiScreenBuffer"/> class.
    /// </summary>
    /// <param name="width">The initial width in columns.</param>
    /// <param name="height">The initial height in rows.</param>
    public AnsiScreenBuffer(int width, int height)
    {
        _width = Math.Max(40, width);
        _height = Math.Max(12, height);
        _cells = new ScreenCell[_height, _width];
    }

    /// <summary>
    /// Gets the current buffer width in columns.
    /// </summary>
    public int Width => _width;

    /// <summary>
    /// Gets the current buffer height in rows.
    /// </summary>
    public int Height => _height;

    /// <summary>
    /// Gets or sets a value indicating whether the hardware terminal cursor should be visible after rendering.
    /// </summary>
    public bool CursorVisible { get; set; }

    /// <summary>
    /// Gets or sets the 0-based column of the hardware cursor when visible.
    /// </summary>
    public int CursorX { get; set; }

    /// <summary>
    /// Gets or sets the 0-based row of the hardware cursor when visible.
    /// </summary>
    public int CursorY { get; set; }

    /// <summary>
    /// Returns the cell at the specified coordinates (for diagnostic and testing inspection).
    /// </summary>
    /// <param name="x">The column index (0-based).</param>
    /// <param name="y">The row index (0-based).</param>
    /// <returns>The <see cref="ScreenCell"/> located at the coordinates.</returns>
    public ScreenCell GetCell(int x, int y)
    {
        return _cells[y, x];
    }

    /// <summary>
    /// Resizes the screen buffer if the terminal dimensions have changed.
    /// </summary>
    /// <param name="width">The new width in columns.</param>
    /// <param name="height">The new height in rows.</param>
    public void EnsureSize(int width, int height)
    {
        int clampedW = Math.Max(40, width);
        int clampedH = Math.Max(12, height);

        if (clampedW != _width || clampedH != _height)
        {
            _width = clampedW;
            _height = clampedH;
            _cells = new ScreenCell[_height, _width];
        }
    }

    /// <summary>
    /// Clears the entire screen buffer with the specified background and foreground colors.
    /// </summary>
    /// <param name="foregroundHex">The default foreground hex color.</param>
    /// <param name="backgroundHex">The default background hex color.</param>
    public void Clear(string foregroundHex, string backgroundHex)
    {
        CursorVisible = false;
        FillRect(0, 0, _width, _height, ' ', foregroundHex, backgroundHex, bold: false);
    }

    /// <summary>
    /// Fills a rectangular region of the buffer with a character and colors.
    /// </summary>
    /// <param name="x">The starting column (0-based).</param>
    /// <param name="y">The starting row (0-based).</param>
    /// <param name="width">The rectangle width.</param>
    /// <param name="height">The rectangle height.</param>
    /// <param name="character">The fill character.</param>
    /// <param name="foregroundHex">The foreground hex color.</param>
    /// <param name="backgroundHex">The background hex color.</param>
    /// <param name="bold">Whether to set bold attribute.</param>
    public void FillRect(
        int x,
        int y,
        int width,
        int height,
        char character,
        string foregroundHex,
        string backgroundHex,
        bool bold = false)
    {
        int startX = Math.Max(0, x);
        int startY = Math.Max(0, y);
        int endX = Math.Min(_width, x + width);
        int endY = Math.Min(_height, y + height);

        for (int row = startY; row < endY; row++)
        {
            if (startX > 0 && startX < _width && _cells[row, startX].IsContinuation)
            {
                _cells[row, startX - 1] = new ScreenCell
                {
                    Character = ' ',
                    ForegroundHex = foregroundHex,
                    BackgroundHex = backgroundHex,
                    Bold = false
                };
            }

            if (endX < _width && _cells[row, endX].IsContinuation)
            {
                _cells[row, endX] = new ScreenCell
                {
                    Character = ' ',
                    ForegroundHex = foregroundHex,
                    BackgroundHex = backgroundHex,
                    Bold = false
                };
            }

            for (int col = startX; col < endX; col++)
            {
                _cells[row, col] = new ScreenCell
                {
                    Character = character,
                    IsContinuation = false,
                    ForegroundHex = foregroundHex,
                    BackgroundHex = backgroundHex,
                    Bold = bold
                };
            }
        }
    }

    /// <summary>
    /// Writes a single-line string into the buffer starting at (x, y), clipping at the right boundary or maxWidth.
    /// Correctly identifies wide characters and emojis, tracking continuation cells so subsequent columns remain aligned.
    /// </summary>
    /// <param name="x">The 0-based column.</param>
    /// <param name="y">The 0-based row.</param>
    /// <param name="text">The text to draw.</param>
    /// <param name="foregroundHex">The foreground hex color.</param>
    /// <param name="backgroundHex">The background hex color.</param>
    /// <param name="bold">Whether to render in bold.</param>
    /// <param name="maxWidth">Optional maximum number of visual columns to write.</param>
    public void WriteText(
        int x,
        int y,
        string? text,
        string foregroundHex,
        string backgroundHex,
        bool bold = false,
        int maxWidth = int.MaxValue)
    {
        if (y < 0 || y >= _height || string.IsNullOrEmpty(text) || maxWidth <= 0 || x >= _width)
        {
            return;
        }

        int curCol = x;
        int remainingWidth = maxWidth;

        foreach (Rune rune in text.EnumerateRunes())
        {
            if (curCol >= _width || remainingWidth <= 0)
            {
                break;
            }

            int runeWidth = ColorUtils.GetRuneWidth(rune);
            if (runeWidth <= 0)
            {
                continue;
            }

            if (runeWidth > 1 && (remainingWidth < 2 || curCol + 1 >= _width))
            {
                break;
            }

            if (curCol >= 0)
            {
                if (curCol > 0 && _cells[y, curCol].IsContinuation)
                {
                    _cells[y, curCol - 1] = new ScreenCell
                    {
                        Character = ' ',
                        ForegroundHex = foregroundHex,
                        BackgroundHex = backgroundHex,
                        Bold = false
                    };
                }

                _cells[y, curCol] = new ScreenCell
                {
                    Rune = rune,
                    IsContinuation = false,
                    ForegroundHex = foregroundHex,
                    BackgroundHex = backgroundHex,
                    Bold = bold
                };

                if (runeWidth == 2)
                {
                    _cells[y, curCol + 1] = new ScreenCell
                    {
                        Rune = default,
                        IsContinuation = true,
                        ForegroundHex = foregroundHex,
                        BackgroundHex = backgroundHex,
                        Bold = bold
                    };
                }
                else
                {
                    if (curCol + 1 < _width && _cells[y, curCol + 1].IsContinuation)
                    {
                        _cells[y, curCol + 1] = new ScreenCell
                        {
                            Character = ' ',
                            ForegroundHex = foregroundHex,
                            BackgroundHex = backgroundHex,
                            Bold = false
                        };
                    }
                }
            }

            curCol += runeWidth;
            remainingWidth -= runeWidth;
        }
    }

    /// <summary>
    /// Draws a single-line Unicode box border around the specified rectangle.
    /// </summary>
    /// <param name="x">The left column.</param>
    /// <param name="y">The top row.</param>
    /// <param name="width">The box width.</param>
    /// <param name="height">The box height.</param>
    /// <param name="borderHex">The border foreground hex color.</param>
    /// <param name="backgroundHex">The box background hex color.</param>
    /// <param name="title">Optional title rendered in the top border.</param>
    /// <param name="titleHex">Optional foreground color for the title.</param>
    public void DrawBox(
        int x,
        int y,
        int width,
        int height,
        string borderHex,
        string backgroundHex,
        string? title = null,
        string? titleHex = null)
    {
        if (width < 2 || height < 2)
        {
            return;
        }

        WriteText(x, y, "┌", borderHex, backgroundHex);
        WriteText(x + width - 1, y, "┐", borderHex, backgroundHex);
        WriteText(x, y + height - 1, "└", borderHex, backgroundHex);
        WriteText(x + width - 1, y + height - 1, "┘", borderHex, backgroundHex);

        for (int col = x + 1; col < x + width - 1; col++)
        {
            WriteText(col, y, "─", borderHex, backgroundHex);
            WriteText(col, y + height - 1, "─", borderHex, backgroundHex);
        }

        for (int row = y + 1; row < y + height - 1; row++)
        {
            WriteText(x, row, "│", borderHex, backgroundHex);
            WriteText(x + width - 1, row, "│", borderHex, backgroundHex);
        }

        if (!string.IsNullOrWhiteSpace(title) && width > 6)
        {
            string formattedTitle = $" {ColorUtils.Truncate(title, width - 6)} ";
            WriteText(x + 2, y, formattedTitle, titleHex ?? borderHex, backgroundHex, bold: true);
        }
    }

    /// <summary>
    /// Flushes the entire buffer to the terminal in a single atomic ANSI write.
    /// Continuation cells for 2-column characters are skipped since the hardware terminal cursor has already advanced past them.
    /// </summary>
    public void RenderToConsole()
    {
        var sb = new StringBuilder(_width * _height * 4);
        sb.Append("\x1b[?25l");

        string currentFg = string.Empty;
        string currentBg = string.Empty;
        bool currentBold = false;

        sb.Append("\x1b[0m");

        Span<char> runeChars = stackalloc char[2];

        for (int row = 0; row < _height; row++)
        {
            sb.Append($"\x1b[{row + 1};1H");
            for (int col = 0; col < _width; col++)
            {
                ScreenCell cell = _cells[row, col];

                if (cell.IsContinuation)
                {
                    continue;
                }

                if (cell.Bold != currentBold)
                {
                    sb.Append(cell.Bold ? "\x1b[1m" : "\x1b[22m");
                    currentBold = cell.Bold;
                }

                if (!string.Equals(cell.ForegroundHex, currentFg, StringComparison.Ordinal))
                {
                    sb.Append(ColorUtils.ForegroundAnsi(cell.ForegroundHex));
                    currentFg = cell.ForegroundHex;
                }

                if (!string.Equals(cell.BackgroundHex, currentBg, StringComparison.Ordinal))
                {
                    sb.Append(ColorUtils.BackgroundAnsi(cell.BackgroundHex));
                    currentBg = cell.BackgroundHex;
                }

                if (cell.Rune.Value == 0)
                {
                    sb.Append(' ');
                }
                else
                {
                    int charsWritten = cell.Rune.EncodeToUtf16(runeChars);
                    sb.Append(runeChars.Slice(0, charsWritten));
                }
            }
        }

        sb.Append("\x1b[0m");

        if (CursorVisible)
        {
            int clampedX = Math.Clamp(CursorX + 1, 1, _width);
            int clampedY = Math.Clamp(CursorY + 1, 1, _height);
            sb.Append($"\x1b[{clampedY};{clampedX}H\x1b[?25h");
        }

        Console.Out.Write(sb.ToString());
        Console.Out.Flush();
    }
}
