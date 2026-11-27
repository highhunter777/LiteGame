using LiteCodec;
using Server.Features.Room.Hosting;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Google.Protobuf;
using Google.Protobuf.Reflection;
using LiteProtocol;
using Proto = LiteProtocol.Proto;
using Xunit;
using Server.Features.Contracts.Auth;
using Server.Features.Contracts.Persistence;

namespace LiteNet.Tests
{
    public sealed class ProtocolWireBaselineTests
    {
        private static object Value(FieldDescriptor f, int variant, int depth)
        {
            switch (f.FieldType)
            {
                case FieldType.Bool:
                    return true;
                case FieldType.String:
                    return variant == 1 ? "r/中文/\u0000/😀" : new string('x', 300);
                case FieldType.Bytes:
                    return ByteString.CopyFrom(new byte[] { 0, 1, 127, 128, 255 });
                case FieldType.Float:
                    return variant == 1 ? -123.25f : float.PositiveInfinity;
                case FieldType.Double:
                    return variant == 1 ? -123.25d : double.NegativeInfinity;
                case FieldType.Int32:
                case FieldType.SInt32:
                case FieldType.SFixed32:
                    return variant == 1 ? -123 : int.MinValue;
                case FieldType.UInt32:
                case FieldType.Fixed32:
                    return variant == 1 ? 123u : uint.MaxValue;
                case FieldType.Int64:
                case FieldType.SInt64:
                case FieldType.SFixed64:
                    return variant == 1 ? -1234567890123L : long.MinValue;
                case FieldType.UInt64:
                case FieldType.Fixed64:
                    return variant == 1 ? 1234567890123ul : ulong.MaxValue;
                case FieldType.Enum:
                    return Enum.ToObject(f.EnumType.ClrType, f.EnumType.Values.Last().Number);
                case FieldType.Message:
                    var m = (IMessage)Activator.CreateInstance(f.MessageType.ClrType);
                    if (depth < 5)
                        Fill(m, variant, depth + 1);
                    return m;
                default:
                    throw new Exception(f.FieldType.ToString());
            }
        }

        private static void Fill(IMessage message, int variant, int depth = 0)
        {
            foreach (var f in message.Descriptor.Fields.InFieldNumberOrder())
            {
                if (f.IsMap)
                    throw new Exception("Map coverage requires explicit case: " + f.FullName);
                if (f.IsRepeated)
                {
                    var list = (IList)f.Accessor.GetValue(message);
                    list.Add(Value(f, variant, depth));
                    list.Add(Value(f, variant == 1 ? 2 : 1, depth));
                }
                else
                    f.Accessor.SetValue(message, Value(f, variant, depth));
            }
        }

