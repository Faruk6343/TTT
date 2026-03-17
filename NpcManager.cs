using System.Text.Json;
using System.Text.Json.Serialization;

namespace AsciiRaycaster;

/// <summary>
/// NPC listesini data/npcs.json'dan yükler ve yönetir.
/// DevTool aracılığıyla NPC ekleyip yeniden adlandırabilir.
/// </summary>
internal sealed class NpcManager
{
    private const string LIST_FILE = "data/npcs.json";

    private static readonly JsonSerializerOptions _opts = new()
    {
        WriteIndented          = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly List<Npc> _npcs = new();
    private readonly Map       _map;

    public IReadOnlyList<Npc> All => _npcs;

    public NpcManager(Map map)
    {
        _map = map;
        Directory.CreateDirectory("data");

        if (File.Exists(LIST_FILE))
        {
            var loaded = JsonSerializer.Deserialize<List<NpcDto>>(
                             File.ReadAllText(LIST_FILE), _opts) ?? new();
            foreach (var dto in loaded)
                _npcs.Add(DtoToNpc(dto));
        }
        else
        {
            // İlk çalışmada varsayılan NPC
            _npcs.Add(new Npc
            {
                Id             = "ghost_01",
                Name           = "Hayalet",
                MapX           = 5.5,
                MapY           = 2.5,
                TriggerDist    = 1.6,
                TreeFile       = "data/ghost_01.json",
                SilhouetteSeed = 42
            });
            Save();
        }

        foreach (var npc in _npcs)
            EnsureTree(npc);
    }

    // -----------------------------------------------------------------
    public Npc? CheckProximity(Player p)
    {
        foreach (var npc in _npcs)
            if (npc.IsTriggered(p.X, p.Y))
                return npc;
        return null;
    }

    // -----------------------------------------------------------------
    public Npc AddNpc(string name, int seed)
    {
        string id   = $"npc_{_npcs.Count + 1:D2}";
        var (mx, my) = FindFreePosition(seed);

        var npc = new Npc
        {
            Id             = id,
            Name           = name,
            MapX           = mx,
            MapY           = my,
            TriggerDist    = 1.6,
            TreeFile       = $"data/{id}.json",
            SilhouetteSeed = seed
        };
        _npcs.Add(npc);
        EnsureTree(npc);
        Save();
        return npc;
    }

    public void RenameNpc(Npc npc, string newName)
    {
        npc.Name = newName;
        if (File.Exists(npc.TreeFile))
        {
            var tree = DialogueTree.Load(npc.TreeFile);
            tree.NpcName = newName;
            tree.Save(npc.TreeFile);
        }
        Save();
    }

    public void DeleteNpc(Npc npc)
    {
        _npcs.Remove(npc);
        if (File.Exists(npc.TreeFile))
            File.Delete(npc.TreeFile);
        Save();
    }

    public void Save()
    {
        var dtos = _npcs.Select(NpcToDto).ToList();
        File.WriteAllText(LIST_FILE,
            JsonSerializer.Serialize(dtos, _opts));
    }

    // -----------------------------------------------------------------
    private (double x, double y) FindFreePosition(int seed)
    {
        var rng = new Random(seed ^ unchecked((int)0xDEAD_BEEF));
        for (int attempt = 0; attempt < 300; attempt++)
        {
            double x = rng.NextDouble() * (Map.W - 3) + 1.5;
            double y = rng.NextDouble() * (Map.H - 3) + 1.5;
            if (_map.IsWall((int)x, (int)y)) continue;

            // Mevcut NPC'lere ve oyuncu başlangıcına yeterince uzak mı?
            bool tooClose = false;
            foreach (var existing in _npcs)
            {
                double dx = existing.MapX - x, dy = existing.MapY - y;
                if (dx * dx + dy * dy < 9) { tooClose = true; break; }
            }
            // Oyuncu başlangıcı (2.5, 2.5) yakınına koyma
            double pdx = 2.5 - x, pdy = 2.5 - y;
            if (pdx * pdx + pdy * pdy < 4) tooClose = true;

            if (!tooClose) return (x, y);
        }
        return (12.5, 12.5); // yedek
    }

    private static void EnsureTree(Npc npc)
    {
        if (!File.Exists(npc.TreeFile))
            DialogueTree.CreateDefault(npc.Id, npc.Name).Save(npc.TreeFile);
    }

    // -----------------------------------------------------------------
    //  DTO (JSON serileştirme için düz kayıt)
    // -----------------------------------------------------------------
    private sealed class NpcDto
    {
        public string Id             { get; set; } = "";
        public string Name           { get; set; } = "";
        public double MapX           { get; set; }
        public double MapY           { get; set; }
        public double TriggerDist    { get; set; } = 1.5;
        public string TreeFile       { get; set; } = "";
        public int    SilhouetteSeed { get; set; }
    }

    private static Npc NpcToDto_AsNpc(NpcDto dto) => new()
    {
        Id             = dto.Id,
        Name           = dto.Name,
        MapX           = dto.MapX,
        MapY           = dto.MapY,
        TriggerDist    = dto.TriggerDist,
        TreeFile       = dto.TreeFile,
        SilhouetteSeed = dto.SilhouetteSeed
    };

    private static Npc DtoToNpc(NpcDto dto) => NpcToDto_AsNpc(dto);

    private static NpcDto NpcToDto(Npc n) => new()
    {
        Id             = n.Id,
        Name           = n.Name,
        MapX           = n.MapX,
        MapY           = n.MapY,
        TriggerDist    = n.TriggerDist,
        TreeFile       = n.TreeFile,
        SilhouetteSeed = n.SilhouetteSeed
    };
}
