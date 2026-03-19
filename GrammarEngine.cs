namespace AsciiRaycaster;

/// <summary>
/// Token tipi — cümle içindeki işlevi.
/// Kural tabanlı değil; istatistiksel olarak öğrenilir.
/// </summary>
public enum TokenRole
{
    Unknown  = 0,
    NounLike = 1,   // zamir, isim — genellikle cümle başı veya ortası
    VerbLike = 2,   // fiil — genellikle sonda, -iyor/-di/-mek/-yor eki alır
    AdverbLike = 3, // zarf/edat — çeşitli pozisyonlarda
    Suffix   = 4,   // bağımsız ek/parçacık
}

/// <summary>
/// Öğrenilmiş bir cümle çerçevesi.
/// Örnek: ["OBJ", "VERB", "ADV"] → "beni bırak artık" gibi
/// </summary>
public sealed class SentenceFrame
{
    public List<TokenRole> Slots    { get; set; } = new();  // pozisyon → rol
    public List<string>    Example  { get; set; } = new();  // orijinal tokenler
    public int             Strength { get; set; } = 1;
    public double          Reward   { get; set; } = 0.0;
}

/// <summary>
/// Rol → token havuzu. Her rol için bilinen kelimeler.
/// </summary>
public sealed class RoleVocab
{
    public TokenRole      Role   { get; set; }
    public List<string>   Tokens { get; set; } = new();
}

/// <summary>
/// NPC'nin Türkçe gramer öğrenim ve üretim motoru.
///
/// Üç katman:
///
///  1. ÇERÇEVE ÖĞRENİMİ
///     Her gelen cümleyi analiz et → token rollerini çıkar → çerçeve oluştur
///     Türkçe SOV yapısı: son token genellikle fiil
///     Sondan -iyor/-di/-mek/-yor/-ma/-mı ile biten token = fiil
///
///  2. YUVA ÖĞRENİMİ
///     Her token rolüyle hangi kelimelerin kullanıldığını kaydet
///
///  3. ÜRETİM
///     a) Mirror: gördüğün çerçeveyi aynı tokenlerle üret
///     b) Recombine: çerçeveyi al, yuvalar için farklı kelimeler seç
///     c) Experiment: iki farklı çerçeveyi birleştir
///
///  MORFOLO JI:
///     Kök tespiti + ek öğrenimi + ünlü uyumu skoru
/// </summary>
public sealed class GrammarEngine
{
    // ── Çerçeveler (max 50) ───────────────────────────────────────────
    public List<SentenceFrame>              Frames       { get; set; } = new();

    // ── Rol → kelime havuzu ───────────────────────────────────────────
    public Dictionary<string, List<string>> RoleVocabs   { get; set; } = new();

    // ── Kök → ek listesi ─────────────────────────────────────────────
    public Dictionary<string, List<string>> Roots        { get; set; } = new();

    // ── Kök frekansları ───────────────────────────────────────────────
    public Dictionary<string, int>          RootFreq     { get; set; } = new();

    // ── Ünlü uyumu istatistiği ────────────────────────────────────────
    public int BackBackCount  { get; set; } = 0;
    public int FrontFrontCount{ get; set; } = 0;

    // ─────────────────────────────────────────────────────────────────
    //  Türkçe fiil ekleri (sondan kontrol)
    // ─────────────────────────────────────────────────────────────────
    private static readonly string[] VerbEndings =
        { "iyor", "ıyor", "uyor", "üyor", "yor",
          "di", "dı", "ti", "tı", "du", "dü", "tu", "tü",
          "mek", "mak", "mek", "ecek", "acak",
          "ma", "me", "mı", "mi", "mu", "mü",
          "sin", "sın", "sun", "sün", "ım", "im", "um", "üm",
          "iz", "ız", "uz", "üz", "ler", "lar" };

    private static readonly HashSet<char> BackVowels  = new() { 'a', 'ı', 'o', 'u' };
    private static readonly HashSet<char> FrontVowels = new() { 'e', 'i', 'ö', 'ü' };

