using Newtonsoft.Json.Linq;

namespace Miningcore.Blockchain.Bitcoin.DaemonResponses;

public class MiningInfo
{
    public int Blocks { get; set; }
    public int CurrentBlockSize { get; set; }
    public int CurrentBlockWeight { get; set; }
    public JToken Difficulty { get; set; } = default!;
    public double NetworkHashps { get; set; }
    public double NetMHashps { get; set; }
    public string Chain { get; set; }
}
