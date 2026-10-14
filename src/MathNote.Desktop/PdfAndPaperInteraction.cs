using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MathNote.Application;
using MathNote.Domain;
using MathNote.Pdf;
using Microsoft.Win32;

namespace MathNote.Desktop;

public partial class MainWindow
{
    private const long MaximumNotebookAssetBytes = 500_000_000;

    private sealed record PdfImportOptions(
        IReadOnlyList<int> Pages,
        bool InsertAtEnd,
        int RenderWidth);
    private sealed record PdfProgressDialog(Window Window, ProgressBar Bar, TextBlock Status);

    private async void ImportPdf_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null) return;
        if (_document.PageCount >= MaximumPages)
        {
            MessageBox.Show(this,
                $"This notebook already contains the maximum of {MaximumPages} pages. Delete a page or import the PDF into another notebook.",
                "Import PDF", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var picker = new OpenFileDialog
        {
            Title = "Import PDF pages",
            Filter = "PDF documents (*.pdf)|*.pdf",
            Multiselect = false
        };
        if (picker.ShowDialog(this) != true) return;

        await Safely(async () =>
        {
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            PdfSourceInfo source;
            try { source = await PdfImportService.InspectAsync(picker.FileName); }
            finally { Mouse.OverrideCursor = null; }

            PdfImportOptions? options = PromptForPdfImport(source);
            if (options is null) return;
            if (_document.PageCount + options.Pages.Count > MaximumPages)
                throw new InvalidOperationException(
                    $"This import would exceed the notebook limit of {MaximumPages} pages. " +
                    $"Choose at most {MaximumPages - _document.PageCount} pages.");

            using var cancellation = new CancellationTokenSource();
            PdfProgressDialog progressDialog = CreatePdfProgressWindow(source.FileName, options.Pages.Count, cancellation);
            var progress = new Progress<(int Completed, int Total)>(value =>
            {
                progressDialog.Bar.Maximum = value.Total;
                progressDialog.Bar.Value = value.Completed;
                progressDialog.Status.Text = $"Rendering page {value.Completed} of {value.Total}…";
            });
            IsEnabled = false;
            progressDialog.Window.Show();
            IReadOnlyList<RenderedPdfPage> rendered;
            try
            {
                rendered = await PdfImportService.RenderAsync(
                    picker.FileName, options.Pages, options.RenderWidth, progress, cancellation.Token);
            }
            catch (OperationCanceledException)
            {
                _viewModel.StatusText = "PDF import cancelled — the notebook was not changed";
                return;
            }
            finally
            {
                if (progressDialog.Window.IsVisible) progressDialog.Window.Close();
                IsEnabled = true;
                Activate();
            }

            long importedBytes = rendered.Sum(page => page.PngData.LongLength);
            long currentBytes = _embeddedAssets.Values.Sum(value => value.LongLength);
            if (currentBytes + importedBytes > MaximumNotebookAssetBytes)
                throw new InvalidDataException(
                    "The selected PDF pages would make this notebook larger than 500 MB. " +
                    "Import fewer pages or use Standard rendering quality.");

            int insertAt = options.InsertAtEnd ? _document.PageCount : CurrentPageIndex() + 1;
            var later = CapturePageContent(page => page >= insertAt);
            var importedPages = new List<NotebookPage>(rendered.Count);
            foreach (RenderedPdfPage page in rendered)
            {
                string key = $"{Guid.NewGuid():N}.pdf-page.png";
                _embeddedAssets[key] = page.PngData;
                importedPages.Add(new NotebookPage
                {
                    SizeKind = PaperSizeKind.SourcePdf,
                    WidthPoints = page.WidthPoints,
                    HeightPoints = page.HeightPoints,
                    PaperStyle = PaperStyle.Plain,
                    BackgroundAssetKey = key,
                    BackgroundSourceName = source.FileName,
                    BackgroundSourcePage = page.SourceIndex + 1
                });
            }

            _document.Pages.InsertRange(insertAt, importedPages);
            _document.PageCount += importedPages.Count;
            double shift = importedPages.Sum(page =>
                System.Math.Clamp(PageWidth * page.HeightPoints / System.Math.Max(72, page.WidthPoints), 320, 3_200) + PageGap);
            TranslatePageContent(later, shift);
            _autoPageAppendArmed = false;
            ClearGeometrySelection();
            RenderNotebook();
            RecordChange();
            ScrollToPage(insertAt);
            _viewModel.StatusText = $"Imported {rendered.Count} PDF page(s) — annotate with any note tool";
        });
    }

    private PdfImportOptions? PromptForPdfImport(PdfSourceInfo source)
    {
        int remainingPages = System.Math.Max(0, MaximumPages - (_document?.PageCount ?? 0));
        int maximumSelection = System.Math.Min(PdfImportService.MaximumImportPages, remainingPages);
        var all = new RadioButton
        {
            Content = $"All {source.PageCount} pages", IsChecked = source.PageCount <= maximumSelection,
            FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8)
        };
        var selected = new RadioButton
        {
            Content = "Choose pages", IsChecked = source.PageCount > maximumSelection,
            Margin = new Thickness(0, 0, 0, 7)
        };
        var range = new TextBox
        {
            Text = source.PageCount > maximumSelection
                ? (maximumSelection > 1 ? $"1-{maximumSelection}" : "1") : "1",
            IsEnabled = selected.IsChecked == true, FontSize = 14, Height = 36,
            Padding = new Thickness(10, 5, 10, 5)
        };
        selected.Checked += (_, _) => { range.IsEnabled = true; range.Focus(); range.SelectAll(); };
        all.Checked += (_, _) => range.IsEnabled = false;

        var placement = new ComboBox { Height = 36, SelectedIndex = 0, Margin = new Thickness(0, 5, 0, 0) };
        placement.Items.Add("After the current page");
        placement.Items.Add("At the end of the notebook");
        var quality = new ComboBox { Height = 36, SelectedIndex = 1, Margin = new Thickness(0, 5, 0, 0) };
        quality.Items.Add(new ComboBoxItem { Content = "Compact · faster and smaller", Tag = 1200 });
        quality.Items.Add(new ComboBoxItem { Content = "Standard · recommended", Tag = 1600 });
        quality.Items.Add(new ComboBoxItem { Content = "High detail · larger notebook", Tag = 2200 });
        var error = new TextBlock
        {
            Foreground = BrushOf("#B42318"), Margin = new Thickness(0, 8, 0, 0),
            TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed
        };
        var cancel = new Button { Content = "Cancel", Width = 92, Height = 38, IsCancel = true };
        var import = new Button
        {
            Content = "Import pages", Width = 120, Height = 38, IsDefault = true,
            Margin = new Thickness(8, 0, 0, 0), Background = BrushOf("#4F46E5"), Foreground = Brushes.White
        };
        var dialog = new Window
        {
            Owner = this, Title = "Import PDF", Width = 520, Height = 570,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize, Background = BrushOf("#F8FAFC")
        };
        PdfImportOptions? result = null;
        import.Click += (_, _) =>
        {
            try
            {
                IReadOnlyList<int> pages = PageRangeParser.Parse(all.IsChecked == true ? "all" : range.Text, source.PageCount);
                if (pages.Count > maximumSelection)
                    throw new FormatException($"This notebook has room for {maximumSelection} more page(s). Choose fewer PDF pages.");
                int width = (quality.SelectedItem as ComboBoxItem)?.Tag is int value ? value : 1600;
                result = new PdfImportOptions(pages, placement.SelectedIndex == 1, width);
                dialog.DialogResult = true;
            }
            catch (FormatException exception)
            {
                error.Text = exception.Message; error.Visibility = Visibility.Visible;
                range.Focus(); range.SelectAll();
            }
        };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(cancel); buttons.Children.Add(import);
        var content = new StackPanel { Margin = new Thickness(24) };
        content.Children.Add(new TextBlock
        {
            Text = "Bring PDF pages into your notebook", FontSize = 22,
            FontWeight = FontWeights.SemiBold, Foreground = BrushOf("#0F172A")
        });
        content.Children.Add(new TextBlock
        {
            Text = "The PDF becomes a protected page background. Your ink, highlights, text, equations and geometry stay editable above it.",
            Foreground = BrushOf("#64748B"), TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 5, 0, 18)
        });
        content.Children.Add(InfoCard($"{source.FileName}\n{source.PageCount} pages · stored inside the .mathnote file"));
        content.Children.Add(new TextBlock { Text = "Pages", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 16, 0, 9) });
        content.Children.Add(all); content.Children.Add(selected); content.Children.Add(range);
        content.Children.Add(new TextBlock
        {
            Text = $"Examples: 1,3-5 imports pages 1, 3, 4 and 5. This notebook has room for {remainingPages} more page(s).",
            FontSize = 12, Foreground = BrushOf("#64748B"), TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 7, 0, 0)
        });
        content.Children.Add(new TextBlock { Text = "Place pages", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 14, 0, 0) });
        content.Children.Add(placement);
        content.Children.Add(new TextBlock { Text = "Rendering quality", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 14, 0, 0) });
        content.Children.Add(quality); content.Children.Add(error);
        var buttonHost = new Border { Child = buttons, Margin = new Thickness(0, 20, 0, 0) };
        content.Children.Add(buttonHost);
        dialog.Content = content;
        return dialog.ShowDialog() == true ? result : null;
    }

    private static Border InfoCard(string text) => new()
    {
        Background = BrushOf("#EEF2FF"), BorderBrush = BrushOf("#C7D2FE"), BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 11, 14, 11),
        Child = new TextBlock { Text = text, Foreground = BrushOf("#3730A3"), TextWrapping = TextWrapping.Wrap }
    };

    private PdfProgressDialog CreatePdfProgressWindow(string fileName, int total, CancellationTokenSource cancellation)
    {
        var progress = new ProgressBar { Height = 8, Maximum = total, Margin = new Thickness(0, 18, 0, 10) };
        var status = new TextBlock { Text = $"Preparing {total} page(s)…", Foreground = BrushOf("#475569") };
        var cancel = new Button { Content = "Cancel", Width = 92, Height = 36, Margin = new Thickness(0, 18, 0, 0), HorizontalAlignment = HorizontalAlignment.Right };
        cancel.Click += (_, _) => { cancel.IsEnabled = false; cancel.Content = "Cancelling…"; cancellation.Cancel(); };
        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(new TextBlock { Text = "Importing PDF", FontSize = 20, FontWeight = FontWeights.SemiBold });
        root.Children.Add(new TextBlock { Text = fileName, Foreground = BrushOf("#64748B"), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 4, 0, 0) });
        root.Children.Add(progress); root.Children.Add(status); root.Children.Add(cancel);
        var window = new Window
        {
            Owner = this, Title = "Import PDF", Width = 460, Height = 245,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize, Background = Brushes.White, ShowInTaskbar = false,
            Content = root
        };
        window.Closing += (_, _) => cancellation.Cancel();
        return new PdfProgressDialog(window, progress, status);
    }
}
