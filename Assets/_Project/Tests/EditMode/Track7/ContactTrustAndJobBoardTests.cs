using System.Collections.Generic;
using NUnit.Framework;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Jobs;

namespace Cuidacoches.Tests.EditMode.Track7
{
    public class ContactTrustAndJobBoardTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [TearDown]
        public void TearDown() => EventBus.ClearAll();

        [Test]
        public void ContactTrustState_ClampsBetween0And100_AndMapsThresholds30_60_90()
        {
            var trust = new ContactTrustState();
            Assert.AreEqual(0, trust.GetTrust(ContactTrustState.ContactElNegro));
            Assert.AreEqual(ContactTrustTier.Unknown, trust.GetTier(ContactTrustState.ContactElNegro));

            trust.SetTrust(ContactTrustState.ContactElNegro, 29);
            Assert.AreEqual(ContactTrustTier.Unknown, trust.GetTier(ContactTrustState.ContactElNegro));

            trust.AddTrust(ContactTrustState.ContactElNegro, 1);
            Assert.AreEqual(30, trust.GetTrust(ContactTrustState.ContactElNegro));
            Assert.AreEqual(ContactTrustTier.Known, trust.GetTier(ContactTrustState.ContactElNegro));

            trust.SetTrust(ContactTrustState.ContactElNegro, 60);
            Assert.AreEqual(ContactTrustTier.Trusted, trust.GetTier(ContactTrustState.ContactElNegro));

            trust.SetTrust(ContactTrustState.ContactElNegro, 90);
            Assert.AreEqual(ContactTrustTier.InnerCircle, trust.GetTier(ContactTrustState.ContactElNegro));

            Assert.AreEqual(100, trust.AddTrust(ContactTrustState.ContactElNegro, 50));
            Assert.AreEqual(0, trust.AddTrust(ContactTrustState.ContactElNegro, -500));

            var snap = trust.ExportSnapshot();
            trust.SetTrust(ContactTrustState.ContactCaboSosa, 75);
            trust.RestoreSnapshot(snap);
            Assert.AreEqual(0, trust.GetTrust(ContactTrustState.ContactCaboSosa));
        }

        [Test]
        public void ContactTrustState_DisplayNamesMatchThreeContacts()
        {
            var trust = new ContactTrustState();
            Assert.AreEqual("El Negro", trust.GetDisplayName(ContactTrustState.ContactElNegro));
            Assert.AreEqual("La Beba", trust.GetDisplayName(ContactTrustState.ContactLaBeba));
            Assert.AreEqual("El Cabo Sosa", trust.GetDisplayName(ContactTrustState.ContactCaboSosa));
            Assert.IsTrue(trust.IsKnownContact(ContactTrustState.ContactElNegro));
            Assert.IsTrue(trust.IsKnownContact(ContactTrustState.ContactLaBeba));
            Assert.IsTrue(trust.IsKnownContact(ContactTrustState.ContactCaboSosa));
            Assert.IsFalse(trust.IsKnownContact("desconocido"));
        }

        [Test]
        public void StreetJobBoard_LimitsActiveJobsToTwo()
        {
            var trust = new ContactTrustState();
            var board = new StreetJobBoard(StreetJobCatalog.CreateDefaultCatalog(), trust, new WalletSystem(0), 42);

            board.RotateOnTimeBlock(1, TimeBlock.Morning);
            Assert.AreEqual(StreetJobBoard.MaxActiveJobs, board.ActiveJobs.Count);

            board.RotateOnTimeBlock(1, TimeBlock.Afternoon);
            Assert.LessOrEqual(board.ActiveJobs.Count, StreetJobBoard.MaxActiveJobs);
        }

