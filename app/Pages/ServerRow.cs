using McServerManager.App.Services;
using McServerManager.Core;
using Microsoft.UI.Xaml;

namespace McServerManager.App.Pages;

/// <summary>Lo que se muestra de un servidor en una lista. Lo que no se puede hacer se oculta.</summary>
public sealed class ServerRow
{
    internal ServerRow(ServerService servers, ServerEntry entry)
    {
        Entry = entry;
        State = servers.StateOf(entry);
        Detail = string.Format(Strings.DetailFormat, entry.Version, ServerCatalog.TypeOf(servers.DirectoryOf(entry)));

        // Mientras arranca o se detiene no se puede actuar sobre él.
        IsBusy = State is ServerState.Starting or ServerState.Stopping;
        BusyVisibility = Visible(IsBusy);
        StartVisibility = Visible(!servers.IsAnyRunning);
        StopVisibility = Visible(State == ServerState.Running);
        DeleteVisibility = Visible(State == ServerState.Stopped);
    }

    public ServerEntry Entry { get; }

    public string Name => Entry.Name;

    public string Detail { get; }

    public ServerState State { get; }

    public bool IsBusy { get; }

    public Visibility BusyVisibility { get; }

    public Visibility StartVisibility { get; }

    public Visibility StopVisibility { get; }

    public Visibility DeleteVisibility { get; }

    private static Visibility Visible(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
}
