using Storage.Core.Data;

namespace Storage.App.Views;

// Not in the Shell: every page there reads the database, which is what is not working.
public partial class StartupErrorPage : ContentPage
{
    private readonly DatabaseStartup _database;
    private readonly Action _onReady;

    public StartupErrorPage(DatabaseStartup database, Action onReady)
    {
        InitializeComponent();
        _database = database;
        _onReady = onReady;
        ShowReason();
    }

    private void OnTryAgainClicked(object? sender, EventArgs e)
    {
        if (_database.TryMigrate())
            _onReady();
        else
            ShowReason();
    }

    // The system's own words, in English, as under the app's other error messages.
    private void ShowReason() => ReasonLabel.Text = _database.Failure?.Message;
}
