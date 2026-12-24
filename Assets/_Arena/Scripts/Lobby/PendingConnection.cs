using System;
using System.Threading;
using System.Threading.Tasks;
using Arena.Core;

namespace Arena.Lobby
{
    /// <summary>Waits for a connector without blocking the game, and never leaves a link open by mistake.</summary>
    internal sealed class PendingConnection<T> where T : class
    {
        private readonly CancellationTokenSource _cancellation = new CancellationTokenSource();
        private readonly Task<T> _task;
        private readonly Action<T> _discard;
        private bool _isOver;

        public PendingConnection(Func<CancellationToken, Task<T>> start, Action<T> discard)
        {
            _task = start(_cancellation.Token);
            _discard = discard;
        }

        /// <summary>Calls one of the two actions, once, when the result is known.</summary>
        public void Poll(Action<T> succeeded, Action<LobbyResult> failed)
        {
            if (_isOver || !_task.IsCompleted) return;
            _isOver = true;
            if (_task.Status == TaskStatus.RanToCompletion) succeeded(_task.Result);
            else failed((_task.Exception?.InnerException as RoomConnectionException)?.Reason ?? LobbyResult.ConnectionFailed);
        }

        public void Abandon()
        {
            if (_isOver) return;
            _isOver = true;
            _cancellation.Cancel();
            if (_task.Status == TaskStatus.RanToCompletion) _discard(_task.Result);
        }
    }
}
