using Microsoft.AspNetCore.Components.Server.Circuits;
using BoardGames.App.ViewModels;

namespace BoardGames.App.Infrastructure;

/// <summary>
/// Tells the page's view model when its SignalR connection drops or comes back, so an online
/// opponent sees "lost connection" straight away instead of when the circuit is finally disposed.
/// </summary>
public sealed class OnlineConnectionHandler(HomeViewModel viewModel) : CircuitHandler
{
    public override Task OnConnectionDownAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        viewModel.OnConnectionDown();
        return Task.CompletedTask;
    }

    public override Task OnConnectionUpAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        viewModel.OnConnectionUp();
        return Task.CompletedTask;
    }
}
