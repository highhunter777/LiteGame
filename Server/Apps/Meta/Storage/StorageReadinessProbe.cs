using System;
using System.Threading;
using System.Threading.Tasks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Server.Apps.Meta.Storage
{
    internal sealed class StorageReadinessProbe
    {
        private readonly IMongoDatabase _database;

        public StorageReadinessProbe(IMongoDatabase database)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
        }

        public async Task<bool> PingAsync(int timeoutMs)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(timeoutMs));
            try
            {
                await _database.RunCommandAsync(
                    new BsonDocumentCommand<BsonDocument>(new BsonDocument("ping", 1)),
                    cancellationToken: timeout.Token);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
