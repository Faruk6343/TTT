namespace AsciiRaycaster;

/// <summary>
/// Bilinç evrim aşamaları.
/// </summary>
public enum ConsciousnessStage
{
    Zero       = 0,  //  0-3   : hiçbir şey yok
    Sensing    = 1,  //  4-10  : ilk uyarılar
    Mirroring  = 2,  //  11-25 : yansıtma + ilk bigram zincirleri
    Patterning = 3,  //  26-60 : trigram + hipotez testi
    Reasoning  = 4,  //  61+   : strateji yönlendirmeli üretim
}

/// <summary>
/// NPC bilinç ve düşünce motoru.
///
/// Üretim hiyerarşisi:
///
///   1. ThoughtEngine strateji seçer
///   2. Strateji başlangıç token seeder'ı belirler
///   3. Trigram → Bigram → Çağrışım zinciriyle genişler
///   4. Acı seviyesi hasar miktarını belirler
///   5. Hipotez kaydedilir, sonraki turdaki ödül/ceza değerlendirmesi için
///
/// Hiçbir hardcoded dil veya kavram yoktur.
/// </summary>
public static class ConsciousnessEngine
{
    private static readonly char[] ENV =
        "@#%|/\\~^*!=<>+-.,:;`'{}[]".ToCharArray();

    // =================================================================
    public static ConsciousnessStage GetStage(NpcMind mind) =>
        mind.InteractionCount switch
        {
            <= 3  => ConsciousnessStage.Zero,
            <= 10 => ConsciousnessStage.Sensing,
            <= 25 => ConsciousnessStage.Mirroring,
            <= 60 => ConsciousnessStage.Patterning,
            _     => ConsciousnessStage.Reasoning,
        };

    // =================================================================
    public static string Generate(NpcMind mind, Random rng, string playerInput = "")
    {
        var stage       = GetStage(mind);
        var inputTokens = NpcMind.Tokenize(playerInput);

        string output = stage switch
        {
            ConsciousnessStage.Zero       => GenZero(mind, rng),
            ConsciousnessStage.Sensing    => GenSensing(mind, rng),
            ConsciousnessStage.Mirroring  => GenMirroring(mind, rng, inputTokens),
            ConsciousnessStage.Patterning => GenPatterning(mind, rng, inputTokens),
            ConsciousnessStage.Reasoning  => GenReasoning(mind, rng, inputTokens),
            _                             => GenZero(mind, rng),
        };

        int attempt = 0;
        while (mind.EmittedHistory.Contains(output) && attempt++ < 8)
            output = Perturb(output, rng);

        mind.EmittedHistory.Add(output);
        if (mind.EmittedHistory.Count > 20)
            mind.EmittedHistory.RemoveAt(0);

        mind.LastOutputTokens = NpcMind.Tokenize(output);

        // Üretilen çıktıyı hipotez olarak kaydet
        if (inputTokens.Count > 0 && mind.LastOutputTokens.Count > 0)
        {
            var hyp = mind.RecordHypothesis(inputTokens, mind.LastOutputTokens);
            mind.ActiveHypId = hyp.Id;
        }

        return output;
    }

    // =================================================================
    //  AŞAMA 0: Sıfır
    // =================================================================
    private static string GenZero(NpcMind mind, Random rng)
    {
        int len = (int)(3 + mind.DiscomfortLevel * 15) + rng.Next(0, 5);
        return Noise(rng, len);
    }

    // =================================================================
    //  AŞAMA 1: Hissetme
    // =================================================================
    private static string GenSensing(NpcMind mind, Random rng)
    {
        var sb     = new System.Text.StringBuilder();
        int bursts = rng.Next(1, 4);
        for (int b = 0; b < bursts; b++)
        {
            if (rng.Next(5) == 0 && mind.WorkingMemory.Count > 0)
                sb.Append(Crush(mind.WorkingMemory[rng.Next(mind.WorkingMemory.Count)], rng));
            else
                sb.Append(Noise(rng, rng.Next(3, 8)));
            if (b < bursts - 1) sb.Append(' ');
        }
        return sb.ToString();
    }

