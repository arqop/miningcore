using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Miningcore.Blockchain.Bitcoin.DaemonResponses;

public class Block
{
    public uint Version { get; set; }
    public string Hash { get; set; }
    public string PreviousBlockhash { get; set; }
    public ulong Time { get; set; }
    public uint Height { get; set; }
    public string Bits { get; set; }
    public double Difficulty { get; set; }
    public string Nonce { get; set; }
    public uint Weight { get; set; }
    public uint Size { get; set; }
    public int Confirmations { get; set; }

    [JsonProperty("tx")]
    public string[] Transactions { get; set; }

    [JsonProperty("auxpow")]
    public AuxPow AuxPow { get; set; }
}

public class AuxPow
{
    [JsonProperty("parentblock")]
    [JsonConverter(typeof(AuxPowParentBlockConverter))]
    public string ParentBlock { get; set; }
}

public sealed class AuxPowParentBlockConverter : JsonConverter<string>
{
    public override string ReadJson(JsonReader reader, Type objectType, string existingValue,
        bool hasExistingValue, JsonSerializer serializer)
    {
        if(reader.TokenType == JsonToken.Null)
            return null;

        if(reader.TokenType == JsonToken.String)
            return reader.Value?.ToString();

        if(reader.TokenType == JsonToken.StartObject)
        {
            var block = JObject.Load(reader);
            var hash = block.Value<string>("hash") ?? block.Value<string>("blockhash");
            return !string.IsNullOrWhiteSpace(hash)
                ? hash
                : throw new JsonSerializationException("AuxPoW parent block object has no block hash");
        }

        throw new JsonSerializationException($"Unexpected AuxPoW parent block token {reader.TokenType}");
    }

    public override void WriteJson(JsonWriter writer, string value, JsonSerializer serializer)
    {
        if(value == null)
            writer.WriteNull();
        else
            writer.WriteValue(value);
    }
}