    // =================================================================
    //  ÖĞRENIM — her prompt'tan sonra çağrılır
    // =================================================================
    public void LearnFromSentence(List<string> tokens)
    {
        if (tokens.Count < 2) return;

        // 1. Her token'ın rolünü belirle
        var roles = tokens.Select(ClassifyToken).ToList();

        // 2. Çerçeve oluştur
        var existing = Frames.FirstOrDefault(f =>
            f.Slots.Count == roles.Count &&
            f.Slots.SequenceEqual(roles));

        if (existing != null)
        {
            existing.Strength++;
            // Örneği bazen yenile
            if (existing.Strength % 3 == 0)
                existing.Example = new List<string>(tokens);
        }
        else if (Frames.Count < 50)
        {
            Frames.Add(new SentenceFrame
            {
                Slots   = new List<TokenRole>(roles),
                Example = new List<string>(tokens),
            });
        }
        else
        {
            // En zayıf çerçeveyi yenisiyle değiştir
            var weakest = Frames.OrderBy(f => f.Strength + f.Reward).First();
            Frames.Remove(weakest);
            Frames.Add(new SentenceFrame
            {
                Slots   = new List<TokenRole>(roles),
                Example = new List<string>(tokens),
            });
        }

        // 3. Rol-kelime haritası güncelle
        for (int i = 0; i < tokens.Count; i++)
        {
            string roleKey = roles[i].ToString();
            if (!RoleVocabs.ContainsKey(roleKey))
                RoleVocabs[roleKey] = new();

            if (!RoleVocabs[roleKey].Contains(tokens[i]))
                RoleVocabs[roleKey].Add(tokens[i]);

            if (RoleVocabs[roleKey].Count > 60)
                RoleVocabs[roleKey].RemoveAt(0);
        }

        // 4. Kök-ek öğrenimi
        for (int i = 0; i < tokens.Count; i++)
        for (int j = i + 1; j < tokens.Count; j++)
            TryLearnRootSuffix(tokens[i], tokens[j]);

        // 5. Ünlü uyumu
        foreach (var t in tokens) TrackVowelHarmony(t);
    }

    // =================================================================
    //  ÇERÇEVE ÖDÜLÜ — konuşma kapandığında
    // =================================================================
    public void RewardLastFrame()
    {
        if (Frames.Count == 0) return;
        Frames[^1].Reward += 0.2;
    }

    // =================================================================
    //  ÜRETİM: MIRROR
    //  En güçlü çerçeveyi al, tokenları aynen veya yakın şekilde kullan.
    // =================================================================
    public List<string>? GenerateMirror(List<string> inputTokens, Random rng)
    {
        var frame = FindBestFrame(inputTokens, rng);
        if (frame == null) return null;

        var result = new List<string>();
        for (int i = 0; i < frame.Slots.Count; i++)
        {
            if (i < frame.Example.Count)
                result.Add(frame.Example[i]);
        }
        return result.Count > 0 ? result : null;
    }

    // =================================================================
    //  ÜRETİM: RECOMBINE
    //  Bir çerçeveyi al, yuvalar için FARKLI kelimeler seç.
    //  NPC'nin kendi yeni cümleleri — ama öğrenilmiş yapıda.
    // =================================================================
    public List<string>? GenerateRecombine(List<string> inputTokens, Random rng)
    {
        var frame = FindBestFrame(inputTokens, rng);
        if (frame == null) return null;

        var result = new List<string>();
        foreach (var role in frame.Slots)
        {
            string? tok = PickForRole(role, inputTokens, rng);
            if (tok != null) result.Add(tok);
            else if (frame.Example.Count > result.Count)
                result.Add(frame.Example[result.Count]);
        }
        return result.Count > 0 ? result : null;
    }

    // =================================================================
    //  ÜRETİM: EXPERIMENT
    //  İki farklı çerçeveyi veya çerçeve + yeni eki birleştir.
    //  NPC hiç kurmadığı cümleleri dener.
    // =================================================================
    public List<string>? GenerateExperiment(Random rng)
    {
        if (Frames.Count < 2) return null;

        // İki farklı çerçeve seç
        var f1 = Frames[rng.Next(Frames.Count)];
        var f2 = Frames[rng.Next(Frames.Count)];

        // f1'in ilk yarısı + f2'nin ikinci yarısı
        var combined = new List<TokenRole>();
        combined.AddRange(f1.Slots.Take(f1.Slots.Count / 2 + 1));
        combined.AddRange(f2.Slots.Skip(f2.Slots.Count / 2));

        var result = new List<string>();
        foreach (var role in combined)
        {
            string? tok = PickForRole(role, new List<string>(), rng);
            if (tok != null) result.Add(tok);
        }

        // Morfoloji uygula: son token fiile çevir
        if (result.Count > 0)
        {
            string last = result[^1];
            string? inflected = Inflect(last, rng);
            if (inflected != null) result[^1] = inflected;
        }

        return result.Count > 1 ? result : null;
    }

    // =================================================================
    //  MORFOLO JI: Köke ek ekle
    // =================================================================
    public string? Inflect(string token, Random rng)
    {
        if (!Roots.TryGetValue(token, out var suffixes) || suffixes.Count == 0)
            return null;

        // Ünlü uyumuna uyan eki tercih et
        var ranked = suffixes
            .OrderByDescending(s => HarmonyScore(token, s))
            .ToList();

        return ranked.Count > 0 ? token + ranked[rng.Next(Math.Min(3, ranked.Count))] : null;
    }