        private static JsonDocument Baseline()
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (root != null && !File.Exists(Path.Combine(root.FullName, "Tests", "Tests.slnx")))
                root = root.Parent;
            Assert.NotNull(root);
            return JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root.FullName, "Tests/LiteNet.Tests/Fixtures/ProtocolWireBaseline.json")));
        }

        [Fact]
        public void BaselinePacketNumbersAndDescriptorRemainIdentical()
        {
            using var baseline = Baseline();
            var root = baseline.RootElement;
            var values = Enum.GetValues(typeof(PacketType)).Cast<PacketType>().ToArray();
            Assert.Equal(root.GetProperty("packetTypes").GetArrayLength(), values.Length);
            foreach (var tag in root.GetProperty("packetTypes").EnumerateArray())
                Assert.Equal(tag.GetProperty("value").GetInt32(), (int)Enum.Parse<PacketType>(tag.GetProperty("name").GetString()));
            var descriptor = FileDescriptorProto.Parser.ParseFrom(Proto.BattleReflection.Descriptor.SerializedData);
            descriptor.Options.ClearCsharpNamespace();
            Assert.Equal("litebattle", descriptor.Package);
            Assert.Equal(root.GetProperty("descriptorWithoutCsharpNamespace").GetString(), Convert.ToHexString(descriptor.ToByteArray()));
        }

        [Fact]
        public void EveryDispatchMessageMatchesRealPreMigrationWireBytes()
        {
            using var baseline = Baseline();
            var covered = new HashSet<(PacketType Type, int Variant)>();
            foreach (var item in baseline.RootElement.GetProperty("cases").EnumerateArray())
            {
                string name = item.GetProperty("name").GetString();
                int variant = item.GetProperty("variant").GetInt32();
                var descriptor = Proto.BattleReflection.Descriptor.MessageTypes.Single(m => m.Name == name);
                var message = (IMessage)Activator.CreateInstance(descriptor.ClrType);
                if (variant != 0)
                    Fill(message, variant);
                var type = (PacketType)item.GetProperty("tag").GetInt32();
                Assert.InRange(variant, 0, 2);
                Assert.NotEqual(PacketType.None, type);
                Assert.True(covered.Add((type, variant)), $"Duplicate baseline case: {type}/{variant}");
                byte[] expected = Convert.FromHexString(item.GetProperty("packet").GetString());
                Assert.Equal(expected, PacketCodec.Encode(type, message));
                using var writer = new PacketWriter(initialCapacity: 1);
                Assert.Equal(expected, writer.Write(type, message).ToArray());
                Assert.True(PacketCodec.TryDecode(new ArraySegment<byte>(expected), out var decodedType, out var decoded));
                Assert.Equal(type, decodedType);
                Assert.Equal(message, decoded);
            }

            foreach (PacketType type in Enum.GetValues(typeof(PacketType)))
            {
                if (type == PacketType.None || type == PacketType.StateSnapshot)
                    continue;
                for (int variant = 0; variant <= 2; variant++)
                    Assert.Contains((type, variant), covered);
            }

            Assert.Equal(48, covered.Count);
        }

        [Fact]
        public void BudgetAndFallbackKeepThePreMigrationBoundary()
        {
            using var baseline = Baseline();
            var b = baseline.RootElement.GetProperty("budget");
            Assert.True(b.GetProperty("Mtu").GetInt32() == WireBudget.Mtu);
            Assert.Equal(b.GetProperty("UnreliableMax").GetInt32(), WireBudget.UnreliableMax);
            Assert.True(b.GetProperty("EnvelopeBytes").GetInt32() == WireBudget.EnvelopeBytes);
            Assert.True(b.GetProperty("TypeBytes").GetInt32() == WireBudget.TypeBytes);
            Assert.Equal(b.GetProperty("ProtoPayload").GetInt32(), WireBudget.ProtoPayload);
            foreach (var item in b.GetProperty("cases").EnumerateArray())
            {
                int bytes = item.GetProperty("bytes").GetInt32();
                Assert.Equal(item.GetProperty("fits").GetBoolean(), WireBudget.FitsUnreliable(bytes));
                Assert.Equal(item.GetProperty("fallback").GetBoolean(), WireBudget.RequiresFallback(bytes));
            }
        }

        [Fact]
        public void BadPacketsAndWriterLifetimeKeepTheContract()
        {
            var badPackets = new[]
            {
                Array.Empty<byte>(),
                new byte[] { 0 },
                new byte[] { 7 },
                new byte[] { 99, 1, 2 },
                new byte[] { 1, 10, 255 },
                new byte[] { 1, 255 },
            };
            foreach (byte[] bytes in badPackets)
                Assert.False(PacketCodec.TryDecode(new ArraySegment<byte>(bytes), out _, out _));
            using var writer = new PacketWriter(initialCapacity: -1);
            Assert.True(writer.Capacity >= 16);
            Assert.Throws<ArgumentNullException>(() => writer.Write(PacketType.Join, null));
            writer.Dispose();
            writer.Dispose();
            Assert.Throws<ObjectDisposedException>(() => writer.Write(PacketType.Join, new Proto.JoinRequest()));
        }
    }
}
