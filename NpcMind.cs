using System.Text.Json;
using System.Text.Json.Serialization;

namespace AsciiRaycaster;

/// <summary>
/// Tek bir hipotez kaydı.
/// "Şu uyarıcı gelince şu çıktıyı üretirsem discomfort azalır" tahmini.
/// </summary>
public sealed class Hypothesis
{
    public string       Id            { get; set; } = Guid.NewGuid().ToString()[..8];
    public List<string> AnchorTokens  { get; set; } = new();  // tetikleyen token'lar
    public List<string> TargetTokens  { get; set; } = new();  // denenecek çıktı token'ları
    public double       PredictedGain { get; set; } = 0.0;    // beklenen discomfort düşüşü
    public double       TotalGain     { get; set; } = 0.0;    // gözlemlenen toplam düşüş
    public int          Trials        { get; set; } = 0;
    public int          Successes     { get; set; } = 0;

    [JsonIgnore]
    public double ConfidenceScore =>
        Trials == 0 ? 0.0 : (double)Successes / Trials + TotalGain * 0.1;
}

/// <summary>
/// NPC'nin aktif düşünme stratejisi.
/// </summary>
public enum Strategy
{
    Mirror   = 0,  // girdiyi yansıt — ilk şey deneyen
    Recall   = 1,  // en iyi hipotezi tekrar dene
    Explore  = 2,  // yeni token kombinasyonu keşfet
    Persist  = 3,  // son çıktıyı tekrar et (işe yaradıysa)
    Contrast = 4,  // farklı bir şey dene (mirror sürekli başarısız olunca)
}

/// <summary>
/// NPC'nin tam zihin verisi.
///
/// Katmanlar:
///   WorkingMemory   → kısa süreli, sıralı token akışı (son 12)
///   Bigrams         → "A sonrası B" frekansları
///   Trigrams        → "A B sonrası C" frekansları
///   AssociativeLinks→ Hebbian bağlar
///   RewardLinks     → ödüllü token çiftleri
///   Hypotheses      → aktif hipotez havuzu (max 30)
///   StrategyWeights → her stratejinin başarı ağırlığı
///   ActiveHypId     → şu an test edilen hipotez ID'si
/// </summary>
public sealed class NpcMind
{
    public int    InteractionCount   { get; set; } = 0;
    public double DiscomfortLevel    { get; set; } = 0.0;
    public double PreviousDiscomfort { get; set; } = 0.0;

    // ── Bellek katmanları ─────────────────────────────────────────────
    public List<string>                              WorkingMemory    { get; set; } = new();
    public Dictionary<string, Dictionary<string,int>>Bigrams          { get; set; } = new();
    public Dictionary<string, Dictionary<string,int>>Trigrams         { get; set; } = new();
    public Dictionary<string, Dictionary<string,double>> AssociativeLinks { get; set; } = new();
    public Dictionary<string, double>               RewardLinks      { get; set; } = new();

    // ── Düşünce katmanı ───────────────────────────────────────────────
    public List<Hypothesis>             Hypotheses      { get; set; } = new();
    public Dictionary<string, double>   StrategyWeights { get; set; } = new()
    {
        [nameof(Strategy.Mirror)]   = 1.0,
        [nameof(Strategy.Recall)]   = 0.5,
        [nameof(Strategy.Explore)]  = 0.8,
        [nameof(Strategy.Persist)]  = 0.3,
        [nameof(Strategy.Contrast)] = 0.2,
    };
    public string   ActiveHypId        { get; set; } = "";
    public Strategy CurrentStrategy    { get; set; } = Strategy.Mirror;
    public List<string> LastOutputTokens { get; set; } = new();
    public List<string> EmittedHistory   { get; set; } = new();

    // ── Dil / Gramer katmanı ──────────────────────────────────────────
    public GrammarEngine Grammar { get; set; } = new();

