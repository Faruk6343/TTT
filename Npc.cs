namespace AsciiRaycaster;

internal sealed class Npc
{
    public required string Id;
    public required string Name;
    public double MapX, MapY;
    public double TriggerDist    = 1.5;
    public required string TreeFile;
    public int    SilhouetteSeed = 0;

    /// <summary>
    /// true → bilinç motoru kullanılır (ConsciousnessEngine),
    /// false → statik DialogueTree kullanılır.
    /// DevTool'dan değiştirilebilir; data/npcs.json'a kaydedilir.
    /// </summary>
    public bool IsConscious = true;

    public string MindFile => TreeFile.Replace(".json", "_mind.json");

    public bool IsTriggered(double px, double py)
    {
        double dx = px - MapX;
        double dy = py - MapY;
        return dx * dx + dy * dy < TriggerDist * TriggerDist;
    }
}
