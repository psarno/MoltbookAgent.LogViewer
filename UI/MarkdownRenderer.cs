using System.Collections.Generic;
using System.Text;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Terminal.Gui;
using Terminal.Gui.Drawing;

namespace MoltbookAgent.LogViewer.UI;

/// <summary>
/// Represents a span of text with associated formatting attributes.
/// </summary>
public class TextSpan
{
    public string Text { get; set; } = "";
    public bool IsBold { get; set; }
    public bool IsItalic { get; set; }
    public bool IsCode { get; set; }
    public Color? ForegroundColor { get; set; }
}

/// <summary>
/// Converts Markdown to a list of formatted text spans for Terminal.Gui v2.
/// </summary>
public class MarkdownRenderer
{
    private readonly MarkdownPipeline _pipeline;

    public MarkdownRenderer()
    {
        _pipeline = new MarkdownPipelineBuilder()
            .UseAdvancedExtensions()
            .Build();
    }

    /// <summary>
    /// Renders markdown text to a list of lines, where each line is a list of formatted spans.
    /// </summary>
    public List<List<TextSpan>> RenderToLines(string markdown, int maxWidth = 80)
    {
        if (string.IsNullOrWhiteSpace(markdown))
            return new List<List<TextSpan>>();

        var document = Markdown.Parse(markdown, _pipeline);
        var allLines = new List<List<TextSpan>>();

        foreach (var block in document)
        {
            var blockLines = RenderBlock(block, maxWidth);
            allLines.AddRange(blockLines);
        }

        return allLines;
    }

    private List<List<TextSpan>> RenderBlock(Block block, int maxWidth)
    {
        return block switch
        {
            ParagraphBlock paragraph => RenderParagraph(paragraph, maxWidth),
            HeadingBlock heading => RenderHeading(heading, maxWidth),
            CodeBlock code => RenderCodeBlock(code),
            ListBlock list => RenderList(list, maxWidth),
            QuoteBlock quote => RenderQuote(quote, maxWidth),
            ThematicBreakBlock => new List<List<TextSpan>> 
            { 
                new List<TextSpan> { new TextSpan { Text = new string('-', System.Math.Min(40, maxWidth)) } } 
            },
            _ => new List<List<TextSpan>>()
        };
    }

    private List<List<TextSpan>> RenderParagraph(ParagraphBlock paragraph, int maxWidth)
    {
        if (paragraph.Inline == null)
            return new List<List<TextSpan>>();

        var spans = RenderInlineContainer(paragraph.Inline);
        return WordWrapSpans(spans, maxWidth);
    }

    private List<List<TextSpan>> RenderHeading(HeadingBlock heading, int maxWidth)
    {
        if (heading.Inline == null)
            return new List<List<TextSpan>>();

        var spans = RenderInlineContainer(heading.Inline);
        
        // Make all spans bold and set header color
        foreach (var span in spans)
        {
            span.IsBold = true;
            span.ForegroundColor = Color.BrightCyan;
        }
        
        var lines = WordWrapSpans(spans, maxWidth);
        lines.Add(new List<TextSpan>()); // Empty line after heading
        return lines;
    }

    private List<List<TextSpan>> RenderCodeBlock(CodeBlock code)
    {
        var lines = new List<List<TextSpan>>();
        
        foreach (var line in code.Lines.Lines)
        {
            var lineText = line.ToString();
            lines.Add(new List<TextSpan>
            {
                new TextSpan 
                { 
                    Text = lineText, 
                    ForegroundColor = Color.BrightGreen,
                    IsCode = true
                }
            });
        }
        
        lines.Add(new List<TextSpan>()); // Empty line after code block
        return lines;
    }

    private List<List<TextSpan>> RenderList(ListBlock list, int maxWidth)
    {
        var lines = new List<List<TextSpan>>();
        
        foreach (var item in list)
        {
            if (item is ListItemBlock listItem)
            {
                foreach (var block in listItem)
                {
                    var blockLines = RenderBlock(block, maxWidth - 2);
                    
                    // Add bullet prefix to first line
                    if (blockLines.Count > 0)
                    {
                        blockLines[0].Insert(0, new TextSpan { Text = "• " });
                    }
                    
                    lines.AddRange(blockLines);
                }
            }
        }
        
        return lines;
    }

