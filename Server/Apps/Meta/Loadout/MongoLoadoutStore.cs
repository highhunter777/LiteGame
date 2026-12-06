using System;
using System.Threading;
using System.Threading.Tasks;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using Server.Apps.Meta.Storage.Mongo;

namespace Server.Apps.Meta.Loadout
{
    [BsonIgnoreExtraElements]
    internal sealed class LoadoutProfileDoc
    {
        [BsonId]
        public string AccountId;

        public long Revision;
        public int ActivePresetIndex;
        public LoadoutPresetDoc[] Presets;
        public DateTime UpdatedUtc;
    }

    [BsonIgnoreExtraElements]
    internal sealed class LoadoutPresetDoc
    {
        public int SlotIndex;
        public int PrimaryWeaponId;
        public int SecondaryWeaponId;
    }

    /// <summary>MongoDB 配枪方案仓储（_id = accountId，严格 expectedRevision CAS）。</summary>
    public sealed class MongoLoadoutStore : ILoadoutStore
    {
        private readonly IMongoDatabase _database;
        private readonly Func<DateTime> _utcNow;

        public MongoLoadoutStore(IMongoDatabase database, Func<DateTime> utcNow)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
            _utcNow = utcNow ?? throw new ArgumentNullException(nameof(utcNow));
        }

        public async ValueTask<LoadoutRecord> GetAsync(string accountId, CancellationToken ct)
        {
            IMongoCollection<LoadoutProfileDoc> collection =
                _database.GetCollection<LoadoutProfileDoc>(MongoCollectionNames.LoadoutPresets);
            LoadoutProfileDoc doc = await collection.Find(d => d.AccountId == accountId).FirstOrDefaultAsync(ct);
            return doc != null ? ToRecord(doc) : null;
        }

        public async ValueTask<LoadoutSaveOutcome> SaveAsync(string accountId, long expectedRevision,
            int activePresetIndex, LoadoutPresetEntry[] presets, CancellationToken ct)
        {
            IMongoCollection<LoadoutProfileDoc> collection =
                _database.GetCollection<LoadoutProfileDoc>(MongoCollectionNames.LoadoutPresets);

            long nextRevision = expectedRevision + 1;
            var doc = new LoadoutProfileDoc
            {
                AccountId = accountId,
                Revision = nextRevision,
                ActivePresetIndex = activePresetIndex,
                Presets = ToDocs(presets),
                UpdatedUtc = _utcNow(),
            };

            if (expectedRevision == 0)
            {
                try
                {
                    await collection.InsertOneAsync(doc, cancellationToken: ct);
                    return LoadoutSaveOutcome.Ok(ToRecord(doc));
                }
                catch (MongoWriteException ex) when (MongoWriteErrors.IsDuplicateKey(ex))
                {
                    LoadoutRecord current = await GetAsync(accountId, ct);
                    return LoadoutSaveOutcome.RevisionConflict(current);
                }
            }

            ReplaceOneResult result = await collection.ReplaceOneAsync(
                d => d.AccountId == accountId && d.Revision == expectedRevision,
                doc,
                cancellationToken: ct);
            if (result.MatchedCount == 1)
                return LoadoutSaveOutcome.Ok(ToRecord(doc));

            LoadoutRecord latest = await GetAsync(accountId, ct);
            return LoadoutSaveOutcome.RevisionConflict(latest);
        }

        private static LoadoutPresetDoc[] ToDocs(LoadoutPresetEntry[] presets)
        {
            var docs = new LoadoutPresetDoc[presets.Length];
            for (int i = 0; i < presets.Length; i++)
            {
                docs[i] = new LoadoutPresetDoc
                {
                    SlotIndex = presets[i].SlotIndex,
                    PrimaryWeaponId = presets[i].PrimaryWeaponId,
                    SecondaryWeaponId = presets[i].SecondaryWeaponId,
                };
            }
            return docs;
        }

        private static LoadoutRecord ToRecord(LoadoutProfileDoc doc)
        {
            int count = doc.Presets != null ? doc.Presets.Length : 0;
            var entries = new LoadoutPresetEntry[count];
            for (int i = 0; i < count; i++)
            {
                LoadoutPresetDoc p = doc.Presets[i];
                entries[i] = new LoadoutPresetEntry(p.SlotIndex, p.PrimaryWeaponId, p.SecondaryWeaponId);
            }
            return new LoadoutRecord(doc.AccountId, doc.Revision, doc.ActivePresetIndex, entries);
        }
    }
}
