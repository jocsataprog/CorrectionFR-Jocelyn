using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using CorrecteurFRJocelyn.Models;
using CorrecteurFRJocelyn.Services;

namespace CorrecteurFRJocelyn.Views;

public partial class CompareWindow : Window
{
    public CompareWindow(string originalText, string correctedText, double fontSize)
    {
        InitializeComponent();

        DiffRichTextBox.FontSize = Math.Clamp(fontSize, 11, 24);
        RenderDiff(originalText, correctedText);
    }

    private void RenderDiff(string originalText, string correctedText)
    {
        var diff = DiffService.Compare(originalText, correctedText);

        if (!diff.Summary.HasDifferences)
        {
            SummaryTextBlock.Text = "Aucune différence détectée : les deux textes sont identiques.";
        }
        else
        {
            SummaryTextBlock.Text =
                $"Ajoutés : {diff.Summary.AddedCount} • Supprimés : {diff.Summary.RemovedCount} • Modifiés : {diff.Summary.ModifiedCount}";
        }

        var addedBg = TryFindResource("DiffAddedBgBrush") as Brush ?? Brushes.LightGreen;
        var addedFg = TryFindResource("DiffAddedTextBrush") as Brush ?? Brushes.DarkGreen;
        var removedBg = TryFindResource("DiffRemovedBgBrush") as Brush ?? Brushes.MistyRose;
        var removedFg = TryFindResource("DiffRemovedTextBrush") as Brush ?? Brushes.DarkRed;
        var modifiedBg = TryFindResource("DiffModifiedBgBrush") as Brush ?? Brushes.LightGoldenrodYellow;
        var modifiedFg = TryFindResource("DiffModifiedTextBrush") as Brush ?? Brushes.DarkOrange;
        var normalFg = TryFindResource("TextPrimaryBrush") as Brush ?? Brushes.Black;
        var mutedFg = TryFindResource("TextMutedBrush") as Brush ?? Brushes.Gray;

        var paragraph = new Paragraph
        {
            LineHeight = Math.Max(22, DiffRichTextBox.FontSize * 1.65),
            Margin = new Thickness(0)
        };

        foreach (var segment in diff.Segments)
        {
            switch (segment.Kind)
            {
                case DiffKind.Unchanged:
                    paragraph.Inlines.Add(new Run(segment.Text)
                    {
                        Foreground = normalFg
                    });
                    break;

                case DiffKind.Added:
                    paragraph.Inlines.Add(new Run(segment.Text)
                    {
                        Background = addedBg,
                        Foreground = addedFg,
                        FontWeight = FontWeights.SemiBold
                    });
                    break;

                case DiffKind.Removed:
                    paragraph.Inlines.Add(new Run(segment.Text)
                    {
                        Background = removedBg,
                        Foreground = removedFg,
                        TextDecorations = TextDecorations.Strikethrough
                    });
                    break;

                case DiffKind.Modified:
                    paragraph.Inlines.Add(new Run(segment.Text)
                    {
                        Background = removedBg,
                        Foreground = removedFg,
                        TextDecorations = TextDecorations.Strikethrough
                    });
                    paragraph.Inlines.Add(new Run(" → ")
                    {
                        Foreground = mutedFg,
                        FontWeight = FontWeights.Bold
                    });
                    paragraph.Inlines.Add(new Run(segment.ReplacementText ?? string.Empty)
                    {
                        Background = modifiedBg,
                        Foreground = modifiedFg,
                        FontWeight = FontWeights.SemiBold
                    });
                    break;
            }
        }

        var doc = new FlowDocument(paragraph)
        {
            PagePadding = new Thickness(0)
        };
        DiffRichTextBox.Document = doc;
    }
}
