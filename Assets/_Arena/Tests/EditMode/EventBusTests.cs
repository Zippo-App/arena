using System;
using Arena.Core;
using NUnit.Framework;

namespace Arena.Tests
{
    public sealed class EventBusTests
    {
        private readonly struct Ping : IGameEvent { }
        private readonly struct Pong : IGameEvent { }

        [Test]
        public void Publish_ReachesOnlySubscribersOfThatEvent()
        {
            var bus = new EventBus();
            int pings = 0, pongs = 0;
            bus.Subscribe<Ping>(_ => pings++);
            bus.Subscribe<Pong>(_ => pongs++);

            bus.Publish(new Ping());

            Assert.AreEqual(1, pings);
            Assert.AreEqual(0, pongs);
        }

        [Test]
        public void Dispose_StopsDelivery()
        {
            var bus = new EventBus();
            int pings = 0;
            IDisposable subscription = bus.Subscribe<Ping>(_ => pings++);

            subscription.Dispose();
            subscription.Dispose();
            bus.Publish(new Ping());

            Assert.AreEqual(0, pings);
        }

        [Test]
        public void Handler_CanUnsubscribeDuringDelivery()
        {
            var bus = new EventBus();
            int first = 0, second = 0;
            IDisposable subscription = null;
            subscription = bus.Subscribe<Ping>(_ => { first++; subscription.Dispose(); });
            bus.Subscribe<Ping>(_ => second++);

            bus.Publish(new Ping());
            bus.Publish(new Ping());

            Assert.AreEqual(1, first);
            Assert.AreEqual(2, second);
        }
    }
}
