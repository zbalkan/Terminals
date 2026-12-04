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
        
        [TestMethod]
        public void ClearHistoryInvalidatesLoadedHistoricalGroup()
        {
            DbFavorite favorite = this.RecordYesterday();
            Assert.IsTrue(this.PrimaryHistory.GetDateItems(HistoryIntervals.YESTERDAY)
                .Any(item => item.Id == ((IFavorite)favorite).Id), "Historical group was not populated");

            this.PrimaryHistory.HistoryClear += () =>
                Assert.AreEqual(0, this.PrimaryHistory.GetDateItems(HistoryIntervals.YESTERDAY).Count,
                    "Clear notification exposed stale historical records");

            this.PrimaryHistory.Clear();
            Assert.AreEqual(0, this.GetExpectedHistoryCount(), "Database history was not cleared");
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
        public void MeasureHistoricalQueryCost()
        {
            // Temporary CI experiment. Never seed a developer or production database.
            Assert.AreEqual("true", Environment.GetEnvironmentVariable("GITHUB_ACTIONS"));
            Assert.AreEqual(@"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=TERMINALS;Integrated Security=True;",
                Environment.GetEnvironmentVariable("TERMINALS_TEST_SQL_CONNECTION_STRING"));
            var keys = new[] { HistoryIntervals.YESTERDAY, HistoryIntervals.WEEK,
                HistoryIntervals.TWOWEEKS, HistoryIntervals.MONTH, HistoryIntervals.OVERONEMONTH,
                HistoryIntervals.HALFYEAR, HistoryIntervals.YEAR };
            var day = DateTime.Today;
            foreach (int favoriteCount in new[] { 100, 1000 })
            {
                this.ClearTestLab();
                // Use a new persistence instance after direct database cleanup.
                var persistence = TestsLab.CreateSqlPersistence(Tests.Connections.TestConnectionManager.Instance);
                var favorites = Enumerable.Range(0, favoriteCount).Select(i =>
                {
                    var favorite = (DbFavorite)persistence.Factory.CreateFavorite();
                    favorite.Name = "History benchmark " + i.ToString("D4");
                    favorite.ServerName = "benchmark.invalid";
                    return (IFavorite)favorite;
                }).ToList();
                persistence.Favorites.Add(favorites);
                var ordered = favorites.Cast<DbFavorite>().OrderBy(f => f.Id).Cast<IFavorite>().ToArray();
                var history = persistence.ConnectionHistory;
                var load = history.GetType().GetMethod("LoadFromDatabaseByDate",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.IsNotNull(load);
                var uncached = (Func<string, Terminals.SortableList<IFavorite>>)Delegate.CreateDelegate(
                    typeof(Func<string, Terminals.SortableList<IFavorite>>), history, load);
                foreach (int rows in new[] { 1000, 10000, 100000, 1000000 })
                {
                    this.CheckDatabase.Database.ExecuteSqlCommand("DELETE FROM History");
                    var expected = new Guid[keys.Length][];
                    for (int group = 0; group < keys.Length; group++)
                    {
                        int count = rows / keys.Length + (group < rows % keys.Length ? 1 : 0);
                        var interval = HistoryIntervals.GetIntervalByName(keys[group]);
                        DateTime from = interval.From;
                        DateTime midpoint = from.AddTicks((interval.To - from).Ticks / 2);
                        this.CheckDatabase.Database.ExecuteSqlCommand(@"
WITH digits(n) AS (SELECT n FROM (VALUES (0),(1),(2),(3),(4),(5),(6),(7),(8),(9)) d(n)),
numbers(n) AS (SELECT a.n+10*b.n+100*c.n+1000*d.n+10000*e.n+100000*f.n
 FROM digits a CROSS JOIN digits b CROSS JOIN digits c CROSS JOIN digits d CROSS JOIN digits e CROSS JOIN digits f),
ranked_favorites AS (SELECT Id, ROW_NUMBER() OVER (ORDER BY Id)-1 AS idx FROM dbo.Favorites)
INSERT INTO History(FavoriteId, Date, UserSid)
SELECT f.Id, DATEADD(second, n.n / @favoriteCount, @midpoint), N'benchmark'
FROM numbers n JOIN ranked_favorites f ON f.idx = n.n % @favoriteCount WHERE n.n < @count",
                            new System.Data.SqlClient.SqlParameter("@favoriteCount", favoriteCount),
                            new System.Data.SqlClient.SqlParameter("@midpoint", midpoint),
                            new System.Data.SqlClient.SqlParameter("@count", count));
                        expected[group] = ordered.Take(Math.Min(count, favoriteCount)).Select(f => f.Id).ToArray();
                    }
                    Assert.AreEqual(rows, this.GetExpectedHistoryCount());
                    // Each volume gets a fresh history cache, using the same favorite population.
                    var fresh = TestsLab.CreateSqlPersistence(Tests.Connections.TestConnectionManager.Instance);
                    history = fresh.ConnectionHistory;
                    uncached = (Func<string, Terminals.SortableList<IFavorite>>)Delegate.CreateDelegate(
                        typeof(Func<string, Terminals.SortableList<IFavorite>>), history, load);
                    for (int group = 0; group < keys.Length; group++)
                    {
                        CollectionAssert.AreEquivalent(expected[group], uncached(keys[group]).Select(f => f.Id).ToArray());
                        CollectionAssert.AreEqual(uncached(keys[group]).Select(f => f.Id).ToArray(),
                            history.GetDateItems(keys[group]).Select(f => f.Id).ToArray());
                    }
                    var allKeys = new[] { HistoryIntervals.TODAY }.Concat(keys).ToArray();
                    foreach (string key in allKeys)
                    {
                        ReportHistoryTiming(rows, favoriteCount, key, "direct", () => uncached(key));
                        ReportHistoryTiming(rows, favoriteCount, key, "existing", () => history.GetDateItems(key));
                    }
                    ReportHistoryTiming(rows, favoriteCount, "all-eight", "direct",
                        () => { foreach (string key in allKeys) uncached(key); });
                    ReportHistoryTiming(rows, favoriteCount, "all-eight", "existing",
                        () => { foreach (string key in allKeys) history.GetDateItems(key); });
                    // Isolate application membership cost using the same database IDs and favorite order.
                    foreach (string key in allKeys)
                    {
                        var interval = HistoryIntervals.GetIntervalByName(key);
                        var ids = this.CheckDatabase.GetFavoritesHistoryByDate(interval.From, interval.To).ToList();
                        var candidates = fresh.Favorites.Cast<DbFavorite>().ToArray();
                        var expectedIds = candidates.Where(f => ids.Contains(f.Id)).Select(f => f.Id).ToArray();
                        var validationSet = new System.Collections.Generic.HashSet<int?>(ids);
                        CollectionAssert.AreEqual(expectedIds, candidates.Where(f =>
                            validationSet.Contains(f.Id)).Select(f => f.Id).ToArray());
                        ReportHistoryTiming(rows, favoriteCount, key, "list-membership", () =>
                            candidates.Where(f => ids.Contains(f.Id)).ToArray());
                        ReportHistoryTiming(rows, favoriteCount, key, "set-membership", () =>
                        {
                            var set = new System.Collections.Generic.HashSet<int?>(ids);
                            candidates.Where(f => set.Contains(f.Id)).ToArray();
                        });
                    }
                    ReportSqlHistoryPlan(rows, favoriteCount, "baseline", HistoryIntervals.TODAY);
                    ReportSqlHistoryPlan(rows, favoriteCount, "baseline", HistoryIntervals.YESTERDAY);
                    this.CheckDatabase.Database.ExecuteSqlCommand(
                        "CREATE NONCLUSTERED INDEX IX_History_Benchmark_Date ON dbo.History ([Date], FavoriteId)");
                    try
                    {
                        ReportSqlHistoryPlan(rows, favoriteCount, "indexed", HistoryIntervals.TODAY);
                        ReportSqlHistoryPlan(rows, favoriteCount, "indexed", HistoryIntervals.YESTERDAY);
                        foreach (string key in allKeys)
                        {
                            var expectedResult = history.GetDateItems(key).Select(f => f.Id).ToArray();
                            CollectionAssert.AreEqual(expectedResult, uncached(key).Select(f => f.Id).ToArray());
                            ReportHistoryTiming(rows, favoriteCount, key, "indexed-direct", () => uncached(key));
                        }
                        ReportHistoryTiming(rows, favoriteCount, "all-eight", "indexed-direct",
                            () => { foreach (string key in allKeys) uncached(key); });
                    }
                    finally
                    {
                        this.CheckDatabase.Database.ExecuteSqlCommand("DROP INDEX IX_History_Benchmark_Date ON dbo.History");
                    }
                    Assert.AreEqual(day, DateTime.Today, "Calendar day changed during experiment");
                }
            }
        }

        private void ReportSqlHistoryPlan(int rows, int favorites, string mode, string key)
        {
            var interval = HistoryIntervals.GetIntervalByName(key);
            using (var connection = new System.Data.SqlClient.SqlConnection(
                Environment.GetEnvironmentVariable("TERMINALS_TEST_SQL_CONNECTION_STRING")))
            {
                connection.Open();
                connection.InfoMessage += (sender, args) => this.TestContext.WriteLine(
                    $"HISTORY_IO rows={rows} favorites={favorites} mode={mode} group={key} {args.Message}");
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "SET STATISTICS IO ON; SET STATISTICS XML ON;";
                    command.ExecuteNonQuery();
                    command.CommandText = "EXEC dbo.GetFavoritesHistoryByDate @From, @To";
                    command.Parameters.Add("@From", System.Data.SqlDbType.DateTime).Value = interval.From;
                    command.Parameters.Add("@To", System.Data.SqlDbType.DateTime).Value = interval.To;
                    bool planFound = false;
                    using (var reader = command.ExecuteReader())
                    {
                        do
                        {
                            while (reader.Read())
                            {
                                if (reader.FieldCount != 1 || reader.GetFieldType(0) == typeof(int))
                                    continue;
                                string xml = reader.GetValue(0).ToString();
                                if (!xml.Contains("ShowPlanXML"))
                                    continue;
                                var document = new System.Xml.XmlDocument();
                                document.LoadXml(xml);
                                foreach (System.Xml.XmlNode node in document.SelectNodes("//*[local-name()='RelOp']"))
                                    this.TestContext.WriteLine($"HISTORY_PLAN rows={rows} favorites={favorites} mode={mode} group={key} physical={node.Attributes["PhysicalOp"].Value}");
                                planFound = true;
                            }
                        } while (reader.NextResult());
                    }
                    Assert.IsTrue(planFound, "Actual SQL execution plan missing");
                }
            }
        }

        private void ReportHistoryTiming(int rows, int favorites, string group, string mode, Action action)
        {
            action();
            var samples = new double[21];
            for (int i = 0; i < samples.Length; i++)
            {
                var timer = System.Diagnostics.Stopwatch.StartNew();
                action();
                samples[i] = timer.Elapsed.TotalMilliseconds;
            }
            Array.Sort(samples);
            this.TestContext.WriteLine(FormattableString.Invariant(
                $"HISTORY_PERF rows={rows} favorites={favorites} group={group} mode={mode} median_ms={samples[10]:F3} p95_ms={samples[19]:F3}"));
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
