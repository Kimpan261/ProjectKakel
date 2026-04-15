using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ProjectKakel.Data.Interceptors
{
    public class SlowQueryInterceptor : DbCommandInterceptor
    {
        private const int SlowQueryThresholdInMilliseconds = 500;
        private readonly ILogger<SlowQueryInterceptor> _logger;

        public SlowQueryInterceptor(ILogger<SlowQueryInterceptor> logger)
        {
            _logger = logger;
        }

        public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result)
        {
            LogIfSlow(command, eventData);
            return base.ReaderExecuted(command, eventData, result);
        }

        public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            LogIfSlow(command, eventData);
            return base.ReaderExecutedAsync(command, eventData, result, cancellationToken);
        }

        public override object? ScalarExecuted(DbCommand command, CommandExecutedEventData eventData, object? result)
        {
            LogIfSlow(command, eventData);
            return base.ScalarExecuted(command, eventData, result);
        }

        public override ValueTask<object?> ScalarExecutedAsync(DbCommand command, CommandExecutedEventData eventData, object? result, CancellationToken cancellationToken = default)
        {
            LogIfSlow(command, eventData);
            return base.ScalarExecutedAsync(command, eventData, result, cancellationToken);
        }

        public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
        {
            LogIfSlow(command, eventData);
            return base.NonQueryExecuted(command, eventData, result);
        }

        public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            LogIfSlow(command, eventData);
            return base.NonQueryExecutedAsync(command, eventData, result, cancellationToken);
        }

        private void LogIfSlow(DbCommand command, CommandExecutedEventData eventData)
        {
            if (eventData.Duration.TotalMilliseconds > SlowQueryThresholdInMilliseconds)
            {
                _logger.LogWarning("Slow query ({Duration}ms): {CommandText}", eventData.Duration.TotalMilliseconds, command.CommandText);
            }
        }
    }
}
