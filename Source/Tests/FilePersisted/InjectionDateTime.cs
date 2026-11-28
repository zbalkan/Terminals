using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Data.History;

namespace Tests.FilePersisted
{
    /// <summary>
    /// For testing purpose allows define fix DateTime to be used instead of DateTime.Now.
    /// </summary>
    internal class InjectionDateTime : IDateService
    {
        public DateTime UtcNow { get; set; }

        /// <summary>
        /// Injects current UTC time as fixed constant as replacement of DateTime.UtcNow for testing purposes
        /// </summary>
        internal static IDisposable SetTestDateTime()
        {
            var current = DateTime.UtcNow;
            return SetTestDateTime(new DateTime(current.Year, current.Month, current.Day,
                current.Hour, current.Minute, current.Second, DateTimeKind.Utc));
        }

        internal static IDisposable SetTestDateTime(DateTime utc)
        {
            var moment = new PrivateType(typeof(Moment));
            var previous = moment.GetStaticField("service");
            moment.SetStaticField("service", new InjectionDateTime { UtcNow = utc });
            return new RestoreClock(moment, previous);
        }

        private sealed class RestoreClock : IDisposable
        {
            private readonly PrivateType moment;
            private readonly object previous;

            internal RestoreClock(PrivateType moment, object previous)
            {
                this.moment = moment;
                this.previous = previous;
            }

            public void Dispose()
            {
                this.moment.SetStaticField("service", this.previous);
            }
        }
    }
}