    // ─────────────────────────────────────────────────────────────────
    private static readonly JsonSerializerOptions _opts = new()
    {
        WriteIndented          = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static NpcMind Load(string path)
    {
        if (!File.Exists(path)) return new NpcMind();
        try { return JsonSerializer.Deserialize<NpcMind>(File.ReadAllText(path), _opts) ?? new NpcMind(); }
        catch { return new NpcMind(); }
    }

    public void Save(string path) =>
        File.WriteAllText(path, JsonSerializer.Serialize(this, _opts));

    // ═════════════════════════════════════════════════════════════════
    //  ANA İŞLEM
    // ═════════════════════════════════════════════════════════════════
    public void Process(string playerInput)
    {
        PreviousDiscomfort = DiscomfortLevel;
        InteractionCount++;

        double load = playerInput.Length switch
        {
            0     => 0.0,
            <= 5  => 0.03,
            <= 15 => 0.09,
            <= 40 => 0.20,
            <= 80 => 0.35,
            _     => 0.50,
        };
        DiscomfortLevel = Math.Clamp(DiscomfortLevel + load, 0.0, 1.0);

        if (string.IsNullOrWhiteSpace(playerInput)) return;

        var tokens = Tokenize(playerInput);
        if (tokens.Count == 0) return;

        // Çalışma belleği
        foreach (var t in tokens)
        {
            WorkingMemory.Add(t);
            if (WorkingMemory.Count > 12) WorkingMemory.RemoveAt(0);
        }

        // Bigram / Trigram
        for (int i = 0; i < tokens.Count - 1; i++)
            AddBigram(tokens[i], tokens[i + 1]);
        for (int i = 0; i < tokens.Count - 2; i++)
            AddTrigram(tokens[i], tokens[i + 1], tokens[i + 2]);

        // Hebbian bağ
        if (LastOutputTokens.Count > 0)
        {
            foreach (var o in LastOutputTokens.Take(4))
            foreach (var n in tokens.Take(4))
                Hebbian(o, n, 0.15);
        }
        for (int i = 0; i < tokens.Count - 1; i++)
            Hebbian(tokens[i], tokens[i + 1], 0.08);

        // Gramer öğrenimi
        Grammar.LearnFromSentence(tokens);

        // Aktif hipotezi değerlendir
        EvaluateActiveHypothesis(tokens);
    }

    // ═════════════════════════════════════════════════════════════════
    //  ÖDÜL
    // ═════════════════════════════════════════════════════════════════
    public void ApplyReward()
    {
        DiscomfortLevel = Math.Clamp(DiscomfortLevel - 0.12, 0.0, 1.0);

        for (int i = 0; i < LastOutputTokens.Count - 1; i++)
        {
            string key = LastOutputTokens[i] + "→" + LastOutputTokens[i + 1];
            RewardLinks[key] = RewardLinks.GetValueOrDefault(key, 0.0) + 0.25;
        }

        // Gramer çerçevesini de ödüllendir
        Grammar.RewardLastFrame();

        var hyp = Hypotheses.FirstOrDefault(h => h.Id == ActiveHypId);
        if (hyp != null)
        {
            hyp.TotalGain += 0.12;
            hyp.Successes++;
            UpdateStrategyWeight(CurrentStrategy, +0.15);
        }
    }

    // ═════════════════════════════════════════════════════════════════
    //  HİPOTEZ YÖNETİMİ
    // ═════════════════════════════════════════════════════════════════

    /// Mevcut uyarıcıya en uygun hipotezi döner (yoksa null).
    public Hypothesis? FindBestHypothesis(List<string> stimulusTokens)
    {
        if (Hypotheses.Count == 0 || stimulusTokens.Count == 0) return null;
        return Hypotheses
            .Where(h => h.AnchorTokens.Intersect(stimulusTokens).Any())
            .OrderByDescending(h => h.ConfidenceScore)
            .FirstOrDefault();
    }

    /// Yeni bir hipotez kaydeder veya mevcut olanı günceller.
    public Hypothesis RecordHypothesis(List<string> anchors, List<string> targets)
    {
        var existing = Hypotheses.FirstOrDefault(h =>
            h.AnchorTokens.Intersect(anchors).Count() >= 2);

        if (existing != null)
        {
            foreach (var t in anchors.Take(3))
                if (!existing.AnchorTokens.Contains(t)) existing.AnchorTokens.Add(t);
            foreach (var t in targets.Take(3))
                if (!existing.TargetTokens.Contains(t)) existing.TargetTokens.Add(t);
            existing.Trials++;
            return existing;
        }

        var hyp = new Hypothesis
        {
            AnchorTokens = anchors.Take(5).ToList(),
            TargetTokens = targets.Take(5).ToList(),
            Trials       = 1,
        };

        if (Hypotheses.Count >= 30)
        {
            var weakest = Hypotheses.OrderBy(h => h.ConfidenceScore).First();
            Hypotheses.Remove(weakest);
        }
        Hypotheses.Add(hyp);
        return hyp;
    }

    private void EvaluateActiveHypothesis(List<string> newInput)
    {
        var hyp = Hypotheses.FirstOrDefault(h => h.Id == ActiveHypId);
        if (hyp == null) return;

        double gain = PreviousDiscomfort - DiscomfortLevel;

        if (gain > 0)
        {
            // Discomfort azaldı → hipotez işe yaradı
            hyp.Successes++;
            hyp.TotalGain += gain;
            UpdateStrategyWeight(CurrentStrategy, +0.1);
        }
        else
        {
            // Discomfort artmaya devam etti → hipotez başarısız
            UpdateStrategyWeight(CurrentStrategy, -0.08);

            // Çok başarısız olan hipotezi sil
            if (hyp.Trials > 3 && hyp.ConfidenceScore < 0.1)
                Hypotheses.Remove(hyp);
        }
    }

    // ═════════════════════════════════════════════════════════════════
    //  STRATEJİ
    // ═════════════════════════════════════════════════════════════════
    public Strategy SelectStrategy(Random rng)
    {
        // Normalize weights
        double total = StrategyWeights.Values.Sum();
        if (total <= 0) return Strategy.Mirror;

        double cursor = rng.NextDouble() * total;
        foreach (var (name, w) in StrategyWeights)
        {
            cursor -= w;
            if (cursor <= 0)
            {
                CurrentStrategy = Enum.Parse<Strategy>(name);
                return CurrentStrategy;
            }
        }
        CurrentStrategy = Strategy.Mirror;
        return CurrentStrategy;
    }

    private void UpdateStrategyWeight(Strategy s, double delta)
    {
        string key = s.ToString();
        StrategyWeights[key] = Math.Clamp(
            StrategyWeights.GetValueOrDefault(key, 0.5) + delta,
            0.05, 3.0);
    }

    // ═════════════════════════════════════════════════════════════════
    //  ÜRETİCİ YARDIMCILARI
    // ═════════════════════════════════════════════════════════════════
    public string? NextFromBigram(string token, Random rng)
    {
        if (!Bigrams.TryGetValue(token, out var nexts) || nexts.Count == 0) return null;
        return WeightedPick(nexts, rng);
    }

    public string? NextFromTrigram(string t1, string t2, Random rng)
    {
        string key = t1 + " " + t2;
        if (!Trigrams.TryGetValue(key, out var nexts) || nexts.Count == 0) return null;
        return WeightedPick(nexts, rng);
    }

    public string? StrongestAssociation(List<string> stimuli, Random rng)
    {
        var candidates = new Dictionary<string, double>();
        foreach (var s in stimuli)
        {
            if (!AssociativeLinks.TryGetValue(s, out var links)) continue;
            foreach (var (tok, str) in links)
                candidates[tok] = candidates.GetValueOrDefault(tok, 0.0) + str;
        }
        if (candidates.Count == 0) return null;

        foreach (var kv in RewardLinks)
        {
            var parts = kv.Key.Split('→');
            if (parts.Length == 2 && candidates.ContainsKey(parts[0]))
                candidates[parts[1]] = candidates.GetValueOrDefault(parts[1], 0.0)
                                       + kv.Value * 0.4;
        }
        return candidates.OrderByDescending(kv => kv.Value).First().Key;
    }

    public string? MostActiveToken()
    {
        if (WorkingMemory.Count == 0) return null;
        return WorkingMemory.GroupBy(t => t).OrderByDescending(g => g.Count()).First().Key;
    }

    public List<string> TopTokens(int n)
    {
        var freq = new Dictionary<string, int>();
        foreach (var (from, tos) in Bigrams)
        {
            freq[from] = freq.GetValueOrDefault(from, 0) + tos.Values.Sum();
            foreach (var (to, c) in tos)
                freq[to] = freq.GetValueOrDefault(to, 0) + c;
        }
        return freq.OrderByDescending(kv => kv.Value)
                   .Take(n).Select(kv => kv.Key).ToList();
    }

    // ─────────────────────────────────────────────────────────────────
    private void AddBigram(string from, string to)
    {
        if (!Bigrams.ContainsKey(from)) Bigrams[from] = new();
        Bigrams[from][to] = Bigrams[from].GetValueOrDefault(to, 0) + 1;
    }

    private void AddTrigram(string t1, string t2, string t3)
    {
        string key = t1 + " " + t2;
        if (!Trigrams.ContainsKey(key)) Trigrams[key] = new();
        Trigrams[key][t3] = Trigrams[key].GetValueOrDefault(t3, 0) + 1;
    }

    private void Hebbian(string source, string target, double delta)
    {
        if (!AssociativeLinks.ContainsKey(source))
            AssociativeLinks[source] = new();
        AssociativeLinks[source][target] =
            AssociativeLinks[source].GetValueOrDefault(target, 0.0) + delta;
        foreach (var k in AssociativeLinks[source].Keys.ToList())
            if (k != target)
                AssociativeLinks[source][k] =
                    Math.Max(0.0, AssociativeLinks[source][k] - delta * 0.1);
    }

    private static string WeightedPick(Dictionary<string, int> freq, Random rng)
    {
        int total  = freq.Values.Sum();
        int cursor = rng.Next(total);
        foreach (var (tok, cnt) in freq)
        {
            cursor -= cnt;
            if (cursor < 0) return tok;
        }
        return freq.Keys.Last();
    }

    public static List<string> Tokenize(string text)
    {
        var result = new List<string>();
        var cur    = new System.Text.StringBuilder();
        foreach (char c in text)
        {
            if (char.IsLetterOrDigit(c)) cur.Append(char.ToLower(c));
            else
            {
                if (cur.Length >= 2) result.Add(cur.ToString());
                cur.Clear();
                if (!char.IsWhiteSpace(c)) result.Add(c.ToString());
            }
        }
        if (cur.Length >= 2) result.Add(cur.ToString());
        return result;
    }
}
