using System;
using System.Collections.Generic;

namespace Arena.Core
{
    /// <summary>Marker for messages exchanged between modules. Prefer readonly structs.</summary>
    public interface IGameEvent { }

    /// <summary>
    /// The only channel through which UI, lobby/netcode, combat, VFX/audio and rigs notify each other.
    /// </summary>
    public interface IEventBus
    {
        /// <summary>Dispose the returned token to unsubscribe.</summary>
        IDisposable Subscribe<T>(Action<T> handler) where T : IGameEvent;
        void Publish<T>(T gameEvent) where T : IGameEvent;
    }

    /// <summary>Synchronous bus. Main thread only.</summary>
    public sealed class EventBus : IEventBus
    {
        private readonly Dictionary<Type, Delegate> _handlers = new Dictionary<Type, Delegate>();

        public IDisposable Subscribe<T>(Action<T> handler) where T : IGameEvent
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));

            _handlers.TryGetValue(typeof(T), out Delegate current);
            _handlers[typeof(T)] = Delegate.Combine(current, handler);
            return new Subscription(() => Unsubscribe(handler));
        }

        public void Publish<T>(T gameEvent) where T : IGameEvent
        {
            // Delegates are immutable: handlers may subscribe or unsubscribe while an event is being delivered.
            if (_handlers.TryGetValue(typeof(T), out Delegate current))
                ((Action<T>)current).Invoke(gameEvent);
        }

        private void Unsubscribe<T>(Action<T> handler) where T : IGameEvent
        {
            if (!_handlers.TryGetValue(typeof(T), out Delegate current)) return;

            Delegate remaining = Delegate.Remove(current, handler);
            if (remaining == null) _handlers.Remove(typeof(T));
            else _handlers[typeof(T)] = remaining;
        }

        private sealed class Subscription : IDisposable
        {
            private Action _unsubscribe;

            public Subscription(Action unsubscribe) => _unsubscribe = unsubscribe;

            public void Dispose()
            {
                _unsubscribe?.Invoke();
                _unsubscribe = null;
            }
        }
    }
}