    // =================================================================
    //  MORFOLO JI: Bir token'ın farklı çekimini üret
    // =================================================================
    public string? GenerateVariant(string token, Random rng)
    {
        if (Roots.TryGetValue(token, out var suffixes) && suffixes.Count > 1)
        {
            string s = suffixes[rng.Next(suffixes.Count)];
            return token + s;
        }
        // Bu token bir kökün çekimi mi?
        foreach (var (root, sfxList) in Roots)
        {
            if (token.StartsWith(root) && token.Length > root.Length && sfxList.Count > 0)
            {
                string newSuffix = sfxList[rng.Next(sfxList.Count)];
                return root + newSuffix;
            }
        }
        return null;
    }

    // =================================================================
    //  Sık kullanılan kökleri döner
    // =================================================================
    public List<string> FrequentRoots(int n) =>
        RootFreq.OrderByDescending(kv => kv.Value)
                .Take(n)
                .Select(kv => kv.Key)
                .ToList();

    // =================================================================
    //  YARDIMCILAR
    // =================================================================

    private TokenRole ClassifyToken(string token)
    {
        if (token.Length < 2) return TokenRole.Unknown;
        string low = token.ToLower();

        foreach (var ending in VerbEndings)
            if (low.EndsWith(ending) && low.Length > ending.Length + 1)
                return TokenRole.VerbLike;

        // Kısa token ve ünlüsüz → zarf/parçacık
        int vowelCount = low.Count(c => "aeıioöuü".Contains(c));
        if (vowelCount == 1 && low.Length <= 4)
            return TokenRole.AdverbLike;

        return TokenRole.NounLike;
    }

    private SentenceFrame? FindBestFrame(List<string> inputTokens, Random rng)
    {
        if (Frames.Count == 0) return null;

        // Girdi token'larıyla örtüşen çerçeveyi tercih et
        var matches = Frames
            .Where(f => f.Example.Intersect(inputTokens).Any())
            .OrderByDescending(f => f.Strength + f.Reward)
            .ToList();

        if (matches.Count > 0)
            return matches[rng.Next(Math.Min(3, matches.Count))];

        // Yoksa en güçlü çerçeve
        return Frames.OrderByDescending(f => f.Strength + f.Reward).First();
    }

    private string? PickForRole(TokenRole role, List<string> preferTokens, Random rng)
    {
        // Önce giriş tokenlarından bu role uygun olanı dene
        foreach (var t in preferTokens)
            if (ClassifyToken(t) == role) return t;

        // Rol havuzundan seç
        string roleKey = role.ToString();
        if (RoleVocabs.TryGetValue(roleKey, out var vocab) && vocab.Count > 0)
            return vocab[rng.Next(vocab.Count)];

        return null;
    }

    private void TryLearnRootSuffix(string a, string b)
    {
        if (a.Length < 3 || b.Length < 3) return;
        int common = 0;
        int min    = Math.Min(a.Length, b.Length);
        while (common < min && a[common] == b[common]) common++;
        if (common < 2) return;
        if (a.Length == common || b.Length == common) return;

        string root    = a[..common];
        string suffixA = a[common..];
        string suffixB = b[common..];

        if (suffixA.Length > 5 || suffixB.Length > 5) return;
        if (suffixA.Any(char.IsDigit) || suffixB.Any(char.IsDigit)) return;

        RegisterRootSuffix(root, suffixA);
        RegisterRootSuffix(root, suffixB);
        RootFreq[root] = RootFreq.GetValueOrDefault(root, 0) + 1;
    }

    private void RegisterRootSuffix(string root, string suffix)
    {
        if (!Roots.ContainsKey(root)) Roots[root] = new();
        if (!Roots[root].Contains(suffix)) Roots[root].Add(suffix);
        if (Roots[root].Count > 10) Roots[root].RemoveAt(0);
    }

    private void TrackVowelHarmony(string word)
    {
        if (word.Length < 3) return;
        char? first = word.FirstOrDefault(c => BackVowels.Contains(c) || FrontVowels.Contains(c));
        char? last  = word.LastOrDefault(c  => BackVowels.Contains(c) || FrontVowels.Contains(c));
        if (first == null || last == null) return;

        bool fb = BackVowels.Contains(first.Value);
        bool lb = BackVowels.Contains(last.Value);
        if (fb && lb)        BackBackCount++;
        else if (!fb && !lb) FrontFrontCount++;
    }

    private double HarmonyScore(string root, string suffix)
    {
        char? rv = root.LastOrDefault(  c => BackVowels.Contains(c) || FrontVowels.Contains(c));
        char? sv = suffix.FirstOrDefault(c => BackVowels.Contains(c) || FrontVowels.Contains(c));
        if (rv == null || sv == null) return 0.5;
        return BackVowels.Contains(rv.Value) == BackVowels.Contains(sv.Value) ? 1.0 : 0.0;
    }
}
