using System.Collections.Specialized;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Launcher.ViewModels;

namespace Launcher.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (DataContext is MainViewModel vm)
        {
            vm.RequestFilePickerAsync = async () =>
            {
                var topLevel = TopLevel.GetTopLevel(this);
                if (topLevel == null) return null;

                var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                {
                    Title = "Select Warcraft III executable",
                    AllowMultiple = false,
                    FileTypeFilter =
                    [
                        new FilePickerFileType("Warcraft III Executable")
                        {
                            Patterns = ["Warcraft III.exe", "war3.exe", "*.exe"]
                        },
                        new FilePickerFileType("All files")
                        {
                            Patterns = ["*.*"]
                        }
                    ]
                });

                return files.Count > 0 ? files[0].Path.LocalPath : null;
            };

            // Auto-scroll logs when new entries arrive
            if (vm.LogEntries is INotifyCollectionChanged notifyCollection)
            {
                notifyCollection.CollectionChanged += (_, _) =>
                {
                    Dispatcher.UIThread.Post(() =>
                    {
                        var scrollViewer = this.FindControl<ScrollViewer>("LogScrollViewer");
                        scrollViewer?.ScrollToEnd();
                    });
                };
            }
        }
    }
}