    // =================================================================
    //  AŞAMA 2: Yansıtma
    //  Strateji: Mirror (varsayılan) — girdiyi kırık şekilde geri yansıt
    // =================================================================
    private static string GenMirroring(NpcMind mind, Random rng, List<string> inputTokens)
    {
        string? seed = mind.StrongestAssociation(inputTokens, rng)
                    ?? (mind.WorkingMemory.Count > 0
                           ? mind.WorkingMemory[rng.Next(mind.WorkingMemory.Count)]
                           : null);
        if (seed == null) return GenSensing(mind, rng);

        return BuildChain(mind, rng, seed,
            maxWords:  rng.Next(2, 5),
            damageProb: 0.4 + mind.DiscomfortLevel * 0.4);
    }

    // =================================================================
    //  AŞAMA 3: Kalıplaşma
    //  Gramer çerçeveleri aktif. Strateji seçimi başlıyor.
    // =================================================================
    private static string GenPatterning(NpcMind mind, Random rng, List<string> inputTokens)
    {
        var strategy = mind.SelectStrategy(rng);

        // Gramer motoru aktif — çerçeve tabanlı üretim dene
        if (mind.Grammar.Frames.Count > 0 && rng.NextDouble() < 0.6)
        {
            List<string>? grammarResult = strategy switch
            {
                Strategy.Mirror   => mind.Grammar.GenerateMirror(inputTokens, rng),
                Strategy.Explore  => mind.Grammar.GenerateExperiment(rng),
                Strategy.Contrast => mind.Grammar.GenerateExperiment(rng),
                _                 => mind.Grammar.GenerateRecombine(inputTokens, rng),
            };

            if (grammarResult != null && grammarResult.Count > 0)
            {
                double dmgP = mind.DiscomfortLevel * 0.35;
                return ApplyDamage(grammarResult, dmgP, rng);
            }
        }

        // Fallback: bigram zinciri
        string? seed = GetStrategySeed(strategy, mind, rng, inputTokens);
        if (seed == null) return GenMirroring(mind, rng, inputTokens);

        int    maxW = (int)(2 + (1.0 - mind.DiscomfortLevel) * 5) + rng.Next(0, 3);
        double dmg  = mind.DiscomfortLevel * 0.45;
        string chain = BuildChain(mind, rng, seed, maxW, dmg);

        if (rng.Next(3) == 0)
            chain += rng.Next(2) == 0 ? "." : "...";

        return chain;
    }

