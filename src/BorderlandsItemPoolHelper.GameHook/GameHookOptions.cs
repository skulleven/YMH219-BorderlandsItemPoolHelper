namespace BorderlandsItemPoolHelper.GameHook;

public sealed class SignatureOptions
{
    public string GObjects { get; set; } = "8B 0D ?? ?? ?? ?? 8B 34 B9";
    public string GNames { get; set; } = "8B 0D ?? ?? ?? ?? 83 3C 81 00 74";
    public int PointerDispOffset { get; set; } = 2;
}

public sealed class UObjectOffsets
{
    public int Outer { get; set; } = 40;
    public int Name { get; set; } = 44;
    public int Class { get; set; } = 52;
}

public sealed class FNameEntryOffsets
{
    public int AnsiName { get; set; } = 16;
}

public sealed class GameHookOptions
{
    public const string SectionName = "GameHook";
    public string ProcessName { get; set; } = "Borderlands2";
    public int PollIntervalMs { get; set; } = 2000;
    public int AttachRetryIntervalMs { get; set; } = 5000;
    public SignatureOptions Signatures { get; set; } = new();
    public UObjectOffsets UObject { get; set; } = new();
    public FNameEntryOffsets FNameEntry { get; set; } = new();
}

