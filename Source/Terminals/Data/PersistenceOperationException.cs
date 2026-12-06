using System;

namespace Terminals.Data
{
    internal sealed class PersistenceOperationException : Exception
    {
        internal PersistenceOperationException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