        [Test]
        public void StreetJobBoard_RotateOnTimeBlock_IsIdempotentForSameDayAndBlock()
        {
            var trust = new ContactTrustState();
            var board = new StreetJobBoard(StreetJobCatalog.CreateDefaultCatalog(), trust, new WalletSystem(0), 42);
            int assignedEvents = 0;
            EventBus.Subscribe<StreetJobUpdatedEvent>(e =>
            {
                if (e.Status == "Assigned") assignedEvents++;
            });

            var first = board.RotateOnTimeBlock(1, TimeBlock.Morning);
            int initialRemaining = board.ActiveJobs[0].BlocksRemaining;
            var second = board.RotateOnTimeBlock(1, TimeBlock.Morning);

            Assert.AreEqual(2, first.Count);
            Assert.AreEqual(0, second.Count);
            Assert.AreEqual(2, assignedEvents);
            Assert.AreEqual(initialRemaining, board.ActiveJobs[0].BlocksRemaining);
        }

        [Test]
        public void StreetJobBoard_ExpiresJobsAfterConfiguredBlocks_AndPublishesExpiredEvent()
        {
            var catalog = new List<StreetJobDefinition>
            {
                new StreetJobDefinition("job_exp_1", ContactTrustState.ContactElNegro, StreetJobObjectiveType.LootCars, 1, 50, 10, 10, expiresAfterBlocks: 2, minTrust: 0, messageKey: "sms_1")
            };
            var board = new StreetJobBoard(catalog, new ContactTrustState(), new WalletSystem(0), 1);
            var expiredIds = new List<string>();
            EventBus.Subscribe<StreetJobUpdatedEvent>(e =>
            {
                if (e.Status == "Expired") expiredIds.Add(e.JobId);
            });

            board.RotateOnTimeBlock(1, TimeBlock.Morning);
            Assert.AreEqual(1, board.ActiveJobs.Count);
            Assert.AreEqual(2, board.ActiveJobs[0].BlocksRemaining);

            board.RotateOnTimeBlock(1, TimeBlock.Afternoon);
            Assert.AreEqual(1, board.ActiveJobs.Count);
            Assert.AreEqual(1, board.ActiveJobs[0].BlocksRemaining);

            board.RotateOnTimeBlock(1, TimeBlock.Night);
            Assert.AreEqual(1, expiredIds.Count);
            Assert.AreEqual("job_exp_1", expiredIds[0]);
            Assert.AreEqual(1, board.ExpiredCount);
        }

        [Test]
        public void StreetJobBoard_ProgressesAndCompletesOnMatchingEvents_PaysWalletWithTrustBonus()
        {
            var trust = new ContactTrustState();
            trust.SetTrust(ContactTrustState.ContactLaBeba, 60); // Trusted -> 1.20x
            var wallet = new WalletSystem(10);
            var catalog = new List<StreetJobDefinition>
            {
                new StreetJobDefinition("job_park_2", ContactTrustState.ContactLaBeba, StreetJobObjectiveType.ParkCars, 2, 100, 20, 12, expiresAfterBlocks: 2, minTrust: 0, messageKey: "sms_beba")
            };
            var board = new StreetJobBoard(catalog, trust, wallet, 7);

            StreetJobCompletedEvent completedEvt = default;
            int progressEvents = 0;
            EventBus.Subscribe<StreetJobUpdatedEvent>(e =>
            {
                if (e.Status == "Progressed") progressEvents++;
            });
            EventBus.Subscribe<StreetJobCompletedEvent>(e => completedEvt = e);

            board.RotateOnTimeBlock(1, TimeBlock.Morning);
            var none = board.ReportProgress(StreetJobObjectiveType.ParkCars, 1);
            Assert.AreEqual(0, none.Count);
            Assert.AreEqual(1, progressEvents);

            var done = board.ReportProgress(StreetJobObjectiveType.ParkCars, 1);
            Assert.AreEqual(1, done.Count);
            Assert.AreEqual(0, board.ActiveJobs.Count);
            Assert.AreEqual(1, board.CompletedCount);
            Assert.AreEqual(120, completedEvt.CashReward);
            Assert.AreEqual(130, wallet.Balance);
            Assert.AreEqual(72, completedEvt.NewContactTrust);
            Assert.AreEqual(72, trust.GetTrust(ContactTrustState.ContactLaBeba));
        }