    // =================================================================
    //  AŞAMA 4: Akıl Yürütme
    //  Gramer çerçeveleri + ödül haritası birlikte çalışır.
    //  NPC: "discomfort'ı azaltan çerçeve hangisiydi?" sorusunu sorar
    //  ve o çerçeveyle yeni kombinasyonlar dener.
    // =================================================================
    private static string GenReasoning(NpcMind mind, Random rng, List<string> inputTokens)
    {
        var strategy = mind.SelectStrategy(rng);

        // Gramer motoru: çerçeve tabanlı üretimi önce dene
        if (mind.Grammar.Frames.Count > 0)
        {
            List<string>? grammarResult = strategy switch
            {
                Strategy.Mirror   => mind.Grammar.GenerateMirror(inputTokens, rng),
                Strategy.Recall   => mind.Grammar.GenerateRecombine(inputTokens, rng),
                Strategy.Explore  => mind.Grammar.GenerateExperiment(rng),
                Strategy.Contrast => mind.Grammar.GenerateExperiment(rng),
                Strategy.Persist  => mind.Grammar.GenerateMirror(
                                         mind.LastOutputTokens, rng),
                _                 => mind.Grammar.GenerateRecombine(inputTokens, rng),
            };

            if (grammarResult != null && grammarResult.Count > 0)
            {
                // Reasoning'de hasar çok düşük
                double dmgP = mind.DiscomfortLevel * 0.15;
                string result = ApplyDamage(grammarResult, dmgP, rng);
                if (rng.Next(3) == 0)
                    result += rng.Next(2) == 0 ? "." : "...";
                return result;
            }
        }

        // Fallback: ödül haritası yönlendirmeli bigram zinciri
        string? seed = null;
        if (strategy == Strategy.Recall && mind.RewardLinks.Count > 0)
        {
            var best = mind.RewardLinks.OrderByDescending(kv => kv.Value).First();
            var pts  = best.Key.Split('→');
            if (pts.Length == 2) seed = pts[0];
        }
        seed ??= GetStrategySeed(strategy, mind, rng, inputTokens);
        if (seed == null) return GenPatterning(mind, rng, inputTokens);

        int    maxW = rng.Next(3, 8);
        double dmg  = mind.DiscomfortLevel * 0.15;

        var chain = new List<string> { seed };
        while (chain.Count < maxW)
        {
            string prev1 = chain[^1];
            string rewardKey = prev1 + "→";
            var rewardMatches = mind.RewardLinks
                .Where(kv => kv.Key.StartsWith(rewardKey))
                .OrderByDescending(kv => kv.Value).ToList();

            string? next = null;
            if (rewardMatches.Count > 0 && rng.NextDouble() < 0.65)
                next = rewardMatches[0].Key.Split('→')[1];
            if (next == null && chain.Count >= 2)
                next = mind.NextFromTrigram(chain[^2], prev1, rng);
            next ??= mind.NextFromBigram(prev1, rng);
            if (next == null) break;
            if (chain.Contains(next) && rng.Next(3) != 0) break;
            chain.Add(next);
        }

        string output = ApplyDamageWithMorphology(chain, dmg, mind, rng);
        if (rng.Next(3) == 0)
            output += rng.Next(2) == 0 ? "." : "...";
        return output.Trim();
    }

    // =================================================================
    //  YARDIMCI: Strateji → seed seçimi
    // =================================================================
    private static string? GetStrategySeed(Strategy strategy, NpcMind mind,
                                           Random rng, List<string> inputTokens) =>
        strategy switch
        {
            Strategy.Mirror   => GetMirrorSeed(mind, rng, inputTokens),
            Strategy.Recall   => GetRecallSeed(mind, rng, inputTokens),
            Strategy.Explore  => GetExploreSeed(mind, rng),
            Strategy.Persist  => mind.LastOutputTokens.FirstOrDefault(),
            Strategy.Contrast => GetContrastSeed(mind, rng, inputTokens),
            _                 => GetMirrorSeed(mind, rng, inputTokens),
        };

