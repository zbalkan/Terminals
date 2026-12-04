using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Data;
using Terminals.Data.DB;
using Terminals.Data.History;
using Terminals.History;
using Tests.FilePersisted;

namespace Tests.SqlPersisted
{
    /// <summary>
    ///This is a test class for database implementation of connection history
    ///</summary>
    [TestClass]
    public class ConnectionsHistoryTest : TestsLab
    {
        private int historyRecordedCount;

        private int historyClearReported;

        [TestInitialize]
        public void TestInitialize()
        {
            this.InitializeTestLab();
            this.historyRecordedCount = 0;
            this.PrimaryHistory.HistoryRecorded += new HistoryRecorded(this.ConnectionHistory_OnHistoryRecorded);
        }

        private IConnectionHistory PrimaryHistory { get { return this.PrimaryPersistence.ConnectionHistory; } }

        private void ConnectionHistory_OnHistoryRecorded(HistoryRecordedEventArgs args)
        {
            this.historyRecordedCount++;
        }

        [TestCleanup]
        public void TestClose()
        {
            this.ClearTestLab();
        }

        [TestMethod]
        public void HistoryCommitTest()
        {
            DbFavorite favorite = this.AddFavoriteToPrimaryPersistence();

            var first = new DateTime(2026, 1, 1, 12, 0, 0, 950, DateTimeKind.Utc);
            using (InjectionDateTime.SetTestDateTime(first))
                this.PrimaryHistory.RecordHistoryItem(favorite);
            using (InjectionDateTime.SetTestDateTime(first))
                this.PrimaryHistory.RecordHistoryItem(favorite);
            using (InjectionDateTime.SetTestDateTime(first.AddMilliseconds(-100)))
                this.PrimaryHistory.RecordHistoryItem(favorite);

            Assert.AreEqual(3, this.historyRecordedCount, "History notifications were not reported");
            Assert.AreEqual(1, this.GetExpectedHistoryCount(), "Same-second history was not deduplicated");

            using (InjectionDateTime.SetTestDateTime(first.AddMilliseconds(100)))
                this.PrimaryHistory.RecordHistoryItem(favorite);
            Assert.AreEqual(4, this.historyRecordedCount, "History notification was not reported");
            Assert.AreEqual(2, this.GetExpectedHistoryCount(), "Adjacent-second history was not retained");

            this.PrimaryFavorites.Delete(favorite);
            int expectedCountAfter = this.GetExpectedHistoryCount();
            Assert.AreEqual(0, expectedCountAfter, "Favorite history wasn't deleted from database");
        }

        private int GetExpectedHistoryCount()
        {
            return this.CheckDatabase
                .Database.SqlQuery<int>("select Count(FavoriteId) from History")
                .FirstOrDefault();
        }

        [TestMethod]
        public void HistoryEqualsOnDifferentTimeZones()
        {
            DateTime recorded = new DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Local).ToUniversalTime();
            using (InjectionDateTime.SetTestDateTime(recorded))
                this.RecordHistory();

            using (InjectionDateTime.SetTestDateTime(recorded.AddSeconds(1)))
            {
                IFavorite resultFavorite = this.SecondaryPersistence.ConnectionHistory
                    .GetDateItems(HistoryIntervals.TODAY)
                    .First();

                Assert.IsNotNull(resultFavorite, "History favorite wasn't resolved");
                var recordedHistory = this.CheckDatabase.Database.SqlQuery<DateTime>("select Date from History")
                    .First();
                Assert.AreEqual(recorded, recordedHistory, "Correct date wasn't delivered to the store");
            }
        }

        [TestMethod]
        public void ClearHistoryTest()
        {
            this.PrimaryHistory.HistoryClear += new Action(PrimaryHistory_HistoryClear);
            using (InjectionDateTime.SetTestDateTime())
            {
                this.RecordHistory();
                this.PrimaryHistory.Clear();
                int historyItems = this.PrimaryPersistence.ConnectionHistory.
                    GetDateItems(HistoryIntervals.TODAY).Count;
                Assert.AreEqual(0, historyItems, "SQL history wasnt clear properly");
                Assert.AreEqual(1, historyClearReported, "History clear wasnt reported properly");
            }
        }
        
        [TestMethod]
        public void ClearHistoryInvalidatesLoadedHistoricalGroup()
        {
            DbFavorite favorite = this.RecordYesterday();
            Assert.IsTrue(this.PrimaryHistory.GetDateItems(HistoryIntervals.YESTERDAY)
                .Any(item => item.Id == ((IFavorite)favorite).Id), "Historical group was not populated");

            int notifications = 0;
            int countAtNotification = -1;
            this.PrimaryHistory.HistoryClear += () =>
            {
                notifications++;
                countAtNotification = this.PrimaryHistory.GetDateItems(HistoryIntervals.YESTERDAY).Count;
            };

            this.PrimaryHistory.Clear();
            Assert.AreEqual(0, this.GetExpectedHistoryCount(), "Database history was not cleared");
            Assert.AreEqual(1, notifications, "Clear notification was not raised exactly once");
            Assert.AreEqual(0, countAtNotification, "Clear notification exposed stale historical records");
            Assert.AreEqual(0, this.PrimaryHistory.GetDateItems(HistoryIntervals.YESTERDAY).Count);
        }

