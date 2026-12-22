using System;
using NUnit.Framework;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Tests.EditMode.Core
{
    public class EventBusTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void Publish_DeliversEventToSubscribedHandler()
        {
            MoneyChangedEvent received = default;
            EventBus.Subscribe<MoneyChangedEvent>(e => received = e);

            EventBus.Publish(new MoneyChangedEvent(150, 50, TransactionSource.ParkingTip));

            Assert.AreEqual(150, received.NewBalance);
            Assert.AreEqual(50, received.Delta);
            Assert.AreEqual(TransactionSource.ParkingTip, received.Source);
        }

        [Test]
        public void Unsubscribe_DuringPublish_DoesNotThrowOrSkipRemainingHandlers()
        {
            int secondCalls = 0;
            Action<MoneyChangedEvent> first = null;
            first = _ => EventBus.Unsubscribe(first);
            EventBus.Subscribe(first);
            EventBus.Subscribe<MoneyChangedEvent>(_ => secondCalls++);

            Assert.DoesNotThrow(() => EventBus.Publish(new MoneyChangedEvent(10, 10, TransactionSource.ParkingTip)));
            Assert.AreEqual(1, secondCalls);
        }

        [Test]
        public void Publish_WithNoSubscribers_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => EventBus.Publish(new ParkingCompletedEvent("cuadra_1", ParkingGrade.Good, 20, 12, false)));
        }
    }
}