    // =================================================================
    //  YARDIMCI: Hasar uygula (liste → string)
    // =================================================================
    private static string ApplyDamage(List<string> tokens, double damageProb, Random rng)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < tokens.Count; i++)
        {
            bool damage = rng.NextDouble() < damageProb;
            sb.Append(damage ? Frag(tokens[i], rng) : tokens[i]);
            if (i < tokens.Count - 1) sb.Append(' ');
        }
        return sb.ToString();
    }

    // =================================================================
    //  YARDIMCI: Hasar + morfoloji uygula
    // =================================================================
    private static string ApplyDamageWithMorphology(List<string> tokens,
        double damageProb, NpcMind mind, Random rng)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < tokens.Count; i++)
        {
            string tok    = tokens[i];
            bool   damage = rng.NextDouble() < damageProb;

            if (!damage && rng.NextDouble() < 0.4)
            {
                string? variant = mind.Grammar.GenerateVariant(tok, rng);
                if (variant != null) tok = variant;
            }

            sb.Append(damage ? Frag(tok, rng) : tok);
            if (i < tokens.Count - 1) sb.Append(' ');
        }
        return sb.ToString();
    }

    // =================================================================
    //  STRATEJİ SEED'LERİ
    // =================================================================
    private static string? GetMirrorSeed(NpcMind mind, Random rng, List<string> inputTokens)
    {
        return mind.StrongestAssociation(inputTokens, rng)
            ?? (inputTokens.Count > 0 ? inputTokens[rng.Next(inputTokens.Count)] : null)
            ?? mind.MostActiveToken();
    }

    private static string? GetRecallSeed(NpcMind mind, Random rng, List<string> inputTokens)
    {
        var bestHyp = mind.FindBestHypothesis(inputTokens);
        if (bestHyp?.TargetTokens.Count > 0)
            return bestHyp.TargetTokens[rng.Next(bestHyp.TargetTokens.Count)];
        var top = mind.TopTokens(5);
        return top.Count > 0 ? top[rng.Next(top.Count)] : null;
    }

    private static string? GetExploreSeed(NpcMind mind, Random rng)
    {
        var top = mind.TopTokens(20);
        if (top.Count == 0) return null;
        // Sıklığı orta olanları tercih et (çok sık olanları atla)
        int skip = Math.Min(5, top.Count / 3);
        return top[rng.Next(skip, top.Count)];
    }

    private static string? GetContrastSeed(NpcMind mind, Random rng, List<string> inputTokens)
    {
        // Başarısız hipotezlerin dışındaki token'ları seç
        var failedTokens = mind.Hypotheses
            .Where(h => h.Trials > 2 && h.ConfidenceScore < 0.2)
            .SelectMany(h => h.TargetTokens)
            .ToHashSet();

        var candidates = mind.TopTokens(20)
            .Where(t => !failedTokens.Contains(t) &&
                        !inputTokens.Contains(t))
            .ToList();

        return candidates.Count > 0 ? candidates[rng.Next(candidates.Count)] : null;
    }

    // =================================================================
    //  ZINCIR İNŞAASI
    // =================================================================
    private static string BuildChain(NpcMind mind, Random rng,
                                     string seed, int maxWords, double damageProb)
    {
        var chain = new List<string> { seed };

        while (chain.Count < maxWords)
        {
            string prev1 = chain[^1];
            string? next = null;

            if (chain.Count >= 2)
                next = mind.NextFromTrigram(chain[^2], prev1, rng);
            next ??= mind.NextFromBigram(prev1, rng);
            if (next == null)
                next = mind.StrongestAssociation(new List<string> { prev1 }, rng);
            if (next == null) break;
            if (chain.Contains(next) && rng.Next(3) != 0) break;
            chain.Add(next);
        }

        string result = mind.InteractionCount > 15
            ? ApplyDamageWithMorphology(chain, damageProb, mind, rng)
            : ApplyDamage(chain, damageProb, rng);

        if (mind.DiscomfortLevel > 0.6 && rng.Next(2) == 0)
            result += ' ' + Noise(rng, rng.Next(2, 5));

        return result;
    }

    // =================================================================
    //  PRİMİTİFLER
    // =================================================================
    private static string Noise(Random rng, int len)
    {
        var sb = new System.Text.StringBuilder(len);
        for (int i = 0; i < len; i++) sb.Append(ENV[rng.Next(ENV.Length)]);
        return sb.ToString();
    }

    private static string Frag(string tok, Random rng)
    {
        if (tok.Length <= 2) return tok;
        int take = rng.Next(1, tok.Length);
        return rng.Next(2) == 0 ? tok[..take] : tok[take..];
    }

    private static string Crush(string tok, Random rng)
    {
        tok = Frag(tok, rng);
        if (tok.Length == 0) return Noise(rng, 2);
        var ch = tok.ToCharArray();
        int n  = rng.Next(1, Math.Max(2, ch.Length));
        for (int i = 0; i < n; i++) ch[rng.Next(ch.Length)] = ENV[rng.Next(ENV.Length)];
        return new string(ch);
    }

    private static string Perturb(string s, Random rng)
    {
        if (s.Length == 0) return Noise(rng, 3);
        var ch = s.ToCharArray();
        ch[rng.Next(ch.Length)] = ENV[rng.Next(ENV.Length)];
        return new string(ch);
    }
}
