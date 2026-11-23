using System;
using MongoDB.Bson.Serialization.Attributes;

namespace Server.Apps.Meta.Auth.Mongo
{
    /// <summary>游客账号文档。CreatedUtc 由存储适配器赋值，调用方只提供业务身份。</summary>
    [BsonIgnoreExtraElements]
    public sealed class AccountDoc
    {
        [BsonId]
        public string AccountId;

        public string DeviceId;
        public DateTime CreatedUtc;
    }
}
