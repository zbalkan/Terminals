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
            using (InjectionDateTime.SetTestDateTime())
            {
                this.RecordHistory();
                IFavorite resultFavorite = this.SecondaryPersistence.ConnectionHistory
                    .GetDateItems(HistoryIntervals.TODAY)
                    .First();

                Assert.IsNotNull(resultFavorite, "History favorite wasn't resolved");
                var recordedHistory = this.CheckDatabase.Database.SqlQuery<DateTime>("select Date from History")
                    .First();
                Assert.AreEqual(recordedHistory, Moment.Now, "Correct date wasn't delivered to the store");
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
