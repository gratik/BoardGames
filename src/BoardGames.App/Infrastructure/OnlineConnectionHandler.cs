using Microsoft.AspNetCore.Components.Server.Circuits;
using BoardGames.App.ViewModels;
using Microsoft.Extensions.Logging;

namespace BoardGames.App.Infrastructure;

/// <summary>
/// Tells the page's view model when its SignalR connection drops or comes back, so an online
/// opponent sees "lost connection" straight away instead of when the circuit is finally disposed.
/// </summary>
public sealed class OnlineConnectionHandler(HomeViewModel viewModel, ILogger<OnlineConnectionHandler> logger) : CircuitHandler
{
    public override Task OnConnectionDownAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        logger.LogInformation("Circuit connection down: {CircuitId}", circuit.Id);
        viewModel.OnConnectionDown();
        return Task.CompletedTask;
    }

    public override Task OnConnectionUpAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        logger.LogInformation("Circuit connection up: {CircuitId}", circuit.Id);
        viewModel.OnConnectionUp();
        return Task.CompletedTask;
    }
}