        [TestMethod]
        public void HistoricalGroupReflectsClearFromAnotherPersistence()
        {
            DbFavorite favorite = this.RecordYesterday();
            Assert.IsTrue(this.PrimaryHistory.GetDateItems(HistoryIntervals.YESTERDAY)
                .Any(item => item.Id == ((IFavorite)favorite).Id), "Historical group was not populated");

            this.SecondaryPersistence.ConnectionHistory.Clear();
            Assert.AreEqual(0, this.GetExpectedHistoryCount(), "Database history was not cleared");
            Assert.AreEqual(0, this.PrimaryHistory.GetDateItems(HistoryIntervals.YESTERDAY).Count,
                "Historical group retained records cleared by another persistence instance");
        }

        [TestMethod]
        public void HistoricalGroupExcludesDeletedFavorite()
        {
            DbFavorite favorite = this.RecordYesterday();
            Assert.IsTrue(this.PrimaryHistory.GetDateItems(HistoryIntervals.YESTERDAY)
                .Any(item => item.Id == ((IFavorite)favorite).Id), "Historical group was not populated");

            this.PrimaryFavorites.Delete(favorite);
            Assert.AreEqual(0, this.GetExpectedHistoryCount(), "Favorite history was not deleted");
            Assert.IsFalse(this.PrimaryHistory.GetDateItems(HistoryIntervals.YESTERDAY)
                .Any(item => item.Id == ((IFavorite)favorite).Id), "Historical group retained a deleted favorite");
        }

        [TestMethod]
        public void HistoricalGroupReflectsNewRecordsAfterEmptyRead()
        {
            DbFavorite favorite = this.AddFavoriteToPrimaryPersistence();
            Assert.AreEqual(0, this.PrimaryHistory.GetDateItems(HistoryIntervals.YESTERDAY).Count);

            HistoryInterval interval = HistoryIntervals.GetIntervalByName(HistoryIntervals.YESTERDAY);
            DateTime from = interval.From;
            DateTime recorded = from.AddTicks((interval.To - from).Ticks / 2);
            using (InjectionDateTime.SetTestDateTime(recorded))
                this.SecondaryPersistence.ConnectionHistory.RecordHistoryItem(favorite);

            Assert.AreEqual(1, this.GetExpectedHistoryCount(), "History record was not saved");
            CollectionAssert.AreEqual(new[] { ((IFavorite)favorite).Id },
                this.PrimaryHistory.GetDateItems(HistoryIntervals.YESTERDAY).Select(item => item.Id).ToArray());
        }

        [TestMethod]
        public void HistoricalGroupsFollowCalendarDayRollover()
        {
            DbFavorite favorite = this.AddFavoriteToPrimaryPersistence();
            DateTime recorded = new DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Local).ToUniversalTime();
            DateTime nextDay = new DateTime(2026, 1, 16, 12, 0, 0, DateTimeKind.Local).ToUniversalTime();
            Guid[] expected = { ((IFavorite)favorite).Id };

            using (InjectionDateTime.SetTestDateTime(recorded))
                this.PrimaryHistory.RecordHistoryItem(favorite);

            using (InjectionDateTime.SetTestDateTime(recorded.AddSeconds(1)))
            {
                CollectionAssert.AreEqual(expected,
                    this.PrimaryHistory.GetDateItems(HistoryIntervals.TODAY).Select(item => item.Id).ToArray());
                Assert.AreEqual(0, this.PrimaryHistory.GetDateItems(HistoryIntervals.YESTERDAY).Count);
            }

            using (InjectionDateTime.SetTestDateTime(nextDay))
            {
                Assert.AreEqual(0, this.PrimaryHistory.GetDateItems(HistoryIntervals.TODAY).Count);
                CollectionAssert.AreEqual(expected,
                    this.PrimaryHistory.GetDateItems(HistoryIntervals.YESTERDAY).Select(item => item.Id).ToArray());
            }

            Assert.AreEqual(1, this.GetExpectedHistoryCount(), "Rollover must not change stored history");
        }

        private DbFavorite RecordYesterday()
        {
            DbFavorite favorite = this.AddFavoriteToPrimaryPersistence();
            HistoryInterval interval = HistoryIntervals.GetIntervalByName(HistoryIntervals.YESTERDAY);
            DateTime from = interval.From;
            DateTime to = interval.To;
            DateTime recorded = from.AddTicks((to - from).Ticks / 2);
            using (InjectionDateTime.SetTestDateTime(recorded))
                this.PrimaryHistory.RecordHistoryItem(favorite);
            return favorite;
        }

        private void RecordHistory()
        {
            DbFavorite favorite = this.AddFavoriteToPrimaryPersistence();
            this.PrimaryHistory.RecordHistoryItem(favorite);
        }

        private void PrimaryHistory_HistoryClear()
        {
            historyClearReported++;
        }
    }
}
