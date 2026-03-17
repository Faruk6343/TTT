namespace AsciiRaycaster;

/// <summary>
/// Bir konuşma düğümünde oyuncuya sunulan tek bir seçenek.
/// </summary>
public sealed class DialogueChoice
{
    public string  Text   { get; set; } = "";
    /// <summary>Sonraki düğüm ID'si; null ise diyalogu kapatır.</summary>
    public string? NextId { get; set; }
}

/// <summary>
/// Dialog ağacındaki tek bir düğüm.
/// NPC'nin söylediği metin ve oyuncuya sunulan seçenekler burada tutulur.
/// </summary>
public sealed class DialogueNode
{
    public string Id      { get; set; } = "";
    public string NpcText { get; set; } = "";
    public List<DialogueChoice> Choices { get; set; } = new();
}
