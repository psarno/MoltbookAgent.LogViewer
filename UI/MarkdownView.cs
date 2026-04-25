using System.Collections.Generic;
using Terminal.Gui;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Drawing;
using Terminal.Gui.Input;
using Terminal.Gui.Drivers;

namespace MoltbookAgent.LogViewer.UI;

/// <summary>
/// A custom view for rendering Markdown content with formatting (bold, italic, code).
/// Replaces TextView for displaying agent reasoning traces.
/// </summary>
public class MarkdownView : View
{
    private readonly MarkdownRenderer _renderer;
    private List<List<TextSpan>> _lines;
    private int _scrollOffset;
    private string _markdownText;

    public MarkdownView()
    {
        _renderer = new MarkdownRenderer();
        _lines = new List<List<TextSpan>>();
        _markdownText = string.Empty;
        _scrollOffset = 0;
        
        CanFocus = true;
        
        // Handle viewport changes
        ViewportChanged += OnViewportChanged;
        
        // Handle mouse events
        MouseEvent += HandleMouseEvent;
    }

    /// <summary>
    /// Sets the markdown content to display.
    /// </summary>
    public void SetMarkdown(string markdown)
    {
        _markdownText = markdown ?? string.Empty;
        _lines = _renderer.RenderToLines(_markdownText, Viewport.Width);
        _scrollOffset = 0;
        SetNeedsDraw();
    }

    /// <summary>
    /// Clears the content.
    /// </summary>
    public void Clear()
    {
        _markdownText = string.Empty;
        _lines.Clear();
        _scrollOffset = 0;
        SetNeedsDraw();
    }

    /// <summary>
    /// Gets the raw markdown text.
    /// </summary>
    public string GetText() => _markdownText;

    private void OnViewportChanged(object? sender, System.EventArgs e)
    {
        // Re-render when viewport size changes
        if (!string.IsNullOrEmpty(_markdownText))
        {
            _lines = _renderer.RenderToLines(_markdownText, Viewport.Width);
            SetNeedsDraw();
        }
    }

    protected override bool OnDrawingContent()
    {
        if (_lines.Count == 0)
            return true;

        // Draw visible lines
        for (int i = 0; i < Viewport.Height; i++)
        {
            var lineIndex = _scrollOffset + i;
            if (lineIndex >= _lines.Count)
                break;

            var line = _lines[lineIndex];
            DrawLine(0, i, line);
        }

        return true;
    }

    private void DrawLine(int x, int y, List<TextSpan> line)
    {
        var currentX = x;
        
        foreach (var span in line)
        {
            if (currentX >= Viewport.Width)
                break;

            // Build the attribute for this span
            var attr = GetAttributeForSpan(span);
            SetAttribute(attr);

            // Move to position and draw
            Move(currentX, y);
            
            // Draw the text (respecting width limits)
            var textToDraw = span.Text;
            var remainingWidth = Viewport.Width - currentX;
            
            if (textToDraw.Length > remainingWidth)
            {
                textToDraw = textToDraw.Substring(0, remainingWidth);
            }

            AddStr(textToDraw);

            currentX += textToDraw.Length;
        }
    }

    private Terminal.Gui.Drawing.Attribute GetAttributeForSpan(TextSpan span)
    {
        var style = TextStyle.None;

        if (span.IsBold) style |= TextStyle.Bold;
        if (span.IsItalic) style |= TextStyle.Italic;

        // Use light gray for foreground
        var fg = span.ForegroundColor ?? new Color(192, 192, 192);

        // Get background from the view's scheme (inherits from parent/terminal in v2)
        var bg = GetAttributeForRole(VisualRole.Normal).Background;

        return new Terminal.Gui.Drawing.Attribute(fg, bg, style);
    }

    private void HandleMouseEvent(object? sender, MouseEventArgs e)
    {
        if (e.Flags.HasFlag(MouseFlags.WheeledDown))
        {
            ScrollDown(3);
            e.Handled = true;
        }
        else if (e.Flags.HasFlag(MouseFlags.WheeledUp))
        {
            ScrollUp(3);
            e.Handled = true;
        }
    }

protected override bool OnKeyDown(Key key)
{
    // Use property pattern matching to check the KeyCode
    if (key.KeyCode == KeyCode.CursorDown) { ScrollDown(1); return true; }
    if (key.KeyCode == KeyCode.CursorUp) { ScrollUp(1); return true; }
    if (key.KeyCode == KeyCode.PageDown) { ScrollDown(Viewport.Height - 1); return true; }
    if (key.KeyCode == KeyCode.PageUp) { ScrollUp(Viewport.Height - 1); return true; }
    
    if (key.KeyCode == KeyCode.Home) {
        _scrollOffset = 0;
        SetNeedsDraw();
        return true;
    }
    if (key.KeyCode == KeyCode.End) {
        _scrollOffset = System.Math.Max(0, _lines.Count - Viewport.Height + 1);
        SetNeedsDraw();
        return true;
    }

    return base.OnKeyDown(key);
}

    private void ScrollDown(int lines)
    {
        var maxOffset = System.Math.Max(0, _lines.Count - Viewport.Height + 1);
        if (_scrollOffset < maxOffset)
        {
            _scrollOffset = System.Math.Min(_scrollOffset + lines, maxOffset);
            SetNeedsDraw();
        }
    }

    private void ScrollUp(int lines)
    {
        if (_scrollOffset > 0)
        {
            _scrollOffset = System.Math.Max(_scrollOffset - lines, 0);
            SetNeedsDraw();
        }
    }
}
