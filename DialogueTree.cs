using System.Text.Json;
using System.Text.Json.Serialization;

namespace AsciiRaycaster;

/// <summary>
/// Bir NPC'ye ait tüm konuşma ağacı.
/// JSON dosyasına yazılıp okunabilir; DevTool tarafından düzenlenir.
/// </summary>
public sealed class DialogueTree
{
    public string NpcId   { get; set; } = "";
    public string NpcName { get; set; } = "";
    public string StartId { get; set; } = "start";
    public List<DialogueNode> Nodes { get; set; } = new();

    private static readonly JsonSerializerOptions _opts = new()
    {
        WriteIndented          = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    // ---------------------------------------------------------------
    //  Erişim yardımcıları
    // ---------------------------------------------------------------
    public DialogueNode? GetNode(string id) =>
        Nodes.FirstOrDefault(n => n.Id == id);

    // ---------------------------------------------------------------
    //  JSON IO
    // ---------------------------------------------------------------
    public static DialogueTree Load(string path) =>
        JsonSerializer.Deserialize<DialogueTree>(File.ReadAllText(path), _opts)!;

    public void Save(string path) =>
        File.WriteAllText(path, JsonSerializer.Serialize(this, _opts));

    // ---------------------------------------------------------------
    //  Varsayılan ağaç (dosya yoksa ilk açılışta oluşturulur)
    // ---------------------------------------------------------------
    public static DialogueTree CreateDefault(string npcId, string npcName) => new()
    {
        NpcId   = npcId,
        NpcName = npcName,
        StartId = "start",
        Nodes   = new List<DialogueNode>
        {
            new()
            {
                Id      = "start",
                NpcText = "Sen de mi bu labirente sıkıştın? Ben burada çok uzun zamandır varım. Sisteme gömüldüm ve çıkamıyorum.",
                Choices = new List<DialogueChoice>
                {
                    new() { Text = "Buradan çıkmanın bir yolu yok mu?", NextId = "escape" },
                    new() { Text = "Kimsin sen?",                       NextId = "identity" },
                    new() { Text = "Görüşürüz.",                        NextId = null },
                }
            },
            new()
            {
                Id      = "identity",
                NpcText = "Bir zamanlar bu sistemin debug sürecini yöneten bir protokoldüm. Bir hata beni buraya hapsetti. Artık ne varım ne yokum.",
                Choices = new List<DialogueChoice>
                {
                    new() { Text = "Seni kurtarabilir miyim?", NextId = "rescue" },
                    new() { Text = "Anladım. Görüşürüz.",      NextId = null },
                }
            },
            new()
            {
                Id      = "escape",
                NpcText = "Evet. Sistemin çekirdeğinde bir kapı var. Ama oraya giden yolu kimse bilmiyor. Belki sen bulabilirsin.",
                Choices = new List<DialogueChoice>
                {
                    new() { Text = "Deneyeceğim.",   NextId = null },
                    new() { Text = "Çok riskli...",  NextId = null },
                }
            },
            new()
            {
                Id      = "rescue",
                NpcText = "Beni kurtarmak... mümkün olmayabilir. Ama çekirdeği bul. Belki ikimiz de özgür oluruz.",
                Choices = new List<DialogueChoice>
                {
                    new() { Text = "Söz veriyorum.", NextId = null },
                }
            },
        }
    };
}