        [Test]
        public void StreetJobBoard_FiltersByMinTrustAndIllegalZoneAndAcceptedBribe()
        {
            var trust = new ContactTrustState();
            var catalog = new List<StreetJobDefinition>
            {
                new StreetJobDefinition("locked_job", ContactTrustState.ContactElNegro, StreetJobObjectiveType.LootCars, 1, 50, 10, 10, minTrust: 60),
                new StreetJobDefinition("dp_job", ContactTrustState.ContactLaBeba, StreetJobObjectiveType.ParkCars, 1, 50, 10, 10, minTrust: 0, requireIllegalZone: true),
                new StreetJobDefinition("bribe_job", ContactTrustState.ContactCaboSosa, StreetJobObjectiveType.ResolveBribe, 1, 50, 10, 10, minTrust: 0, requireAcceptedBribe: true)
            };
            var board = new StreetJobBoard(catalog, trust, new WalletSystem(0), 5);
            board.RotateOnTimeBlock(1, TimeBlock.Morning);

            Assert.AreEqual(2, board.ActiveJobs.Count);
            for (int i = 0; i < board.ActiveJobs.Count; i++)
            {
                Assert.AreNotEqual("locked_job", board.ActiveJobs[i].Definition.JobId);
            }

            Assert.AreEqual(0, board.ReportProgress(StreetJobObjectiveType.ParkCars, 1, isIllegalZone: false).Count);
            Assert.AreEqual(0, board.ReportProgress(StreetJobObjectiveType.ResolveBribe, 1, bribeAccepted: false).Count);

            Assert.AreEqual(1, board.ReportProgress(StreetJobObjectiveType.ParkCars, 1, isIllegalZone: true).Count);
            Assert.AreEqual(1, board.ReportProgress(StreetJobObjectiveType.ResolveBribe, 1, bribeAccepted: true).Count);
        }

        [Test]
        public void StreetJobBoard_EmitsPhoneMessageReceivedEventWithoutBurnerPhoneUI()
        {
            var messages = new List<PhoneMessageReceivedEvent>();
            EventBus.Subscribe<PhoneMessageReceivedEvent>(e => messages.Add(e));

            var catalog = new List<StreetJobDefinition>
            {
                new StreetJobDefinition("job_sms", ContactTrustState.ContactElNegro, StreetJobObjectiveType.ScratchCars, 1, 40, 15, 10, messageKey: "sms_job_negro_scratch_2")
            };
            var board = new StreetJobBoard(catalog, new ContactTrustState(), new WalletSystem(0), 1);
            board.RotateOnTimeBlock(1, TimeBlock.Morning);
            board.ReportProgress(StreetJobObjectiveType.ScratchCars, 1);

            Assert.AreEqual(2, messages.Count);
            Assert.AreEqual("El Negro", messages[0].Sender);
            Assert.AreEqual("sms_job_negro_scratch_2", messages[0].MessageKey);
            Assert.AreEqual(StreetJobBoard.JobCompletedMessageKey, messages[1].MessageKey);
        }

        [Test]
        public void StreetJobBoard_HandlesNullWalletAndEmptyCatalogSafely()
        {
            var emptyBoard = new StreetJobBoard(new List<StreetJobDefinition>(), new ContactTrustState(), null, 1);
            Assert.DoesNotThrow(() => emptyBoard.RotateOnTimeBlock(1, TimeBlock.Morning));
            Assert.AreEqual(0, emptyBoard.ActiveJobs.Count);

            var catalog = new List<StreetJobDefinition>
            {
                new StreetJobDefinition("null_wallet_job", ContactTrustState.ContactLaBeba, StreetJobObjectiveType.LootCars, 1, 60, 10, 10)
            };
            var board = new StreetJobBoard(catalog, new ContactTrustState(), null, 1);
            board.RotateOnTimeBlock(1, TimeBlock.Morning);

            StreetJobCompletedEvent completed = default;
            EventBus.Subscribe<StreetJobCompletedEvent>(e => completed = e);

            Assert.DoesNotThrow(() => board.ReportProgress(StreetJobObjectiveType.LootCars, 0));
            Assert.AreEqual(1, board.ActiveJobs.Count);

            Assert.DoesNotThrow(() => board.ReportProgress(StreetJobObjectiveType.LootCars, 1));
            Assert.AreEqual("null_wallet_job", completed.JobId);
            Assert.AreEqual(60, completed.CashReward);
        }
    }
}