    private List<List<TextSpan>> RenderQuote(QuoteBlock quote, int maxWidth)
    {
        var lines = new List<List<TextSpan>>();
        
        foreach (var block in quote)
        {
            var blockLines = RenderBlock(block, maxWidth - 2);
            foreach (var line in blockLines)
            {
                line.Insert(0, new TextSpan { Text = "> " });
            }
            lines.AddRange(blockLines);
        }
        
        return lines;
    }

    private List<TextSpan> RenderInlineContainer(ContainerInline container)
    {
        var spans = new List<TextSpan>();

        foreach (var inline in container)
        {
            RenderInline(inline, spans);
        }

        return spans;
    }

    private void RenderInline(Inline inline, List<TextSpan> spans)
    {
        switch (inline)
        {
            case LiteralInline literal:
                spans.Add(new TextSpan { Text = literal.Content.ToString() });
                break;

            case EmphasisInline emphasis:
                var emphasisSpans = new List<TextSpan>();
                foreach (var child in emphasis)
                {
                    RenderInline(child, emphasisSpans);
                }
                
                // Apply formatting based on delimiter count
                foreach (var span in emphasisSpans)
                {
                    if (emphasis.DelimiterCount == 2)
                        span.IsBold = true;
                    else if (emphasis.DelimiterCount == 1)
                        span.IsItalic = true;
                }
                
                spans.AddRange(emphasisSpans);
                break;

            case CodeInline code:
                spans.Add(new TextSpan 
                { 
                    Text = code.Content, 
                    ForegroundColor = Color.BrightGreen,
                    IsCode = true
                });
                break;

            case LineBreakInline:
            
                // Add a space to indicate line break in flow
                if (spans.Count > 0)
                    spans[spans.Count - 1].Text += " ";
                break;

            case LinkInline link:
                // For links, render the text content
                if (!string.IsNullOrEmpty(link.Title))
                {
                    spans.Add(new TextSpan { Text = link.Title });
                }
                else if (link.FirstChild != null)
                {
                    foreach (var child in link)
                    {
                        RenderInline(child, spans);
                    }
                }
                else
                {
                    spans.Add(new TextSpan { Text = link.Url ?? string.Empty });
                }
                break;

            case ContainerInline container:
                foreach (var child in container)
                {
                    RenderInline(child, spans);
                }
                break;
        }
    }

    private List<List<TextSpan>> WordWrapSpans(List<TextSpan> spans, int maxWidth)
    {
        var lines = new List<List<TextSpan>>();
        var currentLine = new List<TextSpan>();
        var currentLineLength = 0;

        foreach (var span in spans)
        {
            var words = span.Text.Split(' ');
            
            foreach (var word in words)
            {
                var wordLength = word.Length;
                var spaceNeeded = currentLineLength > 0 ? 1 : 0;
                
                if (currentLineLength + spaceNeeded + wordLength > maxWidth && currentLineLength > 0)
                {
                    // Finish current line
                    lines.Add(currentLine);
                    currentLine = new List<TextSpan>();
                    currentLineLength = 0;
                }

                // Create a new span for this word with the same formatting
                var wordSpan = new TextSpan
                {
                    Text = (currentLineLength > 0 ? " " : "") + word,
                    IsBold = span.IsBold,
                    IsItalic = span.IsItalic,
                    IsCode = span.IsCode,
                    ForegroundColor = span.ForegroundColor
                };
                
                currentLine.Add(wordSpan);
                currentLineLength += wordSpan.Text.Length;
            }
        }

        // Add remaining line
        if (currentLine.Count > 0)
        {
            lines.Add(currentLine);
        }

        // Add empty line after paragraph
        lines.Add(new List<TextSpan>());

        return lines;
    }
}
