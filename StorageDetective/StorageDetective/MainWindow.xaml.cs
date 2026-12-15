using StorageDetective.Models;
using StorageDetective.Services;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace StorageDetective;

public partial class MainWindow : Window
{
    private readonly string _databasePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Storage Detective", "storage_results.db");
    private readonly ObservableCollection<ScanEntry> _entries = [];
    private readonly ResultsRepository _repository;
    private CancellationTokenSource? _scanCancellation;
    private bool _isScanning;

    public MainWindow()
    {
        InitializeComponent();
        _repository = new ResultsRepository(_databasePath);
        ResultsGrid.ItemsSource = _entries;
        Loaded += async (_, _) => await LoadResultsAsync();
    }

    private static string SelectedText(ComboBox combo) =>
        (combo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Both";

    private async void StartScan_Click(object sender, RoutedEventArgs e)
    {
        if (_isScanning) return;
        string scope = SelectedText(ScopeCombo);
        _scanCancellation = new CancellationTokenSource();
        _isScanning = true;
        StartButton.IsEnabled = false;
        CancelButton.IsEnabled = true;
        ScanProgress.IsIndeterminate = true;
        ScanStateText.Text = "Starting scan...";
        FilesValue.Text = FoldersValue.Text = ErrorsValue.Text = "0";

        var progress = new Progress<ScanProgress>(p =>
        {
            FilesValue.Text = p.Files.ToString("N0");
            FoldersValue.Text = p.Folders.ToString("N0");
            ErrorsValue.Text = p.Errors.ToString("N0");
            ScanStateText.Text = $"Scanning: {p.CurrentPath}";
        });

        try
        {
            var scanner = new StorageScanner(_databasePath);
            var summary = await Task.Run(() =>
                scanner.ScanAsync(scope, progress, _scanCancellation.Token));
            FilesValue.Text = summary.Files.ToString("N0");
            FoldersValue.Text = summary.Folders.ToString("N0");
            ErrorsValue.Text = summary.Errors.ToString("N0");
            ScanStateText.Text = summary.Cancelled
                ? "Scan cancelled. Partial results were discarded."
                : "Scan completed.";
            await LoadResultsAsync();
        }
        catch (Exception ex)
        {
            ScanStateText.Text = "Scan failed.";
            MessageBox.Show(this, ex.Message, "Storage Detective",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _scanCancellation?.Dispose();
            _scanCancellation = null;
            _isScanning = false;
            StartButton.IsEnabled = true;
            CancelButton.IsEnabled = false;
            ScanProgress.IsIndeterminate = false;
        }
    }

    private void CancelScan_Click(object sender, RoutedEventArgs e)
    {
        _scanCancellation?.Cancel();
        ScanStateText.Text = "Cancellation requested...";
        CancelButton.IsEnabled = false;
    }

    private async Task LoadResultsAsync()
    {
        try
        {
            var rows = await _repository.SearchAsync(
                SelectedText(ResultsScopeCombo), SelectedText(KindCombo), SearchBox.Text);
            _entries.Clear();
            foreach (var row in rows) _entries.Add(row);
        }
        catch (Exception ex)
        {
            if (File.Exists(_databasePath))
                ScanStateText.Text = $"Could not load results: {ex.Message}";
        }
    }

    private async void Search_Click(object sender, RoutedEventArgs e) =>
        await LoadResultsAsync();

    private async void Filter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded && !_isScanning) await LoadResultsAsync();
    }

    private async void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) await LoadResultsAsync();
    }

    protected override void OnClosed(EventArgs e)
    {
        _scanCancellation?.Cancel();
        base.OnClosed(e);
    }
}
