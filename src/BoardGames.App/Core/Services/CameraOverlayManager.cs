using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace BoardGames.App.Core.Services
{
    /// <summary>
    /// Manages camera overlay state and timing for cinematic effects.
    /// </summary>
    public sealed class CameraOverlayManager : IDisposable
    {
        private readonly ILogger<CameraOverlayManager>? _logger;
        private CancellationTokenSource? _cts;

        public CameraOverlayManager(ILogger<CameraOverlayManager>? logger = null)
        {
            _logger = logger;
        }

        public bool ShowCameraFlash { get; private set; }
        public bool ShowVictoryHold { get; private set; }
        public string? OverlayText { get; private set; }
        public string? CueMessage { get; private set; }

        public void SetCueMessage(string cueMessage, Action stateChanged)
        {
            CueMessage = cueMessage;
            stateChanged();
        }

        public void ClearCueMessage()
        {
            CueMessage = null;
        }

        public void TriggerFlash(string overlayText, string cueMessage, int durationMs, Action stateChanged)
        {
            Cancel();
            ShowVictoryHold = false;
            ShowCameraFlash = true;
            OverlayText = overlayText;
            CueMessage = cueMessage;
            stateChanged();
            _cts = new CancellationTokenSource();
            // Fire-and-forget: we now handle potential exceptions via the logger in ExecuteAfterDelayAsync.
            _ = ExecuteAfterDelayAsync(durationMs, _cts.Token, () =>
            {
                ShowCameraFlash = false;
                OverlayText = null;
                stateChanged();
                return Task.CompletedTask;
            });
        }

        public void ShowVictory(string overlayText, string cueMessage, int durationMs, Action stateChanged)
        {
            Cancel();
            ShowCameraFlash = false;
            ShowVictoryHold = true;
            OverlayText = overlayText;
            CueMessage = cueMessage;
            stateChanged();
            _cts = new CancellationTokenSource();
            // Fire-and-forget: we now handle potential exceptions via the logger in ExecuteAfterDelayAsync.
            _ = ExecuteAfterDelayAsync(durationMs, _cts.Token, () =>
            {
                ShowVictoryHold = false;
                OverlayText = null;
                stateChanged();
                return Task.CompletedTask;
            });
        }

        public void Cancel()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
            ShowCameraFlash = false;
            ShowVictoryHold = false;
            OverlayText = null;
        }

        /// <summary>Cancel and also clear the cue message (a fresh game, or leaving CvC).</summary>
        public void Reset()
        {
            Cancel();
            CueMessage = null;
        }

        private async Task ExecuteAfterDelayAsync(int delayMs, CancellationToken token, Func<Task> action)
        {
            try
            {
                await Task.Delay(delayMs, token);
                if (!token.IsCancellationRequested)
                {
                    await action();
                }
            }
            catch (OperationCanceledException)
            {
                // Normal cancellation, no-op
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Camera overlay transition failed with an exception.");
            }
        }

        public void Dispose() => Cancel();
    }
}
