using McServerManager.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace McServerManager.App;

public sealed partial class StatusBadge : UserControl
{
    public StatusBadge()
    {
        InitializeComponent();
        State = ServerState.Stopped;
    }

    public ServerState State
    {
        get;
        set
        {
            field = value;
            Running.Visibility = value == ServerState.Running ? Visibility.Visible : Visibility.Collapsed;
            Starting.Visibility = value == ServerState.Starting ? Visibility.Visible : Visibility.Collapsed;
            Stopping.Visibility = value == ServerState.Stopping ? Visibility.Visible : Visibility.Collapsed;
            Stopped.Visibility = value == ServerState.Stopped ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
