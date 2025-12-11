using System.IO;
using System.Windows;
using System.Windows.Controls;
using ii.CompleteDestruction;

namespace hpiconex;

public partial class MainWindow : Window
{
    private readonly string _archivePath;
    private readonly CancellationTokenSource _cts = new();

    public MainWindow(string archivePath)
    {
        InitializeComponent();
        _archivePath = archivePath;
        
        Closing += (s, e) => _cts.Cancel();
        Loaded += async (s, e) => await ExtractAsync();
    }

    private void UpdateProgress(double percentage)
    {
        var totalWidth = ProgressFill.Parent is Grid grid ? grid.ActualWidth : 530;
        var fillWidth = (percentage / 100.0) * totalWidth;
        
        ProgressFill.Width = fillWidth;
        ProgressHighlight.Width = fillWidth;
    }

    private async Task ExtractAsync()
    {
        var fileName = Path.GetFileNameWithoutExtension(_archivePath);
        var directory = Path.GetDirectoryName(_archivePath) ?? Environment.CurrentDirectory;
        var outputFolder = Path.Combine(directory, fileName);

        PathLabel.Text = outputFolder + @"\";
        FileLabel.Text = "Reading archive...";
        UpdateProgress(0);

        try
        {
            var hpiProcessor = new HpiProcessor();
            
            // Read archive on background thread
            var archive = await Task.Run(() => hpiProcessor.Read(_archivePath, false), _cts.Token);

            if (archive == null || archive.Files.Count == 0)
            {
                MessageBox.Show(
                    "No files found in archive.",
                    "hpiconex",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                Close();
                return;
            }

            Directory.CreateDirectory(outputFolder);

            var totalFiles = archive.Files.Count;
            var extractedCount = 0;
            var errors = new List<string>();

            foreach (var file in archive.Files)
            {
                if (_cts.Token.IsCancellationRequested)
                    break;

                try
                {
                    FileLabel.Text = file.RelativePath;
                    
                    var outputPath = Path.Combine(outputFolder, file.RelativePath);
                    var outputDir = Path.GetDirectoryName(outputPath);

                    if (!string.IsNullOrEmpty(outputDir))
                    {
                        Directory.CreateDirectory(outputDir);
                    }

                    await Task.Run(() => File.WriteAllBytes(outputPath, file.Data), _cts.Token);
                    
                    extractedCount++;
                    var progress = (extractedCount * 100.0) / totalFiles;
                    UpdateProgress(progress);

                    // Small delay to make progress visible for fast extractions
                    if (totalFiles < 50)
                    {
                        await Task.Delay(10, _cts.Token);
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    errors.Add($"{file.RelativePath}: {ex.Message}");
                }
            }

            if (!_cts.Token.IsCancellationRequested)
            {
                UpdateProgress(100);
                FileLabel.Text = $"Complete! Extracted {extractedCount} files.";

                if (errors.Count > 0)
                {
                    var errorMsg = $"Extracted {extractedCount}/{totalFiles} files with {errors.Count} error(s):\n\n" +
                                   string.Join("\n", errors.Take(10));
                    if (errors.Count > 10)
                        errorMsg += $"\n... and {errors.Count - 10} more errors";

                    MessageBox.Show(errorMsg, "hpiconex - Completed with Errors",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }

                // Auto-close after a brief delay
                await Task.Delay(800);
                Close();
            }
        }
        catch (OperationCanceledException)
        {
            // User cancelled, just close
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Error extracting archive:\n\n{ex.Message}",
                "hpiconex - Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Close();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _cts.Dispose();
        base.OnClosed(e);
    }
}